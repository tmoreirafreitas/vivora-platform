# ADR-0007: Autenticação e identidade — módulo Identity próprio, BCrypt + JWT curto + refresh rotativo

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D3; admin por seed, decisão D7; **transporte de tokens no browser, decisão D11** — esta ADR fecha a pendência técnica §8.2 da estratégia de segurança)
**Data:** 08/12/2026
**Subordinado a:** `docs/arquitetura/estrategia-de-seguranca.md` (gravado pela `ape-seguranca`) — este ADR fixa o modelo; os requisitos daquele documento são **vinculantes** e prevalecem em detalhe. Este ADR dá resposta explícita a **SEG-A17** (armazenamento do token no navegador) e se apoia em SEG-A03, SEG-A05–A10, SEG-A12–A15, SEG-C01–C03, SEG-E01, SEG-E02 e SEG-T01
**Relacionados:** ADR-0001 (módulos), ADR-0002 (stack), ADR-0003 (interceptor e estado em Signals — onde o transporte é aplicado), ADR-0008 (Result), ADR-0009 (e-mail de recuperação), ADR-0011 (testes), ADR-0012 (origens de CORS em dev)

## Contexto

O VIVORA tem **três papéis** — paciente, profissional de saúde e administrador — e autenticação é requisito explícito dos dois perfis de usuário final, incluindo **recuperação de acesso** (HU-002, HU-003, ambos com critério de aceitação próprio). A primeira entrega exige cadastro imediato ("entro na plataforma imediatamente, sem confirmação por e-mail", HU-002) e cadastro de profissional em status pendente que usa a plataforma normalmente, mas não aparece na busca (HU-003). A autorização não é só de papel: HU-005 nega a fila a não administradores, HU-008 exige login para agendar mas permite navegação de visitante em HU-006, HU-009 restringe cancelar/marcar realizada ao **dono** da consulta, HU-012/HU-013/HU-014 restringem prontuário a quem tem **vínculo** de atendimento e HU-015 ao **titular**. Além disso, nenhum backlog define como o administrador ganha sua conta, e prontuário é dado pessoal sensível (LGPD), o que torna credencial e sessão superfície crítica.

## Problema

Como autenticar e autorizar três papéis com regras de recurso (dono, vínculo, titular) sem importar um framework de identidade que **imponha o modelo de dados** — o que forçaria entidade de framework dentro do domínio (Premissa III) e vazaria mecanismo de persistência para fora da infraestrutura (Premissa IV) — e, ao mesmo tempo, proteger sessão em SPA com token de longa vida sem expor credencial, e dar ao produto um primeiro administrador sem HU para isso?

Falta ainda a pergunta que o modelo de token deixa aberta e que a estratégia de segurança registrou como pendência a fechar por este ADR (SEG-A17, §8.2): **onde o token vive no navegador**. Numa SPA que serve prontuário, o storage do token decide o que um XSS rouba. Se o token de acesso fica exposto ao JavaScript, qualquer injeção de script — inclusive por conteúdo clínico de terceiro, que é texto digitado e renderizado (SEG-E03) — exfiltra acesso a dado de saúde de outros usuários. Se o token passa a cookie, entra CSRF. As duas opções têm custo, e escolher uma é requisito de entrega da HU-002.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **ASP.NET Core Identity com stores em EF** | Pronto para e-mail/senha, papéis e recuperação; comunidade enorme | **Rejeitada**: o modelo de dados do framework (`IdentityUser`, tabelas de papéis/claims) briga com as Premissas III e IV no nosso caso — ou a entidade do framework entra no domínio, ou se gasta camadas de mapeamento só para satisfazer o framework; os três papéis do VIVORA e o credenciamento (que pertence a Profiles, ADR-0001) não são "claims" e sim regras de negócio. O ganho real do Identity (gestão de senha pronta) é pequeno diante do custo de fronteira |
| **Provedor externo de identidade** (Auth0, Keycloak, Cognito, Duende) | Delega login, MFA, consentimento; ótimo para SSO corporativo | Rejeitada para a primeira entrega: dependência externa paga em custo e operação, tira dados pessoais do nosso controle (LGPD) e nenhum requisito de SSO existe no backlog (Premissa II, YAGNI). Revisitável se o produto quiser login social/SSO — novo ADR |
| **Sessão de servidor com cookie** | Simples no navegador, revogação imediata, sem token no cliente | Rejeitada como modelo **inteiro** frente à decisão do usuário por token (D3): exigiria armazenamento de sessão compartilhado no servidor e dificulta a separação SPA/API do ADR-0001/0003. **Adotada parcialmente pela D11 apenas para o *refresh***: o cookie `HttpOnly` é o melhor lugar para o credencial de longa vida, e o modelo híbrido (refresh em cookie + access em memória) é o que este ADR especifica |
| **Access token longo, sem refresh** | Menos código | Rejeitada: sessão de 15 minutos com revogação efetiva é o que protege prontuário; token longo não revoga |
| **Tokens no `localStorage` com `Bearer` puro** (nenhum cookie) | Nenhum CSRF; cliente simples; padrão difundido em SPA | **Rejeitada pela D11**: o `localStorage` é legível por qualquer script — um XSS armazenado (o conteúdo clínico de HU-012/HU-014 é texto digitado por terceiro e renderizado, ameaça SEG-E03) exfiltra o access token **e** o refresh token, dando ao atacante acesso duradouro a dado de saúde de outro usuário, sem passar pelo login e sem revogação percebida. O custo de troca (CSRF, item obrigatório em qualquer modelo com cookie) é menor que o dano dessa exfiltração |
| **Módulo Identity próprio com BCrypt + JWT curto + refresh opaco rotativo** — **adotada** | Escrevemos e testamos o mecanismo; ganhamos o modelo de dados do domínio e a fronteira limpa | **Adotada** (D3), com o transporte no navegador definido pela D11 |

## Decisão

Autenticação e identidade são do módulo **Identity** (ADR-0001), implementadas por nós, sem framework de identidade. Conformidade com `docs/arquitetura/estrategia-de-seguranca.md` é **exigência** deste ADR: política de senha, CSRF, limites de taxa, bloqueio por tentativas, rotação de chave e trilha de auditoria são requisitos daquele documento e são verificados no portão de revisão de segurança (ADR-0011). **Onde o token vive no navegador** era a pendência técnica §8.2 daquele documento (SEG-A17) e é decidido aqui, no item 5, pela **decisão D11**.

**Modelo:**

1. **Conta é entidade de domínio do Identity**, com papéis `paciente`, `profissional`, `admin`. Credencial (hash + parâmetros) pertence à conta; o **hashing** é feito por abstração da Application, implementada na `Infrastructure`.
2. **BCrypt** para senha, com fator de trabalho configurável. Senha nunca é lida, logada ou devolvida (Premissa VI [B]); recuperação por token, não por senha temporária em claro.
3. **Access token JWT curto (~15 min)**, assinado pelo servidor com chave gerenciada em configuração/secret, carregando o mínimo necessário (identificador da conta e papel). Sem dado pessoal sensível nem clínico dentro do token.
4. **Refresh token opaco, rotativo**: valor aleatório de alta entropia, **nunca armazenado em claro** — só o hash vai ao banco, com expiração, referência de sessão/dispositivo e estado de revogação. Cada uso emite um novo e invalida o anterior. **Revogação** é possível por sessão, por conta (inclusive "sair de todos os dispositivos") e em cascata: reaproveitar um refresh já rotacionado é tratado como indício de roubo e revoga a cadeia daquela sessão. O canal de transporte desse credencial no navegador é o cookie do item 5, nunca o JavaScript.
5. **Transporte de tokens no navegador (decisão D11 — fecha SEG-A17 da estratégia de segurança).** O par de credenciais é dividido, e cada um viaja pelo canal que o protege melhor:
   - **Refresh token em cookie** `HttpOnly` + `Secure` + `SameSite=Strict`, com `Path` restrito ao endpoint de renovação. O JavaScript da SPA **não lê nem escreve** o refresh: ele é invisível ao código da aplicação e ao de um invasor. Em produção o cookie é `Secure` e o transporte é HTTPS (SEG-T01); em dev, `localhost` é origem potencialmente confiável para os navegadores modernos, então o mesmo formato de cookie funciona sobre HTTP local — o ambiente dev do ADR-0012 não exige afrouxar nada no código.
   - **Access token JWT mantido somente em memória do app Angular** (state em Signals do service de sessão, ADR-0003) e enviado como cabeçalho `Authorization: Bearer`. **Proibido** gravar access ou refresh em `localStorage`, `sessionStorage`, IndexedDB ou URL — o `localStorage` sobrevive ao navegador e é lido por qualquer script, o que transforma um XSS em exfiltração de acesso a dado clínico (ameaça real porque conteúdo clínico é texto de terceiro, SEG-E03).
   - **CSRF tratado de frente**, porque cookie cria a superfície: o endpoint de rotação/revogação de refresh **exige um cabeçalho custom** (não simples, não enviado automaticamente pelo navegador em requisição cross-site) além do cookie. Sem o cabeçalho, a rotação é recusada. A defesa não depende de `SameSite` sozinha: `SameSite=Strict` é reforço, o header é o portão.
   - **CORS com `AllowCredentials` habilitado** entre a origem da SPA e a API, com origem explícita da configuração e nunca `*` (SEG-E01); o cliente usa requisições credenciadas para os endpoints de sessão. Consequência vinculante para o futuro ambiente de produção: **SPA e API precisam compartilhar o mesmo *site* registrável** (ex.: `app.vivora.com` e `api.vivora.com`), porque um cookie `SameSite=Strict` não viaja entre *sites* diferentes — topologia em domínios sem relação não funciona com esta decisão.
   - **Renovação transparente e serializada**: ao expirar o access (~15 min), o cliente chama a rotação usando o cookie; ao recarregar a página, o access em memória é perdido e a SPA dispara uma renovação silenciosa no arranque. **Uma única renovação em voo por aba e coordenação entre abas** são obrigatórias: com refresh rotativo (item 4), duas abas renovando em paralelo produziriam reuso de refresh já consumido, o que a detecção de reuso trataria como roubo — e derrubaria a sessão inteira do usuário legítimo.
   - **Logout e revogação são atos de servidor**, executados sobre a sessão de refresh: o endpoint revoga a sessão/família (de forma idempotente, funcionando mesmo com o access expirado), o cookie é expirado e o cliente descarta o access da memória e o estado das telas. Existe também a revogação por conta ("sair de todos os dispositivos") e a revogação em cascata ao trocar/redefinir senha — nenhuma delas depende de o navegador cooperar, porque a credencial de longa vida está no banco, não no cliente.
6. **Recuperação de acesso** com token de **uso único e validade curta (~30 min)**, também persistido só como hash, vinculado à conta, invalidado no uso e substituído por um novo se o usuário pedir outro link. O link contém o token, nunca a conta em claro; a resposta do pedido de recuperação não revela se o e-mail existe (não enumera contas). O envio usa o canal do ADR-0009 desde cedo.
7. **Autorização em duas camadas, ambas obrigatórias**: (a) **por papel no endpoint** (política declarada na rota — HU-005 nega paciente/profissional; HU-008/009/010/011/012/013/014/015 exigem papel); (b) **por recurso no caso de uso** — dono da consulta (HU-009), vínculo de atendimento (HU-012/HU-013/HU-014, lido do Scheduling por contrato, regra R6 do ADR-0001) e titular (HU-015). Autorização de recurso em endpoint seria regra de negócio na borda, proibida pela Premissa III [B].
8. **Visitante autenticado não é necessário para navegar**: busca e perfil público são rotas anônimas (HU-006); o login é exigido no agendamento (HU-008).
9. **Primeiro administrador por seed**, criado na aplicação a partir de **variáveis de ambiente** (decisão D7), sem HU e sem tela de gestão de administradores. A criação de uma HU de gestão de administradores foi **sugerida ao produto** no blueprint; enquanto não existir, novos administradores só entram por esse caminho operacional.
10. Credencial, token, hash e conteúdo de e-mail de recuperação **não vão para log** (Premissa VI); a correlação de requisição (ADR-0010) permite reconstruir o fluxo sem registrar segredo.

## Justificativa

As regras de autorização do VIVORA são regras de negócio (vínculo, titular, dono, credenciamento aprovado), e a Premissa III as exige no domínio/caso de uso — um framework de identidade cobre a parte genérica (hash, papéis) e atrapalha a parte que importa (o modelo de conta e o relacionamento com Profiles e Scheduling). Com três papéis e duas origens de conta, manter a conta como agregado nosso mantém a fronteira do ADR-0001 e a Premissa IV verificáveis por teste de arquitetura. O modelo de token curto + refresh rotativo com hash é o ponto em que se obtém revogação efetiva — necessária quando o dado protegido é prontuário — sem sessão de servidor compartilhada. O seed por variável de ambiente resolve o "primeiro administrador" sem inventar tela que o produto ainda não pediu.

Sobre o transporte (D11): a divisão entre cookie `HttpOnly` para o refresh e memória para o access é a única combinação que fecha os dois riscos de uma vez. Guardar tudo em `localStorage` é o modelo que quebra primeiro neste produto: o VIVORA renderiza texto clínico digitado por terceiro (HU-012, HU-014), então XSS armazenado é ameaça concreta, e um script que lê `localStorage` leva o refresh — ou seja, ganha acesso persistente a prontuário alheio sem senha e sem que o dono perceba. Guardar tudo em cookie, por outro lado, põe o token de acesso de 15 minutos na superfície CSRF e obriga a enviar credencial em requisições que não precisariam dela. Mantendo o access só em memória, o que se rouba num XSS é um token que expira em minutos e nunca foi durável; o credencial durável está fora do alcance do JavaScript e a revogação acontece no servidor. O preço dessa escolha é a superfície CSRF, tratada por cabeçalho custom obrigatório na rotação — mecanismo conhecido, testável e sem estado novo — em vez de ser consequência colateral do armazenamento escolhido.

## Consequências

### Positivas

- Entidade de conta rica, com regras próprias (definir senha, revogar sessões, mudar papel), testável em unidade (Premissas I e III).
- Revogação real: sessões e refresh tokens morrem no banco, o que protege o acesso a prontuário em caso de perda de dispositivo.
- Nenhum custo de licença/provedor externo e nenhum dado pessoal fora do controle do produto (LGPD).
- Autorização de papel declarativa na rota + autorização de recurso no caso de uso, ambas testáveis; HU-005, HU-009 e HU-013 viram casos de teste diretos.
- Recuperação de acesso de uso único e curta validade fecha a sugestão da HU-002 ("definir validade e uso único do link").
- **Um XSS não entrega a sessão** (D11): o refresh está fora do alcance do JavaScript (`HttpOnly`), e o access vive só na memória da aba — expira em ~15 min e some ao fechar o navegador. Para manter acesso, o atacante precisaria do cookie, que o script não lê; e o dono corta isso revogando a sessão no servidor.
- **Logout e revogação são efetivos no servidor**: a unidade revogável é a sessão de refresh, que está no banco. "Sair de todos os dispositivos", revogação ao trocar senha e derrubada em cascata por reuso funcionam sem depender da cooperação do navegador.
- Nenhuma credencial de longa vida fica em armazenamento persistente do navegador (`localStorage` sobreviveria a abas, a perfis sincronizados e a backups do navegador).
- O mesmo canal de e-mail serve recuperação (HU-002/HU-003) e comunicações de agenda (HU-011) — um só mecanismo a operar (ADR-0009).

### Negativas

- **Assumimos a segurança de identidade**: nada do endurecimento do framework nos protege por padrão; bugs de refresh/redefinição são nossos e exigem testes e revisão de segurança dedicados (ADR-0011).
- Expira em ~15 min: o cliente precisa de fluxo transparente de renovação (interceptor + service de sessão em Signals, ADR-0003) e de tratamento de "sessão expirou" em todas as telas autenticadas. Com o access em memória (D11), **isso inclui o F5**: toda recarga de página custa uma renovação silenciosa e um instante de "carregando sessão" antes de qualquer tela autenticada aparecer.
- **CSRF passa a ser superfície nossa** (consequência direta do cookie `HttpOnly`): toda mutação que depende do cookie de refresh precisa do cabeçalho custom, e esquecer o cabeçalho em um endpoint é abrir a porta. Exige teste dedicado (`Deve_Negar_Renovacao_Quando_Header_AntiCSRF_Ausente`) e revisão de segurança (SEG-A17, item 24 do checklist).
- **Renovação silenciosa é infraestrutura de cliente obrigatória**: recarregar a página perde o access em memória, então toda tela autenticada precisa tolerar o "carregando sessão" do arranque e o caso de sessão recusada. Isso é trabalho de frontend em HU-002 e afeta todas as HUs autenticadas.
- **Multi-aba é caso de teste, não detalhe**: com refresh rotativo, duas abas renovando ao mesmo tempo disparam a detecção de reuso e derrubam a sessão do próprio usuário. A serialização da renovação (uma em voo por aba + coordenação entre abas) precisa existir desde a primeira HU autenticada.
- **Restrição de topologia em produção**: SPA e API precisam compartilhar o mesmo *site* registrável para o cookie `SameSite=Strict` viajar; publicar o produto em dois domínios sem relação (ex.: `vivora.com` + `api-vivora.net`) reabre esta decisão.
- **Access em memória não torna o produto imune a XSS**: enquanto o token está vivo, script injetado age *como o usuário* (lê prontuário, cria registro). Os cabeçalhos e a proibição de HTML injetado de SEG-E02/SEG-E03 continuam obrigatórios; a decisão só tira do ataque a **persistência** do acesso.
- Sem MFA, sem login social e sem SSO nesta entrega — lacuna registrada; entram por novo ADR se o produto pedir.
- Admin por seed é operacional e não auditável em tela: troca de credencial de admin, remoção de admin e auditoria de quem é admin ficam sem ferramenta (pendência sugerida ao produto).
- Rotação de chave de assinatura do JWT é obrigação operacional esquecida com facilidade; sem ela, a chave antiga nunca pode ser aposentada.
- A resposta de recuperação que não revela se o e-mail existe exige cuidado adicional em testes para não regredir.

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-002 | Cadastro com papel `paciente` e acesso imediato (sem confirmação por e-mail); login com mensagem clara de credencial inválida como `Result`; recuperação com token de uso único (~30 min) enviado pelo canal do ADR-0009. **D11**: ao autenticar, o refresh é entregue como cookie `HttpOnly` e o access fica só na memória — a tela de login não manipula token nenhum, e o "entrar" termina com uma sessão que sobrevive ao F5 pela renovação silenciosa; logout chama o endpoint que revoga a sessão no servidor |
| HU-003 | Cadastro com papel `profissional`; a conta nasce e funciona mesmo pendente, pois o status de credenciamento é de **Profiles** (ADR-0001) e não bloqueia autenticação; recuperação idem |
| HU-005 | Política de papel no endpoint: só `admin` acessa a fila de validação; paciente e profissional recebem 403 (critério 6). O primeiro admin vem do seed por variável de ambiente (D7) |
| HU-006 | Rotas anônimas para busca e perfil público (critério 5); sem exigência de token para navegar |
| HU-008 | Agendamento exige papel `paciente` (critério 4: visitante é levado ao login e nada é criado) |
| HU-009 | Autorização por recurso: só o profissional dono da consulta cancela ou marca realizada (critério 5) — regra no caso de uso, não no endpoint |
| HU-010 | Só o titular da consulta cancela/remarka; terceiro recebe negação estruturada |
| HU-011 | Destinatários resolvidos pelo Identity (contato do usuário), sem expor dado clínico no e-mail |
| HU-012 | Autorização por vínculo (via contrato de Scheduling, R6): profissional sem vínculo é negado (critério 4) |
| HU-013 | Acesso ao prontuário pelo vínculo, que **sobrevive ao cancelamento**; sem vínculo, negado (critérios 3 e 4) |
| HU-014 | Pedido de exames exige vínculo; mesmo mecanismo de HU-012 |
| HU-015 | Autorização de titular: o paciente vê o próprio prontuário e terceiros (paciente ou profissional sem atendimento) são negados (critério 3) |

Nota transversal (D11): HU-005, HU-007 e HU-009 a HU-015 dependem do mesmo mecanismo de sessão — cookie `HttpOnly` no canal de renovação e access em memória — e **nenhuma** delas recebe token, chave ou cabeçalho de autenticação no próprio código de tela; o interceptor do `core/` (ADR-0003) é o único ponto que fala de credencial. Isso é o que mantém a autorização no caso de uso (item 7) e não no cliente.

## Referências

- `docs/arquitetura/estrategia-de-seguranca.md` — requisito de conformidade (obrigatório). Este ADR **fecha a pendência técnica §8.2 / SEG-A17** ("armazenamento do token no navegador") com a decisão D11; continua apoiado em SEG-A03, SEG-A05–A10 (refresh, rotação, reuso, logout), SEG-A12–A15 (limites e recuperação), SEG-C01–C03 (segredos e seed), SEG-E01 (CORS com credenciais), SEG-E02/SEG-E03 (headers e XSS armazenado) e SEG-T01 (cookie `Secure`)
- `docs/engenharia/constitution.md` — Premissas III, IV, VI, X
- `.ape/memory.md` — decisão **D3** (Identity próprio), **D7** (admin por seed) e **D11** (transporte de tokens no navegador, fechamento da D3)
- ADR-0001 (Identity como módulo), ADR-0003 (interceptor, Signals e o serviço de sessão que aplicam a D11), ADR-0008 (falhas de autenticação como `Result`), ADR-0009 (e-mail de recuperação), ADR-0011 (testes de segurança: rotação, reuso, CSRF, renovação em abas concorrentes), ADR-0012 (origem de dev `http://localhost:4200` no CORS)

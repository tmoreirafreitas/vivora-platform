# Estratégia de segurança — VIVORA

**Status:** requisitos derivados das decisões **Aceitas** em 2026-12-08 (painel D1–D10 em `.ape/memory.md`, contrato em `.ape/config.yaml`, ADRs 0001–0013). Nada aqui reabre decisão: este documento especifica **requisitos sobre** as decisões já aceitas. Itens que dependem de decisão do produto estão marcados **pendente de produto** — não foram decididos aqui. **Atualizado em 2026-12-10** com o detalhamento técnico fechado pela HU-002 (§8.2).

**Régua:** este documento é a aplicação da skill `ape-seguranca` ao VIVORA. Implementam: `ape-backend-csharp`, `ape-frontend-angular`, `ape-database`, `ape-docker`. Conferem: `ape-code-review` (seção "Segurança") com o checklist da seção 9 e o CI (Premissa IX). A constituição (`docs/engenharia/constitution.md`) continua a régua formal — os requisitos citam as Premissas VI e X onde se sobrepõem.

**Formato de cada requisito:** **o quê** (regra verificável) · **por quê** (a ameaça que fecha) · **quem** implementa · **como a code-review confere**.

**Parâmetros:** números marcados *(parâmetro)* são valores iniciais aprováveis por quem implementa; mudam por configuração — o requisito de existir um limite configurado é o que é bloqueante.

---

## 1. Princípios e superfície

1. **Negar por padrão** — rota, CORS e permissão começam fechados; o que é público é lista explícita: landing (HU-001), busca de profissionais (HU-006), perfil público (HU-004) e os endpoints de autenticação/recuperação.
2. **O servidor é a autoridade** — o Angular esconde controles por UX; a decisão é do backend em **toda** requisição. Ocultar botão não é autorização.
3. **Menor privilégio** — papel + dono do recurso (consulta, vínculo, prontuário), nunca "está logado".
4. **Não inventar criptografia** — BCrypt, CSPRNG da plataforma e hash de token no banco; nada de cifra ou esquema próprio.

**O que se protege:** prontuário e histórico clínico (dado sensível de saúde), vínculo de atendimento, credenciais e identidade dos três atores, agenda e disponibilidade, dados de credenciamento do profissional.

**Adversários concretos (o modelo de ameaça deste projeto):** credencial vazada de outro site (reuso de senha); token de acesso ou refresh roubado no navegador/em log; **usuário autenticado lendo recurso de terceiro (IDOR)** — a ameaça nº 1 do VIVORA, porque todo recurso tem dono; enumeration de contas no login e na recuperação; reset de senha previsível ou reutilizável; abuso dos endpoints públicos; segredo comitado no repositório.

**Rastreabilidade:** cada requisito tem ID (`SEG-A` autenticação, `SEG-Z` autorização, `SEG-L` LGPD, `SEG-C` segredos/config, `SEG-E` superfície exposta, `SEG-T` transporte). A `ape-testes-backend` cobre cada regra de autorização com teste de acesso a recurso alheio que **deve falhar** (Premissa I, nomenclatura da Premissa VIII: `Deve_Negar_..._Quando_...`).

---

## 2. Autenticação e sessão (decisão D3 · ADR-0007)

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-A01 | Senha com **BCrypt** por biblioteca consolidada (ex.: `BCrypt.Net-Next` — passa pela regra de dependência nova), custo **≥ 11** *(parâmetro)*. Proibido MD5/SHA/"hash" reversível, proibido hash próprio. Senha nunca é logada, retornada em DTO ou gravada em coluna de auditoria. | Reuso de senha vazada em outro site; hash rápido é quebrado offline. | backend | No diff: `BCrypt.HashPassword`/`Verify` na camada de identidade; ausência de `SHA256`/`MD5` sobre senha; nenhum log com campo `password`. |
| SEG-A02 | **Política de upgrade de hash:** ao autenticar, se `NeedsRehash` (custo gravado < custo da política atual), re-hash e grave o novo hash na mesma transação de login. Coluna do hash com folga (`varchar(255)`), não 60. | Permite aumentar o custo sem migração de senhas nem break de acesso. | backend + banco | Existe teste `Deve_Atualizar_Hash_da_Senha_Quando_Custo_For_Menor_Que_A_Politica`; migration define a coluna com comprimento suficiente. |
| SEG-A03 | **Access token JWT com TTL ≤ 15 min** *(parâmetro)*. Claims mínimas: id do usuário, papel, id da sessão, `exp`/`iss`/`aud`. **Proibido** e-mail, nome, documento, cidade ou qualquer dado clínico no payload. | JWT é legível por qualquer parte que o receba; token roubado precisa ter janela curta. | backend | Ler a factory de claims: nada além da lista; teste de contrato afirma que o payload não contém e-mail/nome. |
| SEG-A04 | Validação rígida do JWT: assinatura obrigatória, **rejeitar `alg: none`**, validar `exp`, `iss`, `aud`; chave simétrica com ≥ 256 bits de entropia vinda de variável de ambiente. | Token forjado = qualquer papel. | backend | Configuração de `JwtBearerOptions` no diff; a chave vem de configuração, nunca literal no código. |
| SEG-A05 | **Refresh token opaco** (não JWT): gerado por CSPRNG com ≥ 128 bits de entropia, persistido **apenas como hash** (SHA-256 do valor bruto) e identificado por id de sessão/família. O valor bruto nunca é gravado em banco, log ou notificação. | Banco lido/vazado não entrega sessões válidas. | backend + banco | Coluna chamada `*_hash`; teste afirma que o token retornado não aparece no banco; nenhum log imprime o token. |
| SEG-A06 | **Rotação a cada uso:** o refresh apresentado é revogado e um novo é emitido na mesma resposta; refresh antigo passa a ser inválido imediatamente. | Janela de roubo curta e detectável. | backend | Fluxo de refresh: `revoke` + `issue` no mesmo caso de uso; teste `Deve_Invalidar_Refresh_Anterior_Quando_Renovar_Token`. |
| SEG-A07 | **Detecção de reuso:** se um refresh já consumido/revogado reaparece, revogar **toda a sessão/família** (todos os refresh e os access daquela sessão) e registrar evento de segurança com id de sessão e correlation id — **sem** o token. | Reuso é assinatura de token roubado; sem revogação em cascata o atacante mantém acesso. | backend + banco | Existe o caminho "token revogado visto de novo" e o teste `Deve_Revogar_Toda_Sessao_Quando_Refresh_For_Reutilizado`. |
| SEG-A08 | **TTL absoluto do refresh** *(parâmetro inicial: 30 dias)* e expiração persistida com o hash; refresh expirado exige login novamente. | Sessão eterna é o que transforma um roubo pontual em acesso permanente. | backend + banco | Coluna de expiração + teste de renovação após expiração. |
| SEG-A09 | **Logout real:** endpoint autenticado revoga o refresh e a sessão; o frontend descarta estado/interceptor e redireciona para o login. Logout é idempotente e funciona mesmo com o access expirado (usa o refresh). | "Logout" só no navegador deixa token válido no banco. | backend + frontend | Endpoint existe e revoga; teste de e2e/componente afirma limpeza de estado; ausência de sessão ativa após logout. |
| SEG-A10 | **Revogação em cascata de sessões** ao trocar senha autenticada, ao concluir redefinição por token e quando o admin/produto suspender a conta *(suspensão: pendente de produto — ver §8)*. | Quem teve a senha comprometida precisa derrubar o acesso do atacante de uma vez. | backend + banco | Toda mudança de credencial chama "revogar sessões do usuário"; teste afirma que refresh anterior falha após redefinição. |
| SEG-A11 | **Mensagem de login genérica** ("credenciais inválidas") e tempo de resposta equivalente para e-mail existente/inexistente. **Exceção deliberada do produto:** os ACs de HU-002/HU-003 exigem aviso claro de **e-mail duplicado no cadastro** — essa confirmação é permitida **só** no cadastro e é compensada por SEG-A12. | Enumeração de contas (quem tem conta no VIVORA revela dado de saúde por associação). | backend + frontend | No login: texto único e sem distinção; no cadastro: a mensagem existe por AC. Conferir que nenhum log de auth imprime e-mail completo. |
| SEG-A12 | **Rate limiting** nos endpoints de autenticação: login, cadastro, solicitação de recuperação e redefinição — limite combinado por IP **e** por e-mail normalizado *(iniciais: 5 falhas/conta em 15 min; 20 tentativas/IP/hora — parâmetro)*, com resposta `429` + `Retry-After` e backoff progressivo. Usar o rate limiter nativo do ASP.NET Core (sem dependência nova). | Força bruta e enumeração; e o cadastro repetido permite assédio à fila de validação (HU-005). | backend | O policy do limiter está aplicada **àqueles** endpoints (não à API inteira); teste de integração afirma `429` após N tentativas. |
| SEG-A13 | **Token de redefinição de senha** (HU-002/HU-003): opaco de CSPRNG, **uso único**, TTL **≤ 30 min** *(parâmetro)*, armazenado como hash, vinculado a um usuário e a uma emissão; reuso deve falhar; nova solicitação **revoga** o token anterior; redefinição exige token válido + a nova senha não pode ser igual à atual. | Link de "esqueci minha senha" é a rota de tomada de conta mais explorada. | backend + banco | Colunas `*_hash`/`expires_at`/`used_at`; testes: reuso negado, expirado negado, token de outro usuário negado. |
| SEG-A14 | **Troca de senha autenticada exige a senha atual**; redefinição anônima exige o token. Nunca um endpoint que aceita "nova senha" sem prova de identidade. | Um XSS/SSRF pontual não pode virar troca de senha silenciosa. | backend | Assinatura do comando exige `current_password` (autenticado) ou `token` (anônimo); teste negando sem a prova. |
| SEG-A15 | **Seed do primeiro admin** (D7): conta criada na subida por variáveis de ambiente (`VIVORA_ADMIN_EMAIL`, `VIVORA_ADMIN_PASSWORD`), com **idempotência** (não duplica se já existir), **sem senha default hardcoded**; se ausentes em produção, o seed é ignorado e o fato é logado (sem o valor). Não existe endpoint público que crie admin. | Seed com senha padrão = porta dos fundos administrativa. | backend + banco + deploy | Ler o seed: origem só de configuração, `if exists` presente, nenhum literal de senha; teste de admin seedado consegue aprovar cadastro (HU-005). |
| SEG-A16 | **Política de senha mínima:** comprimento mínimo 10 e máximo permissivo (até 128, sem truncar), sem expiração periódica arbitrária e sem exigência de complexidade punitiva. Bloqueio por lista vazada: **evolução futura** (§8). | Senha curta demais com hash forte continua fraca; complexidade sem comprimento não ajuda. | backend + frontend | Validator da senha com `MinimumLength`; teste de cadastro rejeitando senha curta; o frontend orienta antes de enviar. |
| SEG-A17 | **Armazenamento do token no navegador:** a escolha (cookie `HttpOnly + Secure + SameSite=Lax` **ou** `localStorage`/memória) deve ficar explícita em detalhamento do ADR-0007. Se cookie: exigir proteção CSRF (`SameSite` + token) em toda mutação. Se `localStorage`: registrar o trade-off (XSS rouba token) e CSP de SEG-E02 deixa de ser opcional. | O ADR fixou JWT+refresh, não o transporte no browser; sem decisão registrada, cada camada inventa uma. | frontend + backend | Revisão: se cookie → presença do filtro CSRF; se `localStorage` → nota de trade-off no ADR/Código e CSP aplicada; nunca token em `sessionStorage`/URL "só pra testar". |

---

## 3. Autorização (papéis + dono do recurso)

Regra-mestre: **papel nunca basta** — todo endpoint que recebe id de recurso responde "este recurso é deste usuário?". As regras abaixo vêm direto dos critérios de aceitação das HUs.

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-Z01 | **Negar por padrão:** toda rota declara política de acesso; as rotas anônimas são uma allowlist fechada (landing, busca HU-006, perfil público HU-004, disponibilidade pública HU-007, cadastro/login/recuperação). Um **teste de arquitetura** percorre o mapa de endpoints e falha se houver rota sem política ou fora da allowlist. | Endpoint "esquecido" aberto é o bug mais comum e não aparece em teste funcional. | backend | Existe o teste de arquitetura; a allowlist é curta e comentada; nenhuma rota nova sem entrada justificada nela. |
| SEG-Z02 | **Papéis:** `patient`, `professional`, `admin`, vindos da claim do token e avaliados por política no backend. | Base da separação paciente / profissional / administrador do VIVORA. | backend | Política por rota; teste de cada papel (HU-005: paciente e profissional tentam a fila de validação → negado). |
| SEG-Z03 | **Fila de validação (HU-005) é exclusiva de admin**: listagem, aprovação, rejeição e reenvio. Profissional e paciente recebem negação; o profissional só vê o **próprio** status/motivo. | AC explícito: "Dado que sou profissional ou paciente, quando tento acessar a fila de validação, então o acesso é negado". | backend + frontend | Testes de negação para os dois papéis; a tela não é a defesa — o endpoint tem política `admin`. |
| SEG-Z04 | **Identidade nunca vem do cliente:** `patientId`/`professionalId` de titularidade saem da autenticação, nunca do corpo/query. Endpoints de "minhas consultas", "meu prontuário", "minha agenda" não recebem id de usuário. | Um id no corpo permite operar em nome de terceiro e contorna todas as regras abaixo. | backend + frontend | Assinatura dos comandos de "meus X" sem id de usuário; teste que envia id alheio e a operação usa/valida a identidade autenticada. |
| SEG-Z05 | **Consulta é recurso com dois donos:** paciente dono **ou** profissional que a atende. Terceiro autenticado é negado (leitura e mutação). | HU-008 (o paciente vê a própria consulta), HU-009/HU-010 (cada lado age na sua). | backend | Checagem de dono no caso de uso; teste `Deve_Negar_Leitura_De_Consulta_Quando_Nao_For_Dono`. |
| SEG-Z06 | **Cancelar/remarcar:** só o paciente dono da consulta (HU-010) ou o profissional que a atende (HU-009). Nunca um terceiro, nunca admin "avulso". | Decisão de produto: cancelamento pelos dois lados — só os lados do vínculo. | backend | Mesmo portão de SEG-Z05 + teste de negação para terceiro. |
| SEG-Z07 | **Prontuário:** acesso permitido a (a) **titular** — o próprio paciente (HU-015) — ou (b) profissional com **vínculo de atendimento** ativo com aquele paciente (HU-013). Terceiro (paciente ou profissional sem vínculo) é negado. | É a regra LGPD central do produto e o AC de negação aparece em HU-012 (AC 4), HU-013 (AC 3) e HU-015 (AC 3). | backend | A regra existe **uma vez** no caso de uso; três testes de negação, um por HU. |
| SEG-Z08 | **Vínculo sobrevive ao cancelamento:** cancelamento de consulta **não** remove o vínculo nem o acesso ao prontuário (HU-013 AC 2). O vínculo nasce no agendamento (HU-008 AC 6). | "Quem já atendeu não perde o contexto" — e a remoção do vínculo apagaria histórico clínico de quem precisa dele. | backend + banco | Teste `Deve_Manter_Acesso_Ao_Prontuario_Quando_Consulta_For_Cancelada`; nenhum `DELETE` de vínculo no fluxo de cancelamento. |
| SEG-Z09 | **Lista de pacientes do profissional** retorna apenas vinculados, com o filtro executado **na origem dos dados** (Premissa V), nunca filtrado em memória. | Vazamento em massa por listagem é pior que IDOR pontual. | backend + banco | Consulta com `join`/filtro de vínculo no `IQueryable`; teste de integração confirma que paciente sem vínculo não aparece. |
| SEG-Z10 | **Registro de atendimento (HU-012):** criar/editar apenas o **autor**, apenas em consulta **realizada**; ler por vínculo. Editar registro de outro autor é negado. | ACs: "consulta ainda não realizada → indisponível", "o autor o edita", "profissional sem vínculo → negado". | backend | Regras no caso de uso + 3 testes de bloqueio (sem vínculo, consulta não realizada, autor errado). |
| SEG-Z11 | **Agendar (HU-008):** visitante é `401` e nenhuma consulta é criada; paciente agenda para si. Conflito de horário continua garantido no banco (ADR-0005), não por checagem em memória. | Autorização e integridade da agenda são o mesmo portão. | backend + frontend | Guard de autenticação na rota; teste de visitante; constraint `EXCLUDE` presente na migration. |
| SEG-Z12 | **Perfil/consulta de terceiros:** leitura pública só de perfil **publicado** (aprovado na HU-005 **e** completo na HU-004). Perfil pendente/rejeitado não aparece na busca nem por id direto. | AC de HU-003: "pendente usa tudo, exceto aparecer na busca" — a mesma regra tem de valer para acesso direto por id. | backend + banco | Filtro de publicação na consulta; teste `Deve_Negar_Perfil_Pendente_Quando_Acesso_Direto_Por_Id`. |
| SEG-Z13 | **Admin não tem acesso clínico por padrão:** o papel admin habilita a fila de credenciamento (HU-005) e nada de prontuário. Se o produto quiser acesso administrativo a dado clínico (suporte/disputa), precisa de HU com trilha de auditoria — **pendente de produto**. | Menor privilégio sobre dado sensível; nenhuma HU dá esse acesso hoje. | backend | Nenhuma rota clínica com política `admin`; se surgir, vem com HU + auditoria (revisão bloqueia sem isso). |
| SEG-Z14 | **Negação não vaza conteúdo:** `401` sem autenticação, `403` sem autorização, sem título/conteúdo do recurso negado no `ProblemDetails` (Premissa X) — mensagem que não revela dados clínicos ao terceiro. | Uma negação "explicativa" entrega o que se quis esconder. | backend + frontend | Corpo de erro da negação revisado; teste afirma 403 e corpo sem campos de conteúdo clínico. |
| SEG-Z15 | **Autorização no caso de uso, uma só vez.** Proibido duplicar a regra no frontend e proibido implementá-la em endpoint/filter separável do caso de uso (Premissa II). O frontend pode ocultar controles, mas o backend decide. | Regra duplicada diverge; a cópia do frontend é a que fica desatualizada. | backend + frontend | Revisão: nenhuma condição de acesso "só no componente"; componente testado contra API real/mock que devolve 403. |

### Matriz de acesso (referência rápida para revisão e testes)

| Recurso | anônimo | paciente dono | paciente terceiro | profissional vinculado | profissional sem vínculo | admin |
|---|---|---|---|---|---|---|
| Landing / busca (HU-001, HU-006) / perfil publicado (HU-004) | ✔ | ✔ | ✔ | ✔ | ✔ | ✔ |
| Perfil **não** publicado (HU-003) | ✗ | ✗ | ✗ | só o próprio | só o próprio | ✔ (fila HU-005) |
| Disponibilidade do profissional (HU-007) | ✔ só grade publicada | ✔ | ✔ | só a própria (edita a própria) | só a própria (edita a própria) | ✗ (sem HU que dê esse acesso) |
| Agendar consulta (HU-008) | ✗ (`401`) | ✔ (para si) | ✗ | ✗ | ✗ | ✗ |
| Consulta (detalhe/cancelar/remarcar — HU-008/009/010) | ✗ | ✔ | ✗ | ✔ (a sua) | ✗ | ✗ |
| Prontuário / histórico clínico (HU-012/013) | ✗ | ✔ (titular, HU-015) | ✗ | ✔ (vínculo, mesmo cancelado) | ✗ | ✗ |
| Registro de atendimento — escrever (HU-012) | ✗ | ✗ | ✗ | ✔ só autor e consulta realizada | ✗ | ✗ |
| Fila de validação de cadastro (HU-005) | ✗ | ✗ | ✗ | ✗ | ✗ | ✔ |

Notas da matriz: (a) o visitante navega na busca e no perfil publicado — o login é exigido **só para agendar** (HU-006 AC 5); (b) o que pode ser público é apenas **grade publicada**: exceções de agenda, consultas e qualquer lista de pacientes nunca são leituras anônimas; (c) célula não listada = **negar** (SEG-Z01); (d) "vínculo" inclui o caso de consulta cancelada (SEG-Z08).

---

## 4. LGPD e dados (AGENTS.md · Premissa VI)

### 4.1 Mapa de dados do VIVORA

| Dado | Classificação | Origem | Onde circula |
|---|---|---|---|
| nome, e-mail, hash de senha, id de conta | **pessoal** | HU-002, HU-003 | conta, login, e-mails transacionais |
| registro no conselho, especialidades, status de cadastro, motivo de rejeição | **pessoal** (identificação/qualificação profissional) | HU-003, HU-005 | fila de validação, perfil |
| local de atendimento, cidade/região | **pessoal** (não sensível em si; permite localização) | HU-004 | perfil público, busca |
| vínculo paciente–profissional | **pessoal tratado como sensível** — revela que a pessoa busca/está em atendimento em saúde | HU-008 | prontuário, listagem do profissional |
| consulta agendada/realizada/cancelada (data, hora, profissional, especialidade) | **sensível — dado de saúde** | HU-008/009/010 | listas, e-mails de comunicação (HU-011) |
| registro de atendimento (avaliado, combinado, conduzido), pedido de exame (HU-014), prontuário consolidado | **sensível — dado de saúde** | HU-012/013/014/015 | prontuário, apenas por vínculo/titularidade |

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-L01 | **Regra única de acesso ao prontuário:** vínculo **ou** titularidade, implementada no caso de uso (SEG-Z07), aplicada em toda leitura agregada (lista de pacientes, prontuário completo, detalhe de consulta). | Prontuário é o dado mais sensível do produto; regra espalhada é regra vazada. | backend | Uma única abstração/decisão de acesso clínico; nenhuma consulta de prontuário fora dela. |
| SEG-L02 | **Proibido dado clínico, dado de crença/religião, origem étnica-racial, senha, token, documento ou e-mail completo em logs, traces e métricas** (Premissa VI). Logs de casos clínicos usam **ids opacos** + correlation id; dado pessoal em log é mascarado (ex.: `t***@domain`). | Trace/SQL logado é o vazamento mais frequente de dado de saúde (ADR-0010 propaga `traceparent` até o SQL). | backend + frontend | Nenhum `Log*` com conteúdo de registro clínico/nome/e-mail; log de query de prontuário sem parâmetros legíveis de saúde; teste que captura os logs da requisição e afirma a ausência do texto registrado. |
| SEG-L03 | **O produto não coleta crença, religião, orientação, política, origem ou biometria.** Proibido adicionar esse campo sem HU que o peça. | Menor privilégio de coleta: dado sensível não coletado não pode vazar. | backend + banco + frontend | Diff de schema/DTO revisado: campo novo sensível sem HU correspondente é bloqueante. |
| SEG-L04 | **Minimização no perfil público (HU-004 AC 2):** o endpoint público devolve **allowlist** de campos — nome profissional, especialidades, local de atendimento (cidade/região). Proibido e-mail, telefone, documento, registro no conselho, status de cadastro e qualquer dado clínico. | AC literal: "nada de dados pessoais ou clínicos". Endpoint público é lido por qualquer um. | backend + frontend | DTO público com poucos campos e teste de contrato afirmando o conjunto exato de campos (whitelist, não blacklist). |
| SEG-L05 | **Minimização de coleta:** só persistir o campo que a HU exige (HU-002: nome/e-mail/senha; HU-003: dados pessoais + conselho + especialidades). Proibido coluna "por garantia" sem HU. | Dado desnecessário amplia o dano de qualquer vazamento e contraria o princípio LGPD da skill. | backend + banco | Schema novo justificado por AC; revisão pergunta "qual HU pede este campo?". |
| SEG-L06 | **Nada sensível em URL/query string:** token de reset só no path da página (nunca query da API), e-mail/senha/documento nunca em query; `Referrer-Policy: no-referrer` na página de redefinição; o log de requisição **mascara o path** de reset. | Query vazia em log de servidor, proxy, histórico e `Referer`. | backend + frontend | Rota de reset e o link gerado revisados; log de acesso não imprime o token; CSP/headers de SEG-E02 presentes. |
| SEG-L07 | **E-mails transacionais (HU-011) com o mínimo necessário:** confirmação/lembrete/cancelamento trazem data, hora e profissional; **nunca** conteúdo clínico, diagnóstico ou pedido de exame no corpo. Assunto sem dado clínico. | SMTP é canal não confidencial; e-mail fica em caixas de terceiros e em backups. | backend | Corpo do template revisado; teste de template afirma que conteúdo clínico não entra. |
| SEG-L08 | **Sem exclusão silenciosa de dado clínico:** nenhuma ação de app apaga registro de atendimento ou prontuário (HU-012: exclusão fora de escopo). Exclusão/retensão é **pendente de produto** (§8). | Perda de histórico clínico é dano ao cuidado e passaporte para disputa legal. | backend + banco | Nenhum `DELETE`/soft-delete de entidades clínicas no diff; se aparecer, exige HU + decisão de produto. |
| SEG-L09 | **Exportação/download de prontuário não existe** no escopo atual (HU-015 fora de escopo). Proibido criar endpoint de export improvisado. | Exportação sem autenticação forte é vazamento em massa de dado sensível. | backend | Nenhum endpoint `export`/`download` sem HU; revisão bloqueia. |
| SEG-L10 | **Direitos do titular:** acesso (HU-015) já cobre "acesso aos próprios dados". Correção, exclusão, portabilidade e anonimização **não têm HU** — **pendente de produto**. Enquanto não existir HU, não implementar rota "por conta própria". | Rota improvisada sem regra de produto cria precedente errado sobre dado sensível. | produto → depois backend | Revisão não exige; exige que não exista implementação sem HU. |
| SEG-L11 | **Correlação auditável:** toda requisição que lê dado clínico carrega correlation id (Premissa VI) e o registra com id do usuário e id do recurso — base para futura auditoria de acesso ao prontuário (**evolução futura**, §8). | Sem trilha mínima hoje, a auditoria LGPD pedida depois não tem o que ler. | backend | Correlation id presente no log do caso de uso clínico; ids, não conteúdo. |

---

## 5. Segredos e configuração

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-C01 | Todo segredo (connection string, chave de assinatura JWT, credenciais SMTP, credenciais do admin seed) vive em **variável de ambiente / secret store**. Proibido segredo em código, `appsettings*.json` comitado, `docker-compose.yml` versionado que aponte para ambiente real, e no bundle do frontend (`environment.ts` é público). | Repositório é lido por todo colaborador e por scanners; bundle do browser é texto público. | backend + frontend + deploy | Diff sem literal que pareça credencial; `appsettings` só com nomes/chaves, nunca valores; `ape-git` barra segredo no commit. |
| SEG-C02 | **Seed do admin (D7):** e-mail e senha vêm de variáveis de ambiente; sem senha default no código; seed idempotente; em produção sem as variáveis, não se cria admin e o evento é logado (sem valor). Nomes das variáveis documentados no detalhamento do ADR-0007. | Conta admin com senha padrão é a tomada de conta mais barata do sistema. | backend + deploy | Ler o seed e as variáveis de ambiente do ambiente; teste de seed não contém senha literal. |
| SEG-C03 | **Chave de assinatura de token** com entropia mínima 256 bits, única por ambiente. Trocar a chave derruba access tokens (curtos) e exige novo login — aceitável pelo TTL de 15 min. | Chave fraca/compartilhada permite forjar papel admin. | backend + deploy | Origem da chave na configuração; nenhum valor de dev copiado para config de produção. |
| SEG-C04 | **Usuário do banco com menor privilégio em produção:** papel da aplicação sem DDL; migrations executadas por usuário/mecanismo separado. Em dev o compose local pode usar dono do schema (exceção documentada em `infra/docker-compose.yml`). | SQL injetado ou bug de migration com usuário DDL vira perda de dados. | banco + deploy | Config de conexão de produção revisada; a exception de dev está comentada no compose (já está, ADR-0012). |
| SEG-C05 | **Segredo vazou no histórico do git → rotacionar**, não só apagar o arquivo (regra compartilhada com `ape-git`). | Histórico continua exportável. | todos | Se o diff remove segredo, a revisão exige a rotação registrada na entrega. |
| SEG-C06 | **Config por ambiente sem afrouxamento acidental:** CORS/Scalar/HTTPS/seed comportam-se diferente em dev vs produção por configuração explícita (ver SEG-E05). Proibido desabilitar proteção "pra testar" sem nota com prazo de reversão (restrição 2 da `ape-seguranca`). | Config de dev que viaja para produção é a falha mais comum de deploy. | backend + deploy | Diff de `Program.cs`/configs lido ambiente por ambiente; nenhuma proteção condicionada a `IsDevelopment()` sem necessidade real. |

---

## 6. Superfície exposta

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-E01 | **CORS com origens explícitas**, negar por padrão: dev `http://localhost:4200`, produção o domínio publicado; métodos e headers mínimos; `AllowCredentials` só com origem explícita. **Proibido `*`** em API autenticada. | CORS aberto com credenciais permite que qualquer site leia dados do usuário logado. | backend | Lista de origens vinda de configuração; nenhum `AllowAnyOrigin`/`WithOrigins("*")` no diff; teste de integração com origem não listada → sem `Access-Control-Allow-Origin`. |
| SEG-E02 | **Headers mínimos** em respostas da API e do shell do frontend: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` + `frame-ancestors 'none'`, `Referrer-Policy: no-referrer`, **CSP** (ainda permissiva na primeira entrega, com aperto registrado como débito) e `Strict-Transport-Security` em produção. | Cliquejacking, sniffing de conteúdo e roubo de token via XSS são as vias práticas contra uma SPA. | backend + frontend | Middleware de headers no diff; CSP presente mesmo que simples; teste de integração afirma os headers; aperto de CSP registrado se adiado. |
| SEG-E03 | **Conteúdo livre é texto puro.** Conteúdo clínico (HU-012) e dados de credenciamento são renderizados como texto; **proibido** `[innerHTML]`, `bypassSecurityTrust*` ou interpolação de HTML sem sanitização justificada. | Registro clínico é texto digitado por terceiro: um payload ali executa no navegador de outro profissional/paciente (XSS armazenado → roubo de token, violação de prontuário). | frontend | Nenhum uso das APIs de bypass no diff; se houver, exige sanitização + justificativa; teste de componente afirma que `<script>`/`<img onerror>` aparece como texto. |
| SEG-E04 | **Validação de entrada na borda com FluentValidation** em todo comando/consulta: tipos, comprimentos máximos, enums por whitelist (especialidades do catálogo fixo), paginação limitada (10/100 — Premissa V). Conteúdo clínico com **limite de tamanho** *(inicial: 20 000 caracteres — parâmetro)*. E-mail normalizado (trim + minúsculas) antes de validar unicidade. | Primeira barreira contra abuso, stored payload e requisição gigante; a normalização evita conta duplicada por variação de e-mail. | backend + frontend | Validator por endpoint no diff (nenhum handler recebendo DTO sem validator); teste de rejeição para campo acima do limite e para `pageSize=1000`. |
| SEG-E05 | **Scalar apenas em dev/staging:** o mapa de documentação é desabilitado por configuração em produção (ou, se mantido, protegido por papel admin). | Documentação exposta em produção entrega o mapa completo da API a quem varre o domínio. | backend | Condicionais de configuração revisadas; teste/verificação de que `/scalar` não responde no ambiente de produção. |
| SEG-E06 | **Sem SQL dinâmico por concatenação.** EF Core parametriza; `FromSqlRaw`/`ExecuteSqlRaw` apenas com constantes/parâmetros (migrations e a criação de `btree_gist`/`EXCLUDE` do ADR-0005). | Injeção é bloqueante em qualquer contexto, mesmo "só em relatório interno". | backend + banco | Nenhum `$`/interpolação/`+` montando SQL no diff; `FromSql` com placeholders explícitos. |
| SEG-E07 | **Erro público genérico + correlation id** (Premissa X): `ProblemDetails` sem stack trace, sem tipo de exceção, sem SQL, sem dado pessoal — o detalhe fica no log do servidor. | Mensagem técnica vazia em schema e conteúdo de banco para o atacante. | backend + frontend | Corpo de erro 500 em teste de integração; nenhum `ToString()` de exceção na resposta. |
| SEG-E08 | **Dependências:** lockfile versionado; toda dependência nova passa por "é mantida? é conhecida? qual o footprint?" (a régua da `ape-seguranca` reforça a regra dos especialistas). Auditoria no CI: `dotnet list package --vulnerable` (backend) e `npm audit` (frontend). Vulnerabilidade crítica em dependência direta é tratada no fluxo atual. | Supply chain é a rota de comprometimento mais barata de um app novo. | backend + frontend + deploy | CI (ADR-0011) com os dois passos; diff de `.csproj`/`package.json` justificado; nada de pacote "só pra facilitar". |
| SEG-E09 | **Upload ainda não existe no escopo** (HU-003: documentos comprobatórios fora de escopo). Se surgir HU de upload, entram como requisito: validar tipo real (não só extensão), limite de tamanho, nome gerado (nunca o nome enviado), armazenamento fora da raiz servida e autorização por dono. | Path traversal e execução de arquivo enviado são os riscos clássicos; registrar agora evita que a HU implemente solto. | backend (quando existir HU) | Revisão bloqueia upload sem esses quatro pontos; sem HU, nenhum endpoint de upload é aceito. |

---

## 7. Transporte

| ID | Requisito (o quê) | Por quê | Quem | Como a code-review confere |
|---|---|---|---|---|
| SEG-T01 | **HTTPS obrigatório em produção:** redirecionamento HTTP→HTTPS, HSTS, TLS ≥ 1.2, cookie `Secure`. Em dev local, HTTP em `localhost` é aceitável e documentado. | Token e dado clínico em trânsito; HSTS evita downgrade. | backend + deploy | Config de produção com HSTS/redirect; nenhum cookie sem `Secure` fora de dev. |
| SEG-T02 | **SMTP local só em dev (Mailpit — ADR-0009/ADR-0012):** host/credenciais por variável de ambiente; em dev sem credencial real; proibido apontar o compose/`appsettings.Development` para provedor de e-mail produtivo. | E-mail de recuperação indo para o provedor real em teste dispara senha de verdade para fora; credencial SMTP comitada. | backend + deploy | `docker-compose.yml` sem credencial real (já cumprido: senha `vivora` dev-only); config de produção só por env; teste de envio usando substituto de SMTP, nunca o Mailpit compartilhado. |
| SEG-T03 | **Nenhum segredo ou token em URL de e-mail além do necessário:** link de reset aponta para a página da SPA com o token, servida em HTTPS, sem `Referer` externo (SEG-L06). | O link do e-mail é copiado, reencaminhado e passa por servidores de terceiros. | backend + frontend | Template do e-mail revisado; URL sem query sensível e sem credencial de sessão. |

---

## 8. Pendências e evoluções (não são requisitos atuais)

### 8.1 Pendente de produto (o produto decide; a segurança não decide por ele)

| # | Pendência | Por que é do produto | Onde foi sinalizado | O que a segurança exige quando for decidido |
|---|---|---|---|---|
| P1 | **Direitos do titular**: correção, exclusão, portabilidade/exportação e anonimização de dados | Nenhuma HU cobre; HU-015 coloca fora de escopo | HU-015 (fora de escopo e sugestões) | Rota autenticada só para o titular, confirmação forte (re-autenticação + senha), trilha de auditoria, efeito sobre prontuário definido por regra de negócio |
| P2 | **Retenção e destino de prontuário/vínculo ao encerrar conta** | Definir se o prontuário sobrevive, por quanto tempo e o que é anonimizado | HU-013 (sugestões) | Regra explícita de retenção + política de exclusão/anonimização no banco; proibido decisão implícita "fica para sempre" sem registro |
| P3 | **Auditoria/log de acesso ao prontuário** (quem viu o quê, quando) | Decisão de produto/backlog (vira HU) | HU-012 e HU-013 (sugestões) | Registro com autor, titular, tipo de acesso e timestamp; sem conteúdo no registro; retenção definida |
| P4 | **Criação/gestão de contas de administrador** (segundo admin em diante, remoção, suspensão) | HU-005 coloca explicitamente fora de escopo; D7 sugeriu uma HU de apoio | HU-005 (fora de escopo), D7 em `.ape/memory.md` | Admin-only, rate limit, trilha de auditoria e revogação de sessões ao remover/suspender (SEG-A10) |
| P5 | **Suspensão/banimento de profissional publicado** | Sem HU | HU-005 (fora de escopo) | Ao suspender: perfil sai da busca + sessões revogadas + vínculo/prontuário preservados |
| P6 | **Política de privacidade, base legal e textos de consentimento** | Conteúdo e jurídico | AGENTS.md (LGPD), HU-001 | Link na criação de conta e na landing; texto que descreve o compartilhamento por vínculo |
| P7 | **Limite/registro de rejeições em série na fila de validação** | Regra operacional do produto | HU-005 (sugestões) | Auditoria de quem analisou + limite por período; hoje só o rate limit SEG-A12 protege o cadastro |
| P8 | **Registro no conselho duplicado entre contas** | Ainda sem regra de produto | HU-003 (sugestões) | É superfície de abuso/enumeração: se virar regra, vale a SEG-A12 no cadastro |
| P9 | **Envio de documentos comprobatórios** | Fora de escopo | HU-003 (fora de escopo) | Ativam os requisitos de upload SEG-E09 |
| P10 | **E-mail de recuperação pelo canal da HU-011 ou envio próprio básico** | Depende do sequencing do produto/backlog | HU-002 (sugestões) | Qualquer caminho: token nunca no corpo logado, template sem dado clínico (SEG-L07) |

### 8.2 Pendente de detalhamento técnico (a `ape-blueprint`/ADR-0007 fecha; não reabre a decisão)

**Fechados pela entrega da HU-002** (2026-12-10 — detalhamento, não reabre decisão):

- **Transporte do token no browser (SEG-A17):** cookie **`HttpOnly` + `Secure` + `SameSite=Strict`** chamado `vivora_refresh`, com **`Path=/api/identidade/sessoes`** (só as rotas de sessão recebem o cookie) + refresh **rotativo** a cada renovação. O access JWT vive **somente em memória** do SPA (Signals) — proibido em `localStorage`/`sessionStorage`/URL. Proteção CSRF das mutações por cookie: header custom **`X-Vivora-CSRF`** obrigatório em `renovacao` e `sair` (ausência ⇒ `400` antes de consumir token). Registrado em [fluxos/renovacao-e-logout-de-sessao.md](../fluxos/renovacao-e-logout-de-sessao.md).
- **Nomes das chaves de configuração (SEG-A03, SEG-A08, SEG-A12, SEG-A13):** `Auth:Jwt:SigningKey` (segredo **só por variável de ambiente**, Base64 ≥ 32 bytes — a composição falha sem ela, SEG-C03), `Auth:Jwt:AccessTokenMinutes` (15), `Auth:Jwt:RefreshTokenDays` (30), `Auth:Jwt:PasswordResetMinutes` (30), `Auth:Jwt:Issuer` / `Auth:Jwt:Audience`, `Auth:RateLimit:RequestsPerIpPerHour` (20) e o portão por conta (5 falhas em 15 min) fixado no código; e-mail: `Email:Smtp:*` (`UserName`/`Password` só por ambiente), `Email:ClientBaseUrl`, `Email:MaxAttempts`, `Email:BackoffMinutes`, `Email:Worker:*`. Seed do admin (SEG-A15/A02) permanece pendente — chega com a HU-005.
- **Pendente que a HU-002 não fecha:** o contador de falhas por conta (SEG-A12) é **em memória do processo** — correto para a instância única do ADR-0012; multi-instância exige tracker compartilhado (rede ou banco). Assumido na revisão da HU-002.

### 8.3 Evolução futura (explicitamente **não** requisito atual)

MFA/2FA; KMS/HSM ou hardware security module; criptografia de coluna em repouso gerenciada pela aplicação; SSO/OAuth com provedores externos; WAF/IDS e rate limiting global; detecção de anomalia de acesso ao prontuário; verificação de senha contra lista vazada (SEG-A16); pentest externo; exportação assinada do prontuário. Nada disso é cobrado no portão de revisão de agora.

---

## 9. Checklist — requisitos que viram critério do portão de revisão

A `ape-code-review` usa esta lista na seção "Segurança". **Bloqueante** = impede o commit; **Importante** = corrige no mesmo fluxo, com justificativa se adiado.

| # | O que olhar no diff | IDs | Severidade |
|---|---|---|---|
| 1 | Algum segredo/credencial/chave literal no código, config comitada ou compose de ambiente real? Se sim: bloqueante + avisar o usuário para **rotacionar** | SEG-C01–C03, SEG-C05 | Bloqueante |
| 2 | Hash de senha via biblioteca consolidada (BCrypt), custo configurado e upgrade de hash presente; nada de MD5/SHA sobre senha; senha/hash nunca em log ou DTO | SEG-A01, SEG-A02 | Bloqueante |
| 3 | Claims do JWT mínimas (sem e-mail/nome/documento/dado clínico) e TTL curto aplicado; assinatura, `iss`, `aud`, `exp` validados | SEG-A03, SEG-A04 | Bloqueante |
| 4 | Refresh opaco guardado como **hash**, rotacionado a cada uso, reuso derruba a sessão inteira, expira; logout revoga no servidor | SEG-A05–SEG-A09 | Bloqueante |
| 5 | Token de reset: opaco, com hash, TTL curto, uso único, novo pedido revoga o anterior, reuso testado e negado | SEG-A13, SEG-A14 | Bloqueante |
| 6 | Rate limiting em login, cadastro, recuperação e redefinição (por IP **e** por conta), com `429` testado | SEG-A12 | Bloqueante |
| 7 | Seed do admin só por variáveis de ambiente, idempotente, sem senha default; nenhum endpoint público de criação de admin | SEG-A15, SEG-C02 | Bloqueante |
| 8 | Toda rota nova declara política de acesso **e** a allowlist anônima continua curta e justificada (teste de arquitetura verde) | SEG-Z01, SEG-Z02 | Bloqueante |
| 9 | **IDOR:** cada endpoint que recebe id de recurso (consulta, prontuário, registro, perfil) checa dono/vínculo/titular **no caso de uso**, e existe teste de acesso de terceiro que falha | SEG-Z04, SEG-Z05, SEG-Z07, SEG-Z10, SEG-Z12 | Bloqueante |
| 10 | Titularidade vem da autenticação, nunca do corpo/query (`patientId` enviado pelo cliente é sinal de defeito) | SEG-Z04 | Bloqueante |
| 11 | Prontuário acessível só por vínculo (sobrevive ao cancelamento) ou titularidade; listagem do profissional filtra no banco | SEG-Z07–SEG-Z09, SEG-L01 | Bloqueante |
| 12 | Admin sem acesso a dado clínico; nada de rota clínica liberada para o papel admin | SEG-Z13 | Bloqueante |
| 13 | Dado clínico/pessoal em log, trace, métrica, mensagem de erro ou e-mail? (inclusive parâmetro de query de prontuário no log de SQL) | SEG-L02, SEG-L07, SEG-E07 | Bloqueante |
| 14 | Campo novo sensível no schema/DTO sem HU que o peça; coluna ou payload "por garantia" | SEG-L03, SEG-L05 | Bloqueante |
| 15 | Endpoint público devolve **allowlist** de campos (perfil público HU-004) — teste de contrato com o conjunto exato | SEG-L04 | Bloqueante |
| 16 | `DELETE`/soft-delete de registro clínico, prontuário ou vínculo sem HU | SEG-L08 | Bloqueante |
| 17 | SQL montado por concatenação/interpolação (inclusive em `FromSql`) | SEG-E06 | Bloqueante |
| 18 | CORS com origem curinga/`AllowAnyOrigin` em API autenticada, ou headers de SEG-E02 ausentes | SEG-E01, SEG-E02 | Bloqueante |
| 19 | Scalar/documentação habilitada em produção; configuração de dev vazando para produção | SEG-E05, SEG-C06 | Bloqueante |
| 20 | Bypass de XSS no Angular (`[innerHTML]`, `bypassSecurityTrust*`) renderizando conteúdo de terceiros | SEG-E03 | Bloqueante |
| 21 | Endpoint sem validator de entrada, sem limite de tamanho de texto livre ou de paginação | SEG-E04 | Importante |
| 22 | Token/segredo/documento em query string; log de rota de reset expondo o token | SEG-L06, SEG-T03 | Importante |
| 23 | Dependência nova sem justificativa de manutenção/footprint; auditoria de dependências ausente no CI | SEG-E08 | Importante |
| 24 | Armazenamento do token no browser sem a decisão registrada (cookie ⇒ CSRF; `localStorage` ⇒ trade-off + CSP) | SEG-A17, SEG-E02 | Importante |
| 25 | Proteção desabilitada "pra testar" sem nota com prazo de reversão | SEG-C06 | Importante |

**Regra de ouro da revisão:** se o diff toca autenticação, autorização, dado clínico, token, CORS ou dependência nova **sem** requisito desta lista citado no plano da `ape-pair`, ele volta para análise de impacto — não se corrige "por cima" durante a revisão (restrição 1 da `ape-seguranca`).

---

## 10. Referências

- Skill régua: `.opencode/skills/ape-seguranca/SKILL.md` · revisor: `.opencode/skills/ape-code-review/SKILL.md` (seção "Segurança").
- Decisões: `.ape/config.yaml`, `.ape/memory.md` (D1–D10; ADR-0001 módulos, ADR-0005 `EXCLUDE` de agenda, ADR-0007 identidade/JWT/refresh, ADR-0009 notificações/SMTP, ADR-0010 observabilidade/correlação, ADR-0011 CI, ADR-0012 compose dev).
- Constituição: `docs/engenharia/constitution.md` — Premissa VI (observabilidade sem dado sensível em log), Premissa X (erros estruturados sem vazar interno), Premissas I, II e V (testes de autorização, regra única, filtro na origem).
- HUs de origem das regras de acesso: HU-002, HU-003, HU-004, HU-005, HU-008, HU-012, HU-013, HU-015.
- Nota de documentação: este arquivo precisa ser indexado por `docs/README.md` quando a `ape-docs` gravar o índice (o validador `validate_docs_structure.py` marca doc não indexado como erro; a pasta `arquitetura/` já é território conhecido).

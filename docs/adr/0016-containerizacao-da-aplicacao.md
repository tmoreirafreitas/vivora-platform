# ADR-0016: Conteinerização da aplicação — imagem por projeto, compose único, segredos por ambiente

**Status:** Aceita — aprovada pelo usuário em 2026-12-14 (requisito novo: deploy da aplicação em container). Substitui o **item 1 do ADR-0012** ("nenhum serviço de aplicação no compose, app no host"); os demais itens do ADR-0012 continuam vigentes.
**Data:** 14/12/2026
**Relacionados:** ADR-0002 (backend .NET — `dotnet run` no host continua caminho de desenvolvimento), ADR-0003 (frontend Angular — `ng serve` no host continua), ADR-0012 (mesmo arquivo de composição, infra no mesmo rede), ADR-0011 (Testcontainers e a mesma imagem do banco), ADR-0007 (tokens em cookie, CORS por origem explícita), ADR-0009 (SMTP), ADR-0004/0005 (schema só por migration e `btree_gist`), constituição (Premissas VI, VII, IX)

## Contexto

O ADR-0012 decidiu um ambiente local **de infraestrutura apenas** (Postgres 17 + Mailpit) com a aplicação no host, porque a forma de deploy ainda não era decisão e o atrito de *debug* de .NET e de recarregamento do Angular dentro de container em Windows é real. O próprio ADR registrou essa porta: *"adotável por novo ADR quando existir requisito de deploy em container"*.

O requisito apareceu. O usuário pede o sistema conteinerizado: cada projeto com sua imagem, subida por docker-compose, e a configuração do aplicativo — hoje parcialmente em `appsettings.json`/`appsettings.Development.json` — vivendo no ambiente, com `.env` não versionado e um exemplo versionado que documenta as variáveis. Pediu também que as credenciais do desenvolvimento no host não trafeguem pelo sistema (variáveis de ambiente e arquivos do repositório), usando *user secrets* do .NET.

O que o aplicativo já lê do ambiente é hoje disperso: conexão do banco (fixada no arquivo de desenvolvimento, comitada), chave de assinatura do JWT (obrigatória por ambiente, fail-fast), emissor/audiência dos tokens, parâmetros de limitação de autenticação, origens de CORS, canal de e-mail (SMTP, remetente, retentativa, worker) e a semente do primeiro administrador. Nenhuma dessas é segredo exceto a chave de assinatura, as credenciais SMTP e a senha do admin — e essas três nunca entram em arquivo versionado.

## Problema

Conteinerizar api e SPA sem violar as decisões vigentes:

1. **Estrutura de código por projeto** — backend e testes só sob `VIVORA_SERVICE/`, frontend e testes só sob `VIVORA_CLIENT/`. Onde vive a definição da imagem?
2. **Schema por migration do aplicativo** (ADR-0012 item 2) — o container não pode criar um caminho paralelo de schema.
3. **Segredo nunca em arquivo versionado** e fail-fast sem vazar valor quando falta.
4. **Testes de integração imutáveis** (ADR-0011) — a suíte roda contra Testcontainers com host in-process; nada do ambiente pode interferir.
5. **Infra isolável** — o desenvolvedor precisa subir só banco e SMTP para depurar a aplicação no host e para rodar a suíte.
6. **Mesma experiência de acesso** — as URLs de hoje (`localhost:4200` para a SPA, `localhost:5000` para a API) não devem mudar, porque o contrato de CORS, o cookie de *refresh* (`Path=/api/auth`) e os links de e-mail dependem delas.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Manter a aplicação no host** (ADR-0012 como está) | Zero atrito de *debug*; nenhuma paridade com deploy | Rejeitada: o requisito novo é exatamente a paridade com o deploy — dois ambientes que nunca correm o mesmo artefato não descobrem falha de container, de proxy ou de variável de ambiente |
| **Um docker-compose por projeto** (`infra/` + `VIVORA_SERVICE/docker/` + `VIVORA_CLIENT/docker/`) | Cada projeto é autossuficiente | Rejeitada: subir tudo exige compor três arquivos e declarar rede/volumes em dois lugares; a regra de estrutura por projeto exige a **definição da imagem** no projeto, não um ambiente por projeto |
| **Dockerfiles em `infra/docker/`** | Um lugar só para docker | Rejeitada: a imagem é artefato do projeto — mover a definição de build para fora de `VIVORA_SERVICE/`/`VIVORA_CLIENT/` viola a Premissa VII e a estrutura declarada no projeto |
| **Dev-server do Angular dentro do container** (`ng serve` em container) | Recarregamento "no container" | Rejeitada: rebuild em Windows dentro do container é lento e não representa o deploy — o deploy serve o **build**, não o dev-server |
| **SPA servida por nginx com proxy `/api` para a api** | Paridade com o *reverse proxy* real; mesma URL externa; a origem no navegador é uma só | **Adotada** |
| **Perfil `app` no compose** (default = só infra) | Default instantâneo, sem rebuild acidental | Rejeitada pelo pedido explícito do usuário: o default deve subir tudo; infra-only continua disponível nomeando os serviços — o mecanismo é o mesmo do comando que a suíte já usa |
| **Segredos do container por *secrets* do compose** (arquivos montados em `/run/secrets/`) | Mais perto do deploy real; segredo fora das variáveis de ambiente do container | Adiada: exige uma fonte de configuração nova no aplicativo e testes para ela; entra por ADR próprio quando existir ambiente de produção |
| **Segredos do container via `.env` não versionado** | Simples, uma fonte só; valor descartável em dev | **Adotada** para dev; produção escolhe *secret store* quando o provedor for escolhido |
| **Credenciais do dev no host em variáveis de ambiente** | Idêntico ao container | Rejeitada: credencial exportada no shell fica visível para qualquer processo filho e sobrevive na sessão; o dev .NET tem mecanismo nativo para isso |
| **User secrets do .NET para o dev no host** | Fora do repositório e fora das variáveis do shell; mecanismo nativo do framework; nada a criar | **Adotada** — mesma regra de "não inventar criptografia/config": usa o mecanismo consolidado |

## Decisão

A aplicação passa a ter **uma imagem por projeto**, subida pelo **mesmo docker-compose de infraestrutura**, com o ambiente como fonte da configuração.

1. **Definição de imagem dentro de cada projeto**: `VIVORA_SERVICE/docker/Dockerfile` (multi-stage — SDK publica em `Release`, runtime ASP.NET executa o publicado) e `VIVORA_CLIENT/docker/Dockerfile` (multi-stage — Node faz `npm ci` + build de produção, nginx serve o resultado) e `VIVORA_CLIENT/docker/nginx.conf`. Cada projeto tem `.dockerignore` próprio na raiz do contexto de build (exclui `bin/`, `obj/`, `node_modules/`, `dist/`, `.angular/`, `.env`). O contexto de build é a pasta do projeto — nada de código fora dela (Premissa VII).

2. **Um único arquivo de composição** em `infra/docker-compose.yml`: `postgres` e `mailpit` (infra, como no ADR-0012) + `api` + `client`, na mesma rede `vivora-net`. `build:` aponta para o Dockerfile de cada projeto. **O default sobe tudo**; para subir **só a infraestrutura** (depuração da aplicação no host, suíte de integração), nomeia-se os serviços: `docker compose -f infra/docker-compose.yml --env-file .env up -d postgres mailpit`. Nenhum serviço novo cria rede ou volume próprio além do volume de dados do banco já existente.

3. **O `.env` da raiz é a fonte de configuração do ambiente**, lido pelo compose com `--env-file .env` (o compose não lê a raiz sozinho quando o arquivo de composição está em `infra/`). O comando é documentado a partir da raiz do repositório. **`infra/.env.example` → `.env.example` versionado** documenta cada chave com valor de exemplo; os valores reais ficam fora do versionamento (o `.gitignore` do projeto já exclui `.env` e `.env.local`).

4. **Parametrização com default de desenvolvimento**: os valores do compose aparecem como `${VAR:-default}`. Com `.env`, a fonte é única; sem `.env`, o compose sobe a infra com os defaults de dev de hoje — nenhuma máquina precisa do arquivo para ter banco e SMTP. A chave de assinatura do JWT **não tem default**: falta dela, o aplicativo falha na composição com mensagem explícita, sem revelar valor.

5. **Segredos por caminho, nenhum em arquivo versionado**:
   - **Container**: o serviço `api` recebe os segredos pelo `.env` não versionado (chave de assinatura, credenciais SMTP, semente do admin). Os valores de dev são descartáveis e nunca copiados para outro ambiente.
   - **Host**: o desenvolvimento local usa **user secrets do .NET** (`dotnet user-secrets init` + `set`), que vivem fora do repositório e fora das variáveis do shell — connection string, chave de assinatura e semente do admin.
   - `appsettings.json` mantém apenas os **nomes** das chaves de segredo, nunca valores (regra já vigente); **`appsettings.Development.json` deixa de conter a connection string**, que era credencial comitada.

6. **Rede interna do compose é a autoridade do container**: o serviço `api` sobrescreve, por variável de ambiente, `ConnectionStrings__Vivora` para o serviço `postgres` e `Email__Smtp__Host` para `mailpit`, construídos a partir das variáveis de infra (`POSTGRES_DB`/`POSTGRES_USER`/`POSTGRES_PASSWORD`/`POSTGRES_PORT`). No host, os mesmos valores apontam para `localhost` nas portas publicadas — a diferença é só o nome do host, nunca a porta.

7. **Schema continua exclusivamente por migration do aplicativo** (ADR-0012 item 2): o container roda com `ASPNETCORE_ENVIRONMENT=Development` nesta entrega, então as migrations e a semente do administrador são aplicadas pelo próprio app no start — idêntico ao host. Proibido script de inicialização SQL no compose; proibido caminho de schema paralelo dentro da imagem.

8. **As portas publicadas não mudam**: api `5000`, SPA `4200` (nginx interno em 80), Postgres `5432`, Mailpit `1025`/`8025`. Os três serviços que precisam de verificação têm `healthcheck`: banco e SMTP como hoje, e a api contra `GET /api/health` (sonda anônima que também confirma a conectividade com o banco). A SPA é verificada pela resposta do próprio nginx.

9. **CORS não se afrouxa**: com o proxy nginx, o navegador fala com a própria origem (`localhost:4200`) e `/api` é encaminhado internamente, então nenhuma origem nova aparece; `Cors:AllowedOrigins` continua uma lista explícita, nunca coringa — o caminho de host (`ng serve` + proxy do dev-server) usa a mesma lista. O cookie de *refresh* mantém `Path=/api/auth`, que o proxy preserva.

10. **Nenhum segredo no bundle do frontend**: a imagem do cliente contém só o build estático; ela não recebe chave, credencial ou connection string. Configuração do frontend vem do proxy, não de constante embutida.

11. **Produção continua em aberto**: este ADR fixa a **forma da imagem** e o **ambiente local**, não o deploy definitivo. Provedor, TLS, relay SMTP com SPF/DKIM/DMARC, *secret store* e orquestração ficam para ADR próprio quando houver ambiente de produção — e a condição herdada do ADR-0005 permanece: o provedor do banco precisa permitir `CREATE EXTENSION btree_gist` e restrição de exclusão por `gist`.

## Justificativa

O Docker já era pré-requisito do desenvolvimento (Testcontainers, ADR-0011), então conteinerizar a aplicação não adiciona ferramenta — adiciona paridade: o artefato que roda na máquina é o artefato que seria liberado. A imagem vive no projeto porque a imagem é o artefato do projeto, e o ambiente que os compõe vive em `infra/` porque é uma peça de operação — a mesma lógica que já separa código de infraestrutura. Manter o default "sobe tudo" e infra-only por nomeação preserva o fluxo existente: a suíte de integração e a depuração no host não precisam de nada além de banco e SMTP, e o aplicativo no host continua com hot-reload e *debug* nativos, que é onde o container só atrapalha. Os segredos ficam onde o framework já os guarda: user secrets fora do repositório no host, ambiente fora do versionamento no container. Usar nginx para servir o build — em vez de reproduzir o dev-server — é o que torna o proxy, o roteamento de SPA e os headers verificáveis localmente, sem tocar no contrato da API.

## Consequências

### Positivas

- **Paridade com o deploy**: api e SPA correm como imagens; falha de build, de variável de ambiente ou de proxy aparece localmente, não só em produção.
- **Um comando para o ambiente inteiro**; infra isolável por nomeação de serviços — a suíte de integração e o `dotnet run`/`ng serve` continuam com exatamente o que precisam.
- **Fonte única de configuração**: credenciais e portas da infra aparecem uma vez, no `.env`; o compose tem default de dev e funciona sem o arquivo.
- **Nenhuma credencial comitada**: a connection string sai do arquivo de desenvolvimento; os segredos vivem em user secrets (host) ou `.env` (container), e o exemplo versionado documenta as chaves sem valores.
- **Mesmas URLs** — `localhost:4200` e `localhost:5000` —, então contrato de CORS, cookie de *refresh* e links de e-mail não mudam.
- **Verificação da subida é objetiva**: healthchecks no banco, no SMTP e na api (que prova também a conexão com o banco).
- **A imagem do banco não muda**: a mesma `postgres:17-alpine` do ADR-0011, o que preserva a propriedade "o teste prova a máquina de quem desenvolve".

### Negativas

- **Primeira subida mais lenta**: construir as duas imagens (publicação .NET em `Release`, `npm ci` + build do Angular) custa minutos, e o rebuild é necessário quando o código muda. O caminho de host continua o mais rápido para o ciclo de desenvolvimento — daí a infra-only explícita.
- **Sem hot-reload dentro do container**: depurar a api em container não recarrega; o *debug* produtivo continua no host com user secrets.
- **Superfície de dependência nova**: três imagens base (`dotnet/sdk`, `dotnet/aspnet`, `node`, `nginx`) com ciclo de atualização e CVEs próprios, que o portão de dependências precisa acompanhar.
- **Duas fontes de configuração de dev** (user secrets no host, `.env` no container): a mesma chave precisa ser gerada uma vez e usada nos dois, ou os tokens de um caminho não valem no outro — documentação explícita é o que evita a confusão.
- **Portas publicadas podem colidir**: `ng serve` no host e o container da SPA não podem ocupar 4200 ao mesmo tempo; a troca é por override local, não por edição do arquivo compartilhado (mesma regra do ADR-0012).
- **`docker compose down -v` destrói o dado de dev** (volume do banco) — a disciplina de reaplicar migrations de volume limpo continua a mesma.
- **Segredo dev no `.env`** é descartável, mas é um arquivo em disco: exige a mesma disciplina de nunca copiá-lo para outro ambiente e de nunca levá-lo para o commit (o `.gitignore` já cobre; a revisão confere).
- **`ASPNETCORE_ENVIRONMENT=Development` em container** mantém o comportamento de dev (migrations no start, Scalar exposto); um ambiente que queira produção precisa decidir isso por ADR, não por esta entrega.

## Impactos nas Histórias de Usuário

| HU | Impacto da conteinerização |
|---|---|
| HU-001 a HU-015 | Nenhum impacto de contrato: as telas passam a ser servidas pelo nginx com o mesmo caminho `/api`, sem mudança de rota, resposta ou transporte de tokens |
| HU-002 / HU-003 | Links de recuperação continuam apontando para `Email:ClientBaseUrl` (`localhost:4200`) e são vistos na UI do Mailpit em `localhost:8025` |
| HU-005 | A semente do primeiro administrador vem do `.env` (container) ou dos user secrets (host); sem os valores `Admin:*` nenhum admin nasce — regra inalterada |
| HU-011 | O SMTP do worker passa a ser o serviço `mailpit` na rede interna quando a api roda em container; entrega continua melhor esforço, sem provedor real |
| HU-007 / HU-008 | O horizonte de agenda e os parâmetros de limitação são variáveis de ambiente agora — exercitados localmente pelo `.env` |

## Referências

- `infra/docker-compose.yml` — o ambiente que esta decisão amplia (infra + aplicação)
- `VIVORA_SERVICE/docker/Dockerfile` e `VIVORA_CLIENT/docker/Dockerfile` — as imagens por projeto
- `.env.example` — as chaves documentadas; `.env` (não versionado) — os valores do ambiente local
- `docs/adr/0012-ambiente-local-docker-compose.md` — itens 2 a 8 continuam vigentes; o item 1 é substituído por esta decisão
- `docs/engenharia/constitution.md` — Premissas VI (segredo e dado sensível), VII (estrutura por projeto), IX (portão)
- ADR-0002/0003 (aplicação no host continua o caminho de desenvolvimento), ADR-0011 (Testcontainers), ADR-0007 (CORS e cookie), ADR-0004/0005 (schema por migration e a condição de produção)

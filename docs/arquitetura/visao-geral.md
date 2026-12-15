# Visão geral da arquitetura — VIVORA

**Atualizado:** 2026-12-14 · **Território:** `ape-docs` · **Fonte da verdade:** [`docs/adr/`](adr/) — este documento consolida e não decide nada novo

> Blueprint aprovado em 2026-12-08 (painéis D1–D11, memória `.ape/memory.md`). Este é o ponto de entrada técnico do projeto: o que o sistema é, como está organizado, por quê, e **onde a arquitetura evolui** quando o produto amadurecer.

---

## 1. O que é o sistema

O VIVORA é uma plataforma web de agendamento de consultas médicas: o paciente encontra um profissional por especialidade e cidade/região, fecha um horário no momento da escolha e acompanha o cuidado; o profissional controla agenda e registro clínico; o administrador valida cadastros de profissionais antes da publicação. Atores e objetivos estão em [`docs/negocio/visao.md`](../negocio/visao.md).

Tecnicamente, duas peças e um banco:

```text
SPA Angular (VIVORA_CLIENT/)  ──JSON/HTTPS──▶  API .NET monólito modular (VIVORA_SERVICE/)  ──EF Core──▶  PostgreSQL 17
```

- **Não é microsserviço, não é full-stack server-side.** É **monolito modular** (um deployável, fronteiras de módulo reais) + **SPA** (consumidor HTTP de primeira classe, sem HTML renderizado no servidor). Justificativa e opções descartadas: [ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md).
- A fronteira que importa **não é pasta, é contrato**: o grafo de dependências entre módulos é fixado e **verificado por teste de arquitetura** no pipeline. Uma dependência indevida quebra o build, não passa despercebida.
- A experiência visual é requisito de produto, não acabamento: o sistema de design e a paleta têm documento próprio — [`identidade-visual.md`](identidade-visual.md).

## 2. Stack (o quê, não o como)

| Camada | Escolha | ADR |
|---|---|---|
| Backend | .NET 10 LTS, ASP.NET Core **Minimal APIs**, EF Core + Npgsql, FluentValidation, Scalar/OpenAPI, xUnit + NSubstitute + WebApplicationFactory/`Testcontainers` + FluentAssertions + **NetArchTest**, Serilog, `MailKit` | [ADR-0002](adr/0002-stack-backend-dotnet10.md) |
| Frontend | Angular 22 + **Signals**, SCSS, **Optimus UI** (`@openng/optimus-ui`, fork MIT do PrimeNG v21), Vitest + Testing Library | [ADR-0003](adr/0003-stack-frontend-angular22.md) |
| Banco | **PostgreSQL 17** com constraints como garantia de regra; `btree_gist` habilitado desde a primeira migration | [ADR-0004](adr/0004-banco-postgresql.md) |
| Ambiente local | Docker via `infra/docker-compose.yml`: **Postgres 17 + Mailpit** (SMTP de desenvolvimento) **+ api e SPA em container** (imagem por projeto, portas 5000 e 4200 publicadas) | [ADR-0012](adr/0012-ambiente-local-docker-compose.md), [ADR-0016](adr/0016-containerizacao-da-aplicacao.md) |
| Branches | **GitHub Flow** + **conventional commits**, um PR por fatia vertical, `main` sempre verde, versionamento semântico | [ADR-0013](adr/0013-fluxo-git-github-flow.md) |

## 3. Os 7 módulos de negócio e as HU que cada um entrega

O monolito tem 7 módulos. Cada módulo é dono do seu modelo de persistência; a `Api` toca apenas a `Application` dos módulos. A tabela é a mesma do ADR-0001.

| Módulo | Responsabilidade | HU que entrega |
|---|---|---|
| **Catalog** | catálogo fixo de especialidades, consulta somente leitura | HU-003, HU-004, HU-006 |
| **Identity** | contas de paciente / profissional / admin, credenciais, papéis, tokens, recuperação de acesso | HU-002, HU-003, HU-005 |
| **Profiles** | perfil do profissional (credenciamento, publicação) e a busca pública | HU-003, HU-004, HU-005, HU-006 |
| **Availability** | grade semanal recorrente, duração do atendimento, exceções (folga, feriado, bloqueio), cálculo de horários livres | HU-007, HU-008 |
| **Scheduling** | agregados **Consulta** e **Vínculo de atendimento**: agendar, cancelar, remarcar | HU-008, HU-009, HU-010 |
| **Notifications** | central de notificações persistida + e-mail SMTP | HU-011 (eHU-002, eHU-003, eHU-005 para recuperação de acesso) |
| **Clinical** | registro de atendimento, pedido de exames, leitura do prontuário | HU-012, HU-013, HU-014, HU-015 |

**HU-001** (landing, catálogo de especialidades e busca de profissional) é **apenas frontend**: uma página pública que consome o catálogo e a busca — ela não cria módulo novo.

> Um módulo novo no futuro exige decisão nova: [ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md) diz que módulo novo é decisão da `ape-blueprint`, com ADR próprio. A regra é a mesma para qualquer integração externa nova.

## 4. O grafo de dependências entre módulos

Seta = "consome o contrato público de". Este grafo **é** o teste de arquitetura ([`ArchitectureTests/ModuleGraphTests.cs`](adr/0001-estilo-arquitetural-monolito-modular.md)).

```mermaid
flowchart TD
    API["Api — endpoints por módulo"]
    API --> CAT["Catalog"]
    API --> ID["Identity"]
    API --> PRO["Profiles"]
    API --> AVL["Availability"]
    API --> SCH["Scheduling"]
    API --> NOT["Notifications"]
    API --> CLI["Clinical"]

    PRO --> ID
    PRO --> CAT
    AVL <--> SCH
    SCH --> NOT
    NOT --> ID
    CLI --> SCH

    classDef core fill:#0F766E,color:#FFFFFF,stroke:#0F172A
    classDef support fill:#CCFBF1,color:#0F172A,stroke:#0F766E
    class SCH,AVL,CLI core
    class CAT,ID,PRO,NOT support
```

Regras explícitas do ADR-0001, todas testáveis:

| # | Regra |
|---|---|
| R1 | Módulo A só depende de B pelo **contrato público da `Application` de B** (interfaces + DTOs). Nada de tipos internos, repositórios ou entidades de B. |
| R2 | Proibido um módulo referenciar a **`Infrastructure`** ou a **`Api`** de outro. |
| R3 | Proibido EF Core fora de `Infrastructure` e proibido tipo de EF (`DbContext`, `DbSet`, entidade de mapping) aparecer em `Domain` ou `Application`. |
| R4 | Proibido um módulo **escrever** dados de outro. `Clinical` lê vínculo de atendimento pelo contrato público de `Scheduling`; nunca acessa a tabela `care_links`. |
| R5 | `Api` conhece apenas a `Application` dos módulos — endpoint fino: papel, validação de entrada, um caso de uso, resposta. |
| R6 | O único ciclo permitido é **`Availability ↔ Scheduling`**, declarado: `Availability` consulta "há consultas neste período?" e `Scheduling` consulta "este período é atendível?". São dois contratos de consumidor, cada um do lado que precisa — não há ciclo de compilação. |
| R7 | A junção de leitura entre módulos (busca de profissionais, prontuário) é feita por **consulta parametrizada na `Infrastructure`** sobre a view do banco (`v_published_professional_search`, `v_medical_record` — ver [`docs/banco/der.md`](../banco/der.md)), não por dependência entre agregados. |
| R8 | Teste de arquitetura no pipeline `test` falha se uma dependência fora desse grafo aparecer. |

## 5. Estrutura de código

A estrutura é **premissa da constituição**, não escolha de stack — o [ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md) só a materializa.

### Backend — `VIVORA_SERVICE/` (Premissa VII)

```text
VIVORA_SERVICE/
  src/Domain/            # entidades ricas, invariantes, services de domínio. Sem dependência de framework ou EF.
  src/Application/       # casos de uso, contratos de repositório, DTOs, Result. Sem EF, sem HTTP.
  src/Infrastructure/    # EF Core, Npgsql, MailKit, implementações dos contratos. Não referencia Api.
  src/Api/               # Minimal APIs, middleware, DI, Scalar/OpenAPI, contratos HTTP.
  tests/UnitTests/
  tests/IntegrationTests/
  tests/ArchitectureTests/
```

Maturidade incremental, com o limite arquitetural desde o início:

- **Scaffold (fatia 0):** as **4 camadas** já existem como projetos, **uma pasta por módulo** dentro de cada camada e a **lista de dependências proibidas** codificada no teste de arquitetura. Não se cria pasta de módulo vazio por antecipação.
- **Dentro da pasta do módulo**, os tipos se organizam por núcleo semântico em subpastas — `Requests`, `Responses`, `Validators`, `Endpoints` na Api; `Commands`, `UseCases`, `Services`, `Repositories`, `Security`, `Policies`, `Errors` na Application; `Repositories`, `Security`/`Email`/`Workers`, `DependencyInjection` na Infrastructure — e o namespace espelha a pasta. Convenção sobre o desenho do ADR-0001 (fronteiras inalteradas), registrada no refactor de 2026-12-10; pastas transversais (`Kernel`, `Errors`/`Observability`/`Security` da Api) não se subdividem.
- **Cada HU:** atravessa **todas as camadas** (fatia vertical) — domain → application → infrastructure → api → testes → frontend.

### Frontend — `VIVORA_CLIENT/` (ADR-0003)

```text
VIVORA_CLIENT/
  src/app/
    core/        # singleton: interceptors (correlação + refresh + anti-CSRF), guards de papel, http de erro, layout raiz
    shared/      # componentes e pipes reutilizáveis, sem estado de negócio
    styles/      # tokens e tema da identidade visual (ver identidade-visual.md)
    features/<area>/{routes.ts, <feature>.component.ts|.html|.scss, <feature>.store.ts, <feature>.spec.ts}
    ...          # uma pasta de feature por área de HU: catalog, auth, professional, availability, scheduling, notifications, clinical
```

Regras: componentes **standalone**, **Signals** para estado local e derivado, `input()`/`output()`, roteamento por feature com `loadComponent` e **guards de papel no frontend apenas como UX** — a autorização real é a do backend ([`estrategia-de-seguranca.md`](estrategia-de-seguranca.md), SEG-Z07). Cada tela nova nasce ao lado do teste que a cobre, com **msw** para o contrato HTTP.

**Ambientes de navegação (Premissa XI).** Visitante, paciente, profissional e administrador têm cascas próprias, decididas por **rotas-pai** (não por ocultação visual): a landing e a vitrine pública (busca e perfil) usam a navegação institucional; as áreas autenticadas (`/minha-conta/*` e `/administracao/*`) usam a casca do papel — paciente: início, busca, consultas, cadastro e notificações; profissional: início, agenda, disponibilidade, perfil e notificações; administrador: início e validação de cadastros. Na vitrine, quem já entrou vê a casca do próprio papel. Nenhum item de menu aponta para destino sem contrato implementado (o prontuário do paciente, os pedidos de exames e a lista de pacientes aguardam as HU-015, HU-014 e HU-013). O mapa do perfil público (Leaflet + OpenStreetMap) geocodifica em tempo de execução o endereço público já exibido no perfil, porque o contrato não carrega coordenadas; sem rede ou sem resultado, o endereço permanece legível em texto. Os formulários redesenhados usam prioritariamente os componentes do Optimus UI (tokens remapeados em `styles/theme/_optimus.scss`); landing e telas de autenticação preservam a identidade aprovada.

## 6. Os seis mecanismos transversais

São o esqueleto comum do produto — valem para **todas** as HU e evitam que cada história resolva o mesmo problema de um jeito diferente. Cada um tem ADR próprio.

| Mecanismo | O que vale em todo o sistema | ADR | Requisito de segurança |
|---|---|---|---|
| **Erro previsível é `Result`, não exceção** | Um único tipo canônico `Result<T>`/`IResult<T>` com falha tipada e estável (`code`, `message`, `errors`, `details`); regra não atendida, entrada inválida, estado inválido e conflito de negócio retornam `Result`, nunca `throw`; exceção é para falha técnica e violação de invariante; violação de constraint do banco é convertida **na `Infrastructure`** em `Result` de negócio; o `code` vira contrato de produto que o frontend consome. No frontend: regra equivalente, proibido controlar fluxo capturando exceção da requisição, e uma camada única de tratamento de erro HTTP com modelo de apresentação **estável e versionado** (nunca um `ProblemDetails` cru repassado). | [ADR-0008](adr/0008-result-canonico-e-politica-de-excecoes.md) | — (regulamenta a Premissa X) |
| **Não-conflito de horário no banco** | Duas constraints `EXCLUDE USING gist` com `btree_gist` na tabela de consultas — uma por profissional, uma por paciente — em `[timestamptz, timestamptz)` em **UTC**: duas transações concorrentes disputando o mesmo slot não produzem duas consultas. Remarcação em um fluxo = **mesmo comando transacional, ordem fixa** (cancela a antiga → cria a nova → falhou, rollback, antiga continua ativa), sem `Slot` materializado. | [ADR-0005](adr/0005-concorrencia-agendamento-via-constraints-postgres.md) | — |
| **Disponibilidade calculada, nunca estocada** | Grade semanal recorrente + exceções pontuais; os horários livres são **derivados na leitura**, sobre um horizonte limitado. Consequência: bloquear um dia **não cancela** consulta marcada, editar a grade **não reescreve** consultas antigas, e bloqueio que colide com consulta marcada é **aviso + decisão humana** (o sistema não cancela consulta sozinho). | [ADR-0006](adr/0006-disponibilidade-template-semanal.md) | — |
| **Autenticação própria e o transporte dos tokens** | Identity **próprio**, sem ASP.NET Identity; senha **BCrypt** custo ≥ 11 com upgrade de hash; **access JWT ~15 min só em memória do SPA** (proibido `localStorage`); **refresh opaco rotativo** em cookie `HttpOnly` + `SameSite=Strict` + `Path=/api/auth`, com família e revogação por reuso; **anti-CSRF por header obrigatório** em toda mutação; sessão do lado do servidor e token de recuperação **mono-uso**, nunca o access JWT. | [ADR-0007](adr/0007-autenticacao-e-identidade.md) | SEG-A01…A20 |
| **Notificações no banco + e-mail ao lado** | A **central de notificações é a fonte de verdade** (persistida no Postgres, escrita dentro da mesma transação do comando que a gerou); o e-mail é **entrega, não registro** — worker in-process (`BackgroundService`) com política declarada de retentativa e backoff; **sem fila externa na primeira entrega**, e a fila entra por ADR quando os gatilhos do §8 aparecerem. | [ADR-0009](adr/0009-comunicacoes-notificacoes-e-email.md) | SEG-D01, SEG-D11 (e-mail de recuperação não revela existência de conta) |
| **Correlação W3C do clique à persistência** | Todo request carrega `traceparent`; o SPA propaga (inclusive no reloginho transparente), o backend registra correlação + rota + resultado e o EF registra a consulta que falhou com correlação + tabela; credencial, dado pessoal e conteúdo clínico **nunca** vão para log, trace ou métrica — verificação por revisão e varredura. | [ADR-0010](adr/0010-observabilidade-e-correlacao.md) | SEG-L01…L05 |

## 7. Decisões de domínio já fixadas (efeito arquitetural)

- **Tempo:** datas em **UTC** no banco; cada profissional tem **fuso IANA** (padrão `America/Sao_Paulo`); cálculo de horário livre usa `at_time_zone` no banco e **DTL** no domínio (regra DST); o frontend formata no fuso do usuário; horizonte de agenda (sugestão: 60 dias) é **parâmetro**, não regra. ([ADR-0006](adr/0006-disponibilidade-template-semanal.md), [`der.md`](../banco/der.md) §5)
- **Catálogo fixo:** especialidades vêm do catálogo do produto, validadas por FK; a fixação semestral é a **pendência P4** (decisão de produto, não arquitetural).
- **Publicação:** um perfil só aparece na busca quando está **aprovado + completo** — o predicado mora numa **view** e é a **única** fonte da rota pública (`v_published_professional_search`). ([`mer.md`](../banco/mer.md), [`der.md`](../banco/der.md))
- **Idioma:** código, nomes técnicos e identificadores em **inglês**; termos de negócio em **português** com o par explícito no [`glossário`](../negocio/glossario.md), que é o mapa oficial de termos — é ele que resolve o "conflito entre o idioma do código e o português do domínio" previsto pela constituição (Premissa VII).
- **LGPD:** o modelo de acesso clínico é **relação assistencial vigente** entre `patients` e `professionals`, com permissão calculada **na origem**, `v_medical_record` restrita a profissional com vínculo e **log de auditoria de leitura** de prontuário. Os pontos que dependem de decisão jurídica/produto (P1 cidade, P6 portabilidade, P7 retenção) estão **abertos como pendências**, não resolvidos por invenção. ([`estrategia-de-seguranca.md`](estrategia-de-seguranca.md) §5, [`der.md`](../banco/der.md) §7–§10)

## 8. Arquitetura evolutiva — onde a arquitetura cresce com o produto

O desenho de hoje é **deliberadamente o mínimo que sustenta as regras do produto**, não um esqueleto de sistema grande. A estrutura que existe no scaffold é o **alicerce**; o que sustenta o produto são as **fatias verticais** de HU (uma entrega por fatia, ADR-0013). As lacunas abaixo são **deliberadas** — cada uma tem um gatilho de revisão que faz a arquitetura evoluir, em vez de uma peça plantada antes da hora.

| Camada do desenho | O que é | Quando muda |
|---|---|---|
| **Alicerce** (scaffold, fatia 0) | 4 camadas, pastas por módulo, teste de grafo, `Result` canônico, transporte de tokens, correlação, tema de identidade, `docker-compose` com Postgres + Mailpit | Não cresce por HU — muda só por ADR novo (o ambiente mudou por [ADR-0016](adr/0016-containerizacao-da-aplicacao.md), que trouxe as imagens da aplicação para o mesmo arquivo) |
| **Produto** (cada HU) | uma fatia vertical que atravessa domain → application → infrastructure → api → testes → frontend, do banco ao contrato à tela ao teste | Toda HU é uma entrega vertical; uma HU pequena pode não tocar todas as camadas, uma HU estrutural sempre toca |
| **Evolução** (deliberadamente ausente) | as peças abaixo | Cada uma entra quando o gatilho disparar |

### O que está explicitamente fora e por quê

| Item ausente | Por que não está agora | Gatilho para revisar | Como evolui |
|---|---|---|---|
| **Fila / broker de mensagens** | Volume de primeiro produto é baixo e síncrono; a **central persistida no banco já é a garantia de registro** e o e-mail é entrega. Um broker adiciona uma peça para operar e testar sem demanda | Atraso perceptível de e-mail, lembrete não disparado em janela, picos de envio acima da capacidade do worker, multiplicidade de instâncias da API | Um ADR novo troca o worker por consumidor de fila (RabbitMQ/Redis Streams) usando **a mesma tabela `notifications`** — o contrato do produto não muda ([ADR-0009](adr/0009-comunicacoes-notificacoes-e-email.md) §4/§8) |
| **Camada de cache** | O gargalo previsível (busca + agenda) é atendido por **índices e views materializadas de leitura** no Postgres (ADR-0004); cache prematuro cria invalidação e latência inconsistente | Latência de leitura acima da metas da Premissa VI em operação real; N+1 comprovado por log de consulta lenta | Cache por chave nas rotas de leitura, com invalidação por evento de domínio; a origem continua o banco |
| **CQRS / separação leitura-escrita** | Leituras complexas (busca, prontuário, agenda) já têm **consultas parametrizadas dedicadas na `Infrastructure`** sobre views — que é o benefício do CQRS, sem a complexidade | Modelos de leitura que exigem projeções que o Postgres não resolve bem, ou leitura que compete com escrita | Projeções alimentadas por eventos de domínio, mantidos pelo mesmo worker que hoje envia e-mails |
| **Microsserviços** | Um único deployável com fronteiras testadas entrega hoje o benefício de isolamento de código sem custo de rede, versionamento e operação; o ADR-0001 rejeita explicitamente a alternativa | Um módulo com perfil de escala, time ou liberação radicalmente diferente, comprovado por operação | O módulo vira serviço consumindo os mesmos contratos públicos da `Application` — o grafo já é o mapa da costura ([ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md) §Alternativas) |
| **Pagamento** | **Fora do escopo inicial do produto** (AGENTS.md, backlog) — "tratado apenas como evolução futura" | Produto decidir monetizar agendamento | Módulo novo + ADR novo + ADR de integração externa; o design atual não tem nada de pagamento e não precisa mudar ([backlog](../produto/backlog.md)) |
| **`docs/fluxos/`** | Fluxos detalhados (sequência por caso de uso) nascem com a implementação | Cada HU implementada pela `ape-pair` traz o fluxo do seu caminho crítico | Um arquivo por fluxo em `docs/fluxos/`, verificado pelo mesmo portão de Mermaid (ver [`README`](../README.md)) |
| **Testes e2e (Playwright)** | Coberta pela regra de "caminho crítico coberto" da constituição; não é bloqueante na fatia 0 | Fluxo crítico multi-tela consolidado (HU-008 e HU-010) | Suíte e2e sobre o `docker-compose` de dev ([ADR-0011](adr/0011-estrategia-de-testes-e-portao-de-qualidade.md) §Consequências) |
| **Deploy de produção** (provedor, TLS, relay SMTP autenticado, *secret store*, orquestração) | A forma da **imagem** já está decidida e o ambiente local roda as imagens ([ADR-0016](adr/0016-containerizacao-da-aplicacao.md)); o destino onde elas correm ainda não tem requisito nem provedor escolhido | Existência de um ambiente de produção (liberação para usuários reais) | ADR novo de deploy: provedor, TLS terminada fora do app, relay SMTP com SPF/DKIM/DMARC, segredos por *secret store* e a condição herdada de [ADR-0005](adr/0005-concorrencia-agendamento-via-constraints-postgres.md) — o banco precisa permitir `CREATE EXTENSION btree_gist` e restrição de exclusão por `gist` |

## 9. Onde está cada detalhe

| Pergunta | Documento |
|---|---|
| Diagramas do sistema (contexto, contêineres, componentes) | [`c4.md`](c4.md) |
| Estilo arquitetural, módulos, regras R1–R8 | [ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md) |
| Stack backend / frontend / banco | [ADR-0002](adr/0002-stack-backend-dotnet10.md) · [ADR-0003](adr/0003-stack-frontend-angular22.md) · [ADR-0004](adr/0004-banco-postgresql.md) |
| Regras de agenda (não-conflito, disponibilidade, tempo) | [ADR-0005](adr/0005-concorrencia-agendamento-via-constraints-postgres.md) · [ADR-0006](adr/0006-disponibilidade-template-semanal.md) |
| Autenticação e transporte de tokens | [ADR-0007](adr/0007-autenticacao-e-identidade.md) |
| Erro previsível (`Result`) e modelo de apresentação no cliente | [ADR-0008](adr/0008-result-canonico-e-politica-de-excecoes.md) |
| Comunicações e fila futura | [ADR-0009](adr/0009-comunicacoes-notificacoes-e-email.md) |
| Logs e correlação | [ADR-0010](adr/0010-observabilidade-e-correlacao.md) |
| Estratégia de testes | [ADR-0011](adr/0011-estrategia-de-testes-e-portao-de-qualidade.md) |
| Ambiente local (Docker, Postgres, Mailpit, aplicação em container) | [ADR-0012](adr/0012-ambiente-local-docker-compose.md) · [ADR-0016](adr/0016-containerizacao-da-aplicacao.md) |
| Branches e commits | [ADR-0013](adr/0013-fluxo-git-github-flow.md) |
| Segurança (requisitos SEG-*, vinculantes) | [`estrategia-de-seguranca.md`](estrategia-de-seguranca.md) |
| Modelo de dados, nomes das entidades e dicionário | [`docs/banco/mer.md`](../banco/mer.md) · [`docs/banco/der.md`](../banco/der.md) |
| Termos do domínio (pt-BR ↔ código em inglês) | [`docs/negocio/glossario.md`](../negocio/glossario.md) |
| Regras de negócio e jornadas | [`docs/negocio/regras.md`](../negocio/regras.md) · [`docs/negocio/jornadas.md`](../negocio/jornadas.md) |
| Identidade visual, paleta e tokens | [`identidade-visual.md`](identidade-visual.md) |
| Regras inegociáveis do projeto | [`docs/engenharia/constitution.md`](../engenharia/constitution.md) |

# VIVORA

Plataforma web de agendamento de consultas médicas que conecta pacientes e profissionais de saúde: encontrar o profissional por especialidade e localidade, confirmar um horário no momento da escolha e acompanhar o cuidado.

> Concebido e desenvolvido com a metodologia **[Agentic Pair Engineering (APE)](https://github.com/tmoreirafreitas/ape)** — colaboração entre pessoas e agentes de IA, com decisões sempre humanas. Veja [Metodologia de desenvolvimento](#metodologia-de-desenvolvimento--ape).

## Sobre o projeto

**O problema.** Para o paciente, achar o profissional certo e fechar um horário costuma exigir telefonemas, espera e sorte. Para o profissional, manter agenda e registro clínico muitas vezes depende de planilhas e ferramentas soltas, sem garantia de que dois pacientes não serão marcados no mesmo horário.

**A proposta.**

- **Pacientes:** busca por especialidade e cidade/região, agendamento confirmado na hora, cancelamento e remarcação em um único fluxo, histórico de consultas e acesso ao próprio prontuário.
- **Profissionais:** perfil público, grade semanal de atendimento com bloqueios pontuais, agenda, registro do atendimento, histórico clínico dos pacientes atendidos e pedidos de exames.
- **Plataforma:** só aparecem na busca profissionais com cadastro validado por um administrador. A experiência visual (moderna, minimalista, responsiva) é tratada como característica central do produto.

Escopo inicial: atendimento presencial, um local de atendimento por profissional. Pagamento de consultas está fora do escopo inicial. Detalhes em [`docs/negocio/visao.md`](docs/negocio/visao.md).

## Funcionalidades

Status conforme o [backlog](docs/produto/backlog.md) e confirmado no código (endpoints, migrations e rotas do frontend).

### Implementadas (HU-001 a HU-015)

| HU | Funcionalidade |
|---|---|
| [HU-001](docs/produto/historias/HU-001-landing-page-institucional.md) | Landing page institucional |
| [HU-002](docs/produto/historias/HU-002-cadastro-e-acesso-do-paciente.md) | Cadastro, acesso e recuperação de acesso do paciente |
| [HU-003](docs/produto/historias/HU-003-cadastro-e-acesso-do-profissional.md) | Cadastro e acesso do profissional |
| [HU-004](docs/produto/historias/HU-004-perfil-profissional-publico.md) | Perfil público do profissional |
| [HU-005](docs/produto/historias/HU-005-validacao-de-cadastro-de-profissionais.md) | Validação de cadastros de profissionais (administrador) |
| [HU-006](docs/produto/historias/HU-006-busca-de-profissionais-por-especialidade.md) | Busca de profissionais por especialidade e localidade |
| [HU-007](docs/produto/historias/HU-007-disponibilidade-de-atendimento.md) | Disponibilidade de atendimento (grade semanal e exceções) |
| [HU-008](docs/produto/historias/HU-008-agendar-consulta.md) | Agendar consulta |
| [HU-009](docs/produto/historias/HU-009-agenda-do-profissional.md) | Agenda do profissional |
| [HU-010](docs/produto/historias/HU-010-cancelar-ou-remarcar-consulta.md) | Cancelar ou remarcar consulta |
| [HU-011](docs/produto/historias/HU-011-comunicacoes-de-agendamento.md) | Comunicações de agendamento (e-mail e central de notificações) |
| [HU-012](docs/produto/historias/HU-012-registro-de-atendimento.md) | Registro de atendimento |
| [HU-013](docs/produto/historias/HU-013-historico-clinico-do-paciente.md) | Histórico clínico do paciente (visão do profissional) |
| [HU-014](docs/produto/historias/HU-014-pedido-de-exames.md) | Pedido de exames |
| [HU-015](docs/produto/historias/HU-015-historico-de-consultas-e-prontuario-do-paciente.md) | Histórico de consultas e prontuário (visão do paciente) |

### Em desenvolvimento

Nenhuma história marcada como em andamento no backlog.

### Planejadas (HU-016 a HU-058)

Todas as histórias restantes estão com status "não concluída" no backlog. Principais temas:

- **Agenda e desfecho:** desfecho de consultas passadas, pendências, agenda do dia, escolha de data e horário, janela de agendamento, cancelamento com sugestão de horários, confirmação de presença, lista de espera.
- **Conta e dados:** dados complementares do paciente, edição de dados do profissional, aviso de expiração de sessão, dispositivos conectados, troca de e-mail, encerramento de conta.
- **Clínico:** registro de atendimento estruturado, catálogo e solicitação estruturada de exames, documento da solicitação, declaração de comparecimento, atestado, receituário, assinatura digital, atendimento pelo celular.
- **Dependentes e responsáveis:** dependentes, emancipação, dependente adulto sob cuidado, corresponsável.
- **Governança e suporte:** transparência de acesso ao prontuário, exportação do prontuário, suporte e correções administrativas, chamados de suporte, avaliação do profissional, restrição por faltas reincidentes.

A lista completa e as dependências estão no [backlog](docs/produto/backlog.md).

## Tecnologias

| Área | Tecnologias |
|---|---|
| **Frontend** (`VIVORA_CLIENT`) | Angular 22 (Signals), TypeScript, SCSS com tokens de design, Optimus UI (`@openng/optimus-ui`), Angular CDK, Leaflet (mapa), RxJS, fontes Bricolage Grotesque e Instrument Sans |
| **Backend** (`VIVORA_SERVICE`) | .NET 10, ASP.NET Core Minimal APIs, FluentValidation, Scalar/OpenAPI, autenticação JWT (JwtBearer) com BCrypt, MailKit (SMTP) |
| **Persistência** | PostgreSQL 17, EF Core 10 + Npgsql, migrations versionadas |
| **Infraestrutura** | Docker e Docker Compose (`infra/docker-compose.yml`): PostgreSQL, Mailpit (captura de e-mail em dev), API e SPA (nginx) em container |
| **Testes** | Backend: xUnit, `WebApplicationFactory`, Testcontainers (PostgreSQL), ArchUnitNET (testes de arquitetura), coverlet. Frontend: Vitest, Testing Library, jsdom |
| **Qualidade** | ESLint e Prettier (frontend); analisadores .NET com avisos tratados como erro (backend); cobertura mínima de 85% |

As decisões estão registradas em [`docs/adr/`](docs/adr/).

## Arquitetura e organização

Monolito modular (um único backend implantável) com uma SPA Angular consumindo a API por HTTP/JSON ([ADR-0001](docs/adr/0001-estilo-arquitetural-monolito-modular.md)). O backend tem sete módulos de negócio — Catalog, Identity, Profiles, Availability, Scheduling, Notifications e Clinical — e o grafo de dependências entre eles é verificado por teste de arquitetura. Conflitos de agendamento são impedidos por constraints do PostgreSQL ([ADR-0005](docs/adr/0005-concorrencia-agendamento-via-constraints-postgres.md)).

```text
vivora-platform/
├── VIVORA_SERVICE/            # Backend .NET 10
│   ├── src/
│   │   ├── Api/               # Endpoints, requests/responses, validadores
│   │   ├── Application/       # Casos de uso por módulo
│   │   ├── Domain/            # Modelo de domínio e kernel (Result)
│   │   └── Infrastructure/    # EF Core, migrations, e-mail, segurança
│   ├── tests/                 # UnitTests, IntegrationTests, ArchitectureTests
│   └── docker/                # Dockerfile da API
├── VIVORA_CLIENT/             # SPA Angular 22
│   ├── src/app/               # core, features, layout, shared
│   └── docker/                # Dockerfile e nginx.conf da SPA
├── infra/                     # docker-compose.yml (ambiente local)
├── docs/                      # Documentação: negócio, produto, arquitetura, ADRs, banco, fluxos
├── ape.yaml                   # Metodologia adotada (APE)
└── .env.example               # Modelo de configuração do ambiente local
```

## Metodologia de desenvolvimento — APE

O VIVORA foi concebido e desenvolvido seguindo o **[Agentic Pair Engineering (APE)](https://github.com/tmoreirafreitas/ape)**, metodologia de engenharia de software colaborativa entre humanos e agentes de IA especializados. O APE é inspirado em Extreme Programming (XP), orientado a histórias de usuário como **fatias verticais de valor**, com desenvolvimento incremental e governança explícita. Ele é disponibilizado como metodologia e conjunto de competências (skills) para agentes — não é um framework executável, CLI ou ferramenta de build.

**Princípio central:** a IA recomenda e executa como colaboradora especializada; **o humano decide**. Negócio, arquitetura e tecnologia permanecem sob responsabilidade humana.

Como isso aparece neste repositório:

| Aspecto | Evidência no projeto |
|---|---|
| Descoberta e organização do produto | [Backlog](docs/produto/backlog.md) com 58 histórias e dependências entre elas |
| Especificação | Uma história por arquivo em [`docs/produto/historias/`](docs/produto/historias/) |
| Arquitetura | [ADRs](docs/adr/) (16 decisões), [visão geral](docs/arquitetura/visao-geral.md), diagramas [C4](docs/arquitetura/c4.md), modelos [MER](docs/banco/mer.md)/[DER](docs/banco/der.md), [fluxos](docs/fluxos/) |
| Desenvolvimento incremental | Entrega história a história; cada HU atravessa banco, backend e frontend (uma migration por fatia em `VIVORA_SERVICE/src/Infrastructure/Migrations`) |
| Qualidade desde a construção | [Constituição](docs/engenharia/constitution.md) com premissas verificáveis (testes, cobertura ≥ 85%, complexidade, arquitetura) e [ADR-0011](docs/adr/0011-estrategia-de-testes-e-portao-de-qualidade.md) |
| Governança | Decisões registradas em ADRs; documentos declaram o território responsável; [`ape.yaml`](ape.yaml) registra a metodologia |

Os documentos citam skills do APE (por exemplo `ape-docs`, `ape-database`, `ape-seguranca`, `ape-git`, `ape-pair`) como responsáveis por partes do trabalho. Isso reflete os artefatos disponíveis; não significa que todas as skills ou práticas tenham sido aplicadas a todas as funcionalidades.

## Documentação

Índice completo: [`docs/README.md`](docs/README.md).

- Negócio: [visão](docs/negocio/visao.md) · [jornadas](docs/negocio/jornadas.md) · [regras](docs/negocio/regras.md) · [glossário](docs/negocio/glossario.md)
- Produto: [backlog](docs/produto/backlog.md) · [histórias de usuário](docs/produto/historias/)
- Arquitetura: [visão geral](docs/arquitetura/visao-geral.md) · [C4](docs/arquitetura/c4.md) · [segurança](docs/arquitetura/estrategia-de-seguranca.md) · [identidade visual](docs/arquitetura/identidade-visual.md) · [ADRs](docs/adr/)
- Banco de dados: [MER](docs/banco/mer.md) · [DER](docs/banco/der.md)
- Fluxos: [`docs/fluxos/`](docs/fluxos/)
- Engenharia: [constituição](docs/engenharia/constitution.md)

## Como executar o projeto

### Pré-requisitos

- Docker e Docker Compose (obrigatório para o ambiente local e para os testes de integração)
- .NET SDK 10 (versão fixada em [`global.json`](VIVORA_SERVICE/global.json)) e Node.js com npm, para rodar backend e frontend no host

### Configuração

```bash
cp .env.example .env
```

Preencha os valores do `.env`. Segredos como `Auth__Jwt__SigningKey` (Base64 de ao menos 32 bytes) e `Admin__Senha` não têm valor padrão e devem ser definidos por você. O `.env` não é versionado. Todas as variáveis estão documentadas em [`.env.example`](.env.example).

### Opção 1 — tudo em container (infra + API + SPA)

```bash
docker compose -f infra/docker-compose.yml --env-file .env up -d
```

Com os valores padrão do `.env.example`: SPA em `http://localhost:4200`, API em `http://localhost:5000` (health check em `/api/health`) e interface do Mailpit em `http://localhost:8025`.

### Opção 2 — infra em container, aplicação no host

```bash
docker compose -f infra/docker-compose.yml --env-file .env up -d postgres mailpit
```

Backend (a partir de `VIVORA_SERVICE/`; no host, os segredos vão para `dotnet user-secrets`, conforme o [ADR-0016](docs/adr/0016-containerizacao-da-aplicacao.md)):

```bash
dotnet run --project src/Api
```

Frontend (a partir de `VIVORA_CLIENT/`; o dev server encaminha `/api` para `http://localhost:5000` via `proxy.conf.json`):

```bash
npm ci
npm start
```

## Testes

**Backend** (a partir de `VIVORA_SERVICE/`):

```bash
dotnet test
```

Três projetos: `UnitTests`, `IntegrationTests` (usa Testcontainers com PostgreSQL, portanto exige Docker em execução) e `ArchitectureTests`. O projeto de integração aplica limiar de 85% de cobertura de linhas.

**Frontend** (a partir de `VIVORA_CLIENT/`):

```bash
npm test        # Vitest, com cobertura (limiar de 85%)
npm run lint    # ESLint
```

## Status do projeto

O VIVORA está em desenvolvimento ativo. O fluxo principal — cadastro e validação de profissionais, busca, disponibilidade, agendamento, cancelamento/remarcação, comunicações, registro de atendimento, prontuário e pedido de exames — está implementado no backend e no frontend (15 de 58 histórias concluídas, HU-001 a HU-015). As 43 restantes estão planejadas. Não há, nos artefatos do repositório, indicação de ambiente de produção ou deploy publicado; o ambiente documentado é o local.

## Licença

Distribuído sob a licença MIT. Consulte o arquivo [LICENSE](LICENSE).

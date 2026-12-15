# ADR-0002: Stack de backend — .NET 10 LTS, Minimal APIs, EF Core + Npgsql, xUnit

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2)
**Data:** 08/12/2026
**Relacionados:** ADR-0001 (monolito modular e módulos), ADR-0004 (PostgreSQL), ADR-0005 (constraints de agenda), ADR-0006 (disponibilidade), ADR-0007 (identidade), ADR-0008 (Result canônico), ADR-0011 (testes), ADR-0012 (ambiente local)

## Contexto

A constituição é agnóstica de linguagem e stack: ela fixa a regra e o número, e o pipeline define o instrumento (Premissa VII). A estrutura de projetos, porém, já está fixada por ela: backend e testes de backend somente sob `VIVORA_SERVICE/`, com `src/{Domain,Application,Infrastructure,Api}` e `tests/{UnitTests,IntegrationTests,ArchitectureTests}`. O usuário propôs e confirmou em D2 o conjunto .NET / Minimal APIs / EF Core / PostgreSQL / FluentValidation / Scalar / xUnit / SonarQube. O backend precisa suportar, sem mecanismos extras: domínio rico com invariantes (Premissa III), repositórios encapsulados e EF confinado à infraestrutura (Premissa IV), consultas paginadas e agregações na origem (Premissa V), correlação de logs do frontend à persistência (Premissa VI), nomenclatura de teste `Deve_[Comportamento]_[Condição]` no linter (Premissa VIII), portão de CI (Premissa IX) e um único mecanismo de resultado estruturado (Premissa X).

## Problema

Fixar uma stack e um conjunto mínimo de bibliotecas que tornem as premissas **[B]** verificáveis por ferramenta — cobertura, complexidade cognitiva, duplicação, nomenclatura de teste, teste de arquitetura — sem importar pacotes que adicionem indireção não justificada (Premissa II) e sem criar um projeto por módulo, que multiplicaria assemblies sem servir a nenhuma regra de negócio.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **.NET 10 (LTS) + ASP.NET Core Minimal APIs + EF Core/Npgsql** | LTS com suporte de longo prazo; um único ecossistema para API, ORM, validação, testes e análise estática; ferramentas maduras de teste de arquitetura e cobertura | **Adotada** (D2) |
| **Java / Spring Boot (JPA/Hibernate, Flyway, JUnit)** | Ecossistema forte, `spring-modulith` para módulos; porém curva de configuração maior e nenhum ganho sobre as premissas, que são agnósticas; contraria a stack proposta pelo usuário | Rejeitada |
| **Node.js / TypeScript (NestJS, Prisma)** | Rápido para CRUD e compartilha tipos com o front; domínio rico com invariantes e tipagem de valor exigem convenção manual, e DI/arquitetura ficam menos explícitas; contraria a escolha do usuário | Rejeitada |
| **.NET com Controllers + mediador (MediatR/CQRS)** | Padrão difundido e handlers isolados; introduz uma camada de indireção e um pacote por comando — indireção sem justificativa técnica concreta (Premissa II [I]) e risco de regra espalhada em handlers | Rejeitada: casos de uso explícitos na Application, chamados direto do endpoint |
| **Um projeto `.csproj` por módulo de negócio** (7 × 4 projetos) | Isolamento imposto pelo compilador entre módulos | Rejeitada para a primeira entrega: 28 projetos sem ganho de regra; ADR-0001 já torna a fronteira bloqueante por teste de arquitetura. Revisitar se um módulo precisar de fronteira física |
| **Dapper como mecanismo principal de escrita** | SQL explícito e controle fino | Rejeitada como mecanismo principal (sem migrations/mapeamento prontos); permitida pontualmente para leitura crítica, com justificativa |
| **ASP.NET Core Identity** | Implementação pronta de contas, papéis e recuperação | Rejeitada no ADR-0007: modelo de dados e framework brigam com as Premissas III/IV para os três papéis do VIVORA |
| **DataAnnotations no modelo** | Zero dependência extra | Rejeitada: validação de entrada é de borda e poluiria o Domain (Premissa III/IV). Adota-se FluentValidation na Application/Api |

## Decisão

Backend em **.NET 10 (LTS)**, linguagem C#, com:

- **Minimal APIs** para expor os casos de uso: um grupo de rotas por módulo, endpoint fino conforme a regra R5 do ADR-0001 (Premissa III [B]).
- **EF Core + Npgsql** como mecanismo de persistência, com migrations, confinados a `Infrastructure` (Premissa IV [B]); `btree_gist` e as `EXCLUDE` do ADR-0005 são criadas por migration do app.
- **FluentValidation** para validação de entrada na borda (formato, obrigatoriedade, faixa). **Não substitui invariante de agregado**: a regra de negócio mora no Domain e o resultado previsível sai como `Result` (ADR-0008). Validação de entrada e invariante de domínio coexistem de propósito.
- **Scalar** para a UI do contrato OpenAPI gerado pelo próprio ASP.NET Core — é o contrato que o cliente consome (ADR-0003).
- **xUnit** para testes, com a divisão de projetos e a estratégia definidas no ADR-0011.
- Analisadores habilitados e avisos como erro em projeto novo; `TreatWarningsAsErrors`, *nullable reference types* ativo.

**Estrutura de projetos fixada (Premissa VII):**

```text
VIVORA_SERVICE/
  VIVORA_SERVICE.slnx
  src/
    Domain/            # Domain/Catalog, Domain/Identity, Domain/Profiles, ... (por namespace de módulo)
    Application/       # Application/<Modulo> — casos de uso, contratos, Result (ADR-0008)
    Infrastructure/    # Infrastructure/<Modulo> — EF Core, DbContext, migrations, SMTP, adaptadores
    Api/               # Api/<Modulo> — grupos de rotas, autenticação/autorização, ProblemDetails, Scalar
  tests/
    UnitTests/  IntegrationTests/  ArchitectureTests/
```

Os **módulos do ADR-0001 são namespaces dentro de cada projeto**, não projetos separados. A organização de namespace por módulo é o que o teste de arquitetura (ADR-0011) verifica; a compilação não é o mecanismo de fronteira neste projeto.

Regras de dependência entre os quatro projetos, fixadas aqui e verificadas por teste de arquitetura: `Domain` sem dependência externa; `Application` depende só de `Domain`; `Infrastructure` depende de `Application`/`Domain`; `Api` depende de `Application`/`Domain` e registra implementações de `Infrastructure` apenas no ponto de entrada.

Revisitar a versão do .NET quando sair novo LTS, por novo ADR (este ADR fixa .NET 10 LTS, não "a versão mais recente").

## Justificativa

Uma stack única cobre todas as premissas verificáveis: cobertura e nomenclatura no xUnit + linter, complexidade e duplicação no Sonar (ADR-0011), fronteira entre camadas e módulos no teste de arquitetura, correlação no middleware nativo de logging estruturado. Minimal APIs + casos de uso explícitos entregam o endpoint fino da Premissa III com o mínimo de indireção, e EF Core dá migrations e mapeamento — que o ADR-0005 usa como garantia de negócio, não como detalhe de ORM. Manter módulos como namespaces evita 28 assemblies sem benefício de regra (Premissa II) mantendo a fronteira legível e testável.

## Consequências

### Positivas

- Um ecossistema, um pipeline de build: `dotnet build`, `dotnet test`, análise estática e cobertura no mesmo portão (Premissa IX).
- LTS previsível reduz retrabalho de upgrade e fixa a janela de manutenção das dependências.
- Contrato OpenAPI vivo no Scalar mantém frontend e backend alinhados sem contrato manual.
- EF Core confinado à Infrastructure torna a regra R3 do ADR-0001 verificável por teste de arquitetura.
- As garantias críticas de agenda ficam no banco acessível pelo provider (ADR-0005), com o EF apenas como transporte.

### Negativas

- Dependência do ciclo de release da Microsoft; a versão fica engessada até o próximo LTS por ADR.
- EF Core exige disciplina permanente contra N+1, lazy loading e agregação em memória (Premissa V) — o risco é real e é vigiado por teste de integração, não por construção.
- Modules como namespaces não são bloqueados pelo compilador: a fronteira depende do teste de arquitetura existir e passar; se ele for quebrado/removido, a deriva passa despercebida.
- Minimal APIs espalham rotas por grupos: exige convenção de agrupamento por módulo para não virar `Program.cs` monolítico.
- Duplication deliberada de validação (FluentValidation na borda + invariante no Domain) é código repetido por motivo, e precisa ser explicada na revisão para não ser "eliminada" como redundância (Premissa II).
- Scalar é menos difundido que o Swagger UI; depuração de contrato depende de ferramenta que o time precisa conhecer.

## Impactos nas Histórias de Usuário

| HU | Impacto da stack |
|---|---|
| HU-001 | Nenhum no backend (HU de cliente); o contrato OpenAPI apenas não precisa de endpoint novo |
| HU-002 | Casos de uso de cadastro/acesso/recuperação em `Application/Identity`; FluentValidation produz a mensagem de "e-mail duplicado" e "credenciais inválidas" como `Result` (ADR-0008) |
| HU-003 | Validação de "cadastro incompleto" na borda (conselho + especialidades) enquanto o Domain garante a invariante de credenciamento |
| HU-004 | CRUD do perfil com entity→DTO; a regra de publicação não vai ao endpoint (Premissa III) |
| HU-005 | Ciclo de status do credenciamento com `Result` tipado para "rejeição exige motivo"; autorização de papel no endpoint |
| HU-006 | Busca paginada com agregações no Postgres (Premissa V) — a stack precisa permitir `AsNoTracking` e projeção, o que o EF Core fornece |
| HU-007 | Grade, duração e exceções persistidas por EF; detecção de consultas no período por contrato de leitura |
| HU-008 | Migration com as constraints do ADR-0005; violação convertida em "horário indisponível" estruturado — nunca exceção de domínio |
| HU-009 | Máquina de estados da consulta como comportamento de entidade; listagem da agenda paginada |
| HU-010 | Transação EF única com as duas operações; falha no novo horário mantém a consulta original |
| HU-011 | `BackgroundService` no mesmo deploy (ADR-0009); sem serviço externo a operar |
| HU-012 | Autorização por vínculo no caso de uso; conteúdo clínico como texto, sem `JSONB` (ADR-0004) |
| HU-013 | Leitura agregada paginada com ordenação determinística (Premissa V) |
| HU-014 | Pedido de exames reusa o mesmo padrão de caso de uso + autorização por vínculo de HU-012 |
| HU-015 | Leitura do titular; sem endpoint "genérico": cada leitura é um caso de uso nomeado |

## Referências

- `docs/engenharia/constitution.md` — Premissas I, II, III, IV, V, VII, VIII, IX, X
- `.ape/config.yaml` — `backend: csharp`
- ADR-0001 (módulos e regras R1–R8), ADR-0011 (ferramentas de teste e portão)

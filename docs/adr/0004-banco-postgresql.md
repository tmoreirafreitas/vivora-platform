# ADR-0004: Banco de dados — PostgreSQL 17 com constraints como garantia de regra

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2/D4)
**Data:** 08/12/2026
**Relacionados:** ADR-0002 (EF Core + Npgsql), ADR-0005 (não-conflito com `EXCLUDE USING gist`), ADR-0006 (disponibilidade), ADR-0009 (notificações), ADR-0012 (ambiente local), ADR-0011 (Testcontainers)

## Contexto

O núcleo do VIVORA é fortemente relacional e com regras de integridade que não podem depender de disciplina de aplicação: e-mail único por conta, perfil publicado só depois de aprovado, especialidades vindas de catálogo fixo, um único local de atendimento por profissional, **um slot que não pode ser ocupado duas vezes** (regra de produto explícita no AGENTS.md), vínculo de atendimento que nasce no agendamento e sobrevive ao cancelamento, e um prontuário único por paciente lido por muitos profissionais. A busca filtra por especialidade **e** cidade/região sobre perfis publicados; o histórico clínico é leitura agregada paginada. O ambiente de desenvolvimento é Docker local (ADR-0012) e o produto será operado em infraestrutura ainda não escolhida — nada no backlog impõe um engine de nuvem.

## Problema

Escolher um engine que permita **declarar as invariantes críticas no banco**, de modo que concorrência e integridade sejam garantidas mesmo com duas requisições simultâneas (o caso de HU-008: dois pacientes disputando o mesmo horário), e que suporte a modelagem relacional de agenda sem forçar desnormalização prematura. Um banco que só aceita "checar-then-inserir" na aplicação transforma a regra central do produto em corrida.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **PostgreSQL 17** | Relacional completo, `tstzrange` + `EXCLUDE USING gist` com `btree_gist` (mecanismo exato do ADR-0005), índices parciais e compostos, constraints `check`/`unique`/FK, JSONB disponível quando justificado, container oficial leve, Testcontainers maduro | **Adotada** |
| **SQL Server** | Excelente com .NET, bom tooling; porém custo de licença fora do dev, **sem equivalente direto a `EXCLUDE USING gist`** — a não-sobreposição teria que ser reimplementada na aplicação ou por truques de índice único | Rejeitada: o mecanismo de garantia do ADR-0005 não existe com a mesma forma |
| **Oracle** | Integridade forte e escala comprovada; licença, operação e verbosidade desproporcionais ao porte; mesma ausência de exclusão por intervalo de tempo declarativa | Rejeitada: porte não paga o custo |
| **MongoDB** | Agrega bem para conteúdo clínico; mas o VIVORA é navegação relacional entre conta, perfil, credenciamento, agenda, vínculo e prontuário — modelar em documento levaria a duplicar consulta em prontuários e a perder a integridade referencial que é justamente a regra do produto; sem restrição de não-sobreposição declarativa | Rejeitada: modelo de dados e regras brigam |
| **SQLite (dev) + outro em produção** | Simplicidade local; sem `gist`/range, então as constraints do ADR-0005 não existiriam em dev e os testes de integração mentiriam | Rejeitada: dev e teste precisam do mesmo engine da produção |

## Decisão

O VIVORA usa **PostgreSQL 17** como banco único da aplicação (sem segundo banco de leitura na primeira entrega). Diretrizes vinculantes, complementadas pelo ADR-0005 e detalhadas em schema pela `ape-database` em `docs/banco/mer.md` e `docs/banco/der.md`:

- **Constraints são a garantia das invariantes críticas**, não a aplicação: unicidade de e-mail por conta, relações obrigatórias, limites de status e, principalmente, a não-sobreposição de horário por profissional e por paciente (ADR-0005). A aplicação converte a violação em resultado de negócio estruturado (Premissa X), nunca a deixa virar exceção de domínio.
- **Modelagem relacional normalizada** para conta, credenciamento, perfil, especialidades (muitos-para-muitos com o catálogo), disponibilidade, exceções, consulta, vínculo, notificação, registro de atendimento e pedido de exames. Prontuário é uma **visão de leitura** sobre registros e pedidos do mesmo paciente, não uma tabela duplicada.
- **JSONB apenas quando justificado** por regra real e registrado na entrega. Conteúdo clínico de texto livre (HU-012, HU-014) entra como texto, não como documento: não há consulta sobre suas chaves na primeira entrega, e texto simples preserva a Premissa II.
- **Índices são parte da história, não otimização posterior**: busca por especialidade + cidade/região sobre perfis publicados, leitura da agenda por profissional e período, central de notificações por destinatário e status, e o campo de lembrete de 24h (ADR-0009) — todos com índice declarado junto da migration.
- **Migrations versionadas pelo aplicativo** (EF Core, ADR-0002), incluindo a criação da extensão `btree_gist`. Proibido editar migration aplicada; cria-se outra.
- **Fuso**: datas e horários absolutos em `timestamptz` (UTC); o fuso local do profissional é dado de domínio com timezone IANA (ADR-0006, decisão D9).
- **Acesso pelo EF Core** (ADR-0002), com consultas paginadas e agregações executadas no banco (Premissa V [B]).

## Justificativa

A regra de produto "conflito de horário é impedido pelo sistema" é uma invariante de consistência entre duas transações concorrentes — problema que o Postgres resolve de forma declarativa com restrição de exclusão sobre intervalo temporal, e que qualquer outro engine da lista obrigaria a reimplementar na aplicação. Como o restante das regras do VIVORA é relacional e navegado por joins paginados, um único banco relacional cobre o produto inteiro, cabe num container de dev (ADR-0012) e pode ser levantado idêntico no teste de integração (ADR-0011) — o que torna a própria constraint testável de verdade.

## Consequências

### Positivas

- A garantia mais importante do produto (HU-008, HU-010) passa a ser impossibilitada no banco, não "combinada" na aplicação.
- Um único banco em dev, teste e produção elimina a classe de bug "funciona no SQLite".
- Consultas de busca, agenda e prontuário ficam pagináveis e agregáveis no servidor (Premissa V).
- Constraints de unicidade substituem checagens de duplicidade na aplicação (menos regra duplicada, Premissa II).
- Extensões e tipos de intervalo abrem espaço para evolução (agenda multi-local, feriados regionais) sem trocar de engine.

### Negativas

- A regra de não-conflito passa a existir em dois lugares que precisam concordar: a constraint no banco e o resultado de negócio na aplicação — o vocabulário de erros precisa ser explícito (ADR-0008), e o teste de integração é obrigatório (ADR-0011).
- Depende de extensão habilitada no ambiente; se o ambiente de produção não permitir `CREATE EXTENSION btree_gist`, o ADR-0005 precisa de reavaliação (registrado como condição no ADR-0012).
- Migration com DDL de restrição pode falhar em banco já populado (linhas em conflito); a estratégia de *backfill*/correção é da `ape-database` antes de aplicar.
- Conteúdo clínico em texto simples deixa de fora consulta estruturada (por exemplo, "listar todos os pedidos do exame X"); se o produto pedir isso, uma coluna JSONB justificada entra por nova decisão.
- Escolha de nuvem/provedor fica adiada: o ADR fixa o engine, não o serviço gerenciado.

## Impactos nas Histórias de Usuário

| HU | Impacto da escolha do banco |
|---|---|
| HU-001 | Nenhum |
| HU-002 | Unicidade de e-mail como `unique` no banco; recuperação de acesso persistida com token de uso único e expiração (ADR-0007) |
| HU-003 | Credenciamento com FK para o catálogo de especialidades e status como coluna com restrição de valor; e-mail único compartilhado com HU-002 |
| HU-004 | Perfil com um único local (relação 1..1) e muitos-para-muitos com especialidades; incompletude não aparece na busca por índice parcial sobre perfil publicado |
| HU-005 | Fila de pendentes por status; histórico de reenvios e de quem analisou como linhas relacionais |
| HU-006 | Índice composto (especialidade, cidade/região) sobre perfis publicados; paginação e contagem executadas no banco (Premissa V) |
| HU-007 | Grade semanal e exceções como tabelas próprias; o conflito entre bloqueio pretendido e consultas existentes é descoberto por consulta no período (ADR-0006) |
| HU-008 | **História central desta decisão**: a não-sobreposição por profissional e por paciente é constraint de exclusão (ADR-0005), não checagem de aplicação |
| HU-009 | Status da consulta com restrição de domínio de valor; cancelar libera o intervalo (a restrição deixa de cobri-lo) |
| HU-010 | Remarcação é uma transação que remove um intervalo e insere outro; a constraint decide a disputa |
| HU-011 | Notificação com destinatário, evento, canal e status lida/não lida, com índice no momento do lembrete (ADR-0009) |
| HU-012 | Registro vinculado a consulta e a autor; conteúdo em texto; prontuário derivado do paciente |
| HU-013 | Prontuário como leitura agregada com ordenação cronológica determinística e paginação |
| HU-014 | Pedido de exames como linha relacionada ao prontuário, texto livre de exames e instruções |
| HU-015 | Acesso do titular sobre a mesma leitura agregada; sem cópia de dados clínicos por perfil |

## Referências

- `docs/engenharia/constitution.md` — Premissas II, IV, V, IX, X
- `AGENTS.md` — "Conflito de horário é impedido pelo sistema"
- ADR-0005 (mecanismo de não-conflito), ADR-0006 (grade e fuso), ADR-0011 (Testcontainers-Postgres), ADR-0012 (ambiente local)
- Detalhamento de schema: `docs/banco/mer.md` e `docs/banco/der.md` (território da `ape-database`)

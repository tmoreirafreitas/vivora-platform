# Documentação VIVORA — índice

**Atualizado:** 2026-12-14 · **Estado do projeto:** **blueprint aprovado em 2026-12-08** (painéis D1–D11) — contrato executivo em vigor e **sete HUs entregues**: HU-001 (landing, 2026-12-09), HU-002 (cadastro, acesso e recuperação do paciente, 2026-12-10), HU-003 (cadastro e acesso do profissional, 2026-12-10), HU-004 (perfil público do profissional, 2026-12-11), HU-005 (validação de cadastros, 2026-12-11), HU-006 (busca de profissionais, 2026-12-11) e HU-007 (disponibilidade de atendimento, 2026-12-11). Ambiente local ampliado em 2026-12-14: a aplicação passou a correr em container junto da infra ([ADR-0016](adr/0016-containerizacao-da-aplicacao.md))

> Este é o mapa de toda a documentação do VIVORA. **Fonte da verdade das decisões:** os ADRs (`adr/`) e a constituição (`engenharia/constitution.md`) — os demais documentos consolidam e explicam, nunca decidem de novo. Convenção APE: cada documento declara `Território` (quem o mantém) e é atualizado **no mesmo PR** que muda o que ele descreve.

---

## Por onde começar

| Você é… | Comece por |
|---|---|
| Produto / negócio | [`negocio/visao.md`](negocio/visao.md) → [`negocio/jornadas.md`](negocio/jornadas.md) → [`negocio/regras.md`](negocio/regras.md) |
| Desenvolvimento (novo no projeto) | [`arquitetura/visao-geral.md`](arquitetura/visao-geral.md) → [`arquitetura/c4.md`](arquitetura/c4.md) → os ADRs → [`banco/mer.md`](banco/mer.md) |
| Implementando uma HU | A HU em `produto/historias/` + [`negocio/glossario.md`](negocio/glossario.md) + o ADR do mecanismo envolvido (tabela §6 da visão geral) |
| Revisão / portão de qualidade | [`engenharia/constitution.md`](engenharia/constitution.md) + [`arquitetura/estrategia-de-seguranca.md`](arquitetura/estrategia-de-seguranca.md) |

## Engenharia — regras inegociáveis

| Documento | O que é |
|---|---|
| [`engenharia/constitution.md`](engenharia/constitution.md) | Constituição v1.2 — Premissas I–X, verificáveis, agnósticas de stack |

## Decisões arquiteturais — `adr/` (fonte da verdade)

Aceitas em 2026-12-08 (0001–0013); 0014–0016 aceitas nas próprias datas:

| ADR | Decisão |
|---|---|
| [ADR-0001](adr/0001-estilo-arquitetural-monolito-modular.md) | Estilo arquitetural — monolito modular com SPA Angular por funcionalidades (os 7 módulos e o grafo R1–R8) |
| [ADR-0002](adr/0002-stack-backend-dotnet10.md) | Backend — .NET 10 LTS, Minimal APIs, EF Core + Npgsql, xUnit |
| [ADR-0003](adr/0003-stack-frontend-angular22.md) | Frontend — Angular 22 + Signals, SCSS com tokens, Optimus UI |
| [ADR-0004](adr/0004-banco-postgresql.md) | Banco — PostgreSQL 17 com constraints como garantia de regra |
| [ADR-0005](adr/0005-concorrencia-agendamento-via-constraints-postgres.md) | Concorrência de agendamento por `EXCLUDE USING gist` |
| [ADR-0006](adr/0006-disponibilidade-template-semanal.md) | Disponibilidade — template semanal + exceções; livres calculados na leitura |
| [ADR-0007](adr/0007-autenticacao-e-identidade.md) | Autenticação — Identity próprio, BCrypt + JWT curto + refresh rotativo |
| [ADR-0008](adr/0008-result-canonico-e-politica-de-excecoes.md) | `Result<T>` canônico e política de exceções (kernel no Domínio desde o ADR-0014) |
| [ADR-0009](adr/0009-comunicacoes-notificacoes-e-email.md) | Comunicações — central persistida + e-mail SMTP com worker in-process |
| [ADR-0010](adr/0010-observabilidade-e-correlacao.md) | Observabilidade — logs estruturados e correlação W3C |
| [ADR-0011](adr/0011-estrategia-de-testes-e-portao-de-qualidade.md) | Testes — xUnit + Testcontainers + teste de arquitetura; Vitest; cobertura ≥ 85% |
| [ADR-0012](adr/0012-ambiente-local-docker-compose.md) | Ambiente local — Docker Compose (Postgres 17 + Mailpit); item 1 substituído pelo ADR-0016 |
| [ADR-0013](adr/0013-fluxo-git-github-flow.md) | Git — GitHub Flow, conventional commits, PR por fatia vertical |
| [ADR-0014](adr/0014-kernel-do-result-no-dominio.md) | Kernel do `Result` no Domínio (`Vivora.Domain.Kernel`) — substitui parcialmente o ADR-0008 |
| [ADR-0015](adr/0015-busca-por-localidade-full-text-search.md) | Busca por localidade — full-text search por token (português + `unaccent`, índice GIN) |
| [ADR-0016](adr/0016-containerizacao-da-aplicacao.md) | Conteinerização da aplicação — imagem por projeto, compose único (infra + api + SPA), configuração e segredos por ambiente |

## Arquitetura — `arquitetura/`

| Documento | O que é |
|---|---|
| [`arquitetura/visao-geral.md`](arquitetura/visao-geral.md) | Ponto de entrada técnico: monolito + SPA, os 7 módulos, estrutura de código, mecanismos transversais, arquitetura evolutiva |
| [`arquitetura/c4.md`](arquitetura/c4.md) | Diagramas C4 em Mermaid — contexto, contêineres, componentes e deployment do ambiente local |
| [`arquitetura/identidade-visual.md`](arquitetura/identidade-visual.md) | Paleta, tipografia, tokens e acessibilidade — identidade como característica central |
| [`arquitetura/estrategia-de-seguranca.md`](arquitetura/estrategia-de-seguranca.md) | Requisitos SEG-* vinculantes (auth, LGPD, logs, superfícies) |

## Banco — `banco/`

| Documento | O que é |
|---|---|
| [`banco/mer.md`](banco/mer.md) | Modelo conceitual — 20 entidades, cardinalidades, invariantes, máquina de estados da Consulta |
| [`banco/der.md`](banco/der.md) | Detalhamento físico — 20 tabelas + 2 views, constraints, índices, pendências P1–P7 |

## Negócio — `negocio/`

| Documento | O que é |
|---|---|
| [`negocio/visao.md`](negocio/visao.md) | Produto, atores, objetivos, escopo (pagamento fora), métricas sugeridas |
| [`negocio/glossario.md`](negocio/glossario.md) | Vocabulário oficial pt-BR ↔ nome no código (en) — mapa derivado do `mer.md` |
| [`negocio/regras.md`](negocio/regras.md) | As 10 regras que valem em qualquer história (R01–R10) |
| [`negocio/jornadas.md`](negocio/jornadas.md) | Jornada completa do paciente, do profissional e do administrador |

## Produto — `produto/` (território do backlog, leitura para as demais skills)

- [`produto/backlog.md`](produto/backlog.md) — contexto, decisões de produto e o backlog HU-001…HU-015

Histórias, em [`produto/historias/`](produto/historias/):

| HU | Título |
|---|---|
| [HU-001](produto/historias/HU-001-landing-page-institucional.md) | Página inicial institucional e vitrine do produto — **entregue 2026-12-09** |
| [HU-002](produto/historias/HU-002-cadastro-e-acesso-do-paciente.md) | Cadastro e acesso do paciente — **entregue 2026-12-10** (quatro fluxos documentados, ver `fluxos/` abaixo) |
| [HU-003](produto/historias/HU-003-cadastro-e-acesso-do-profissional.md) | Cadastro e acesso do profissional de saúde |
| [HU-004](produto/historias/HU-004-perfil-profissional-publico.md) | Perfil profissional público — **entregue 2026-12-11** (fluxo em `fluxos/perfil-publico-do-profissional.md`) |
| [HU-005](produto/historias/HU-005-validacao-de-cadastro-de-profissionais.md) | Validação de cadastro de profissionais (administrador) — **entregue 2026-12-11** (fluxo em `fluxos/validacao-de-profissionais.md`) |
| [HU-006](produto/historias/HU-006-busca-de-profissionais-por-especialidade.md) | Busca de profissionais por especialidade — **entregue 2026-12-11** (fluxo em `fluxos/busca-de-profissionais.md`) |
| [HU-007](produto/historias/HU-007-disponibilidade-de-atendimento.md) | Disponibilidade de atendimento — **entregue 2026-12-11** (fluxo em `fluxos/disponibilidade-de-atendimento.md`) |
| [HU-008](produto/historias/HU-008-agendar-consulta.md) | Agendar consulta — **entregue 2026-12-11** (fluxo em `fluxos/agendar-consulta.md`) |
| [HU-009](produto/historias/HU-009-agenda-do-profissional.md) | Agenda do profissional — **entregue 2026-12-11** (fluxo em `fluxos/agenda-do-profissional.md`) |
| [HU-010](produto/historias/HU-010-cancelar-ou-remarcar-consulta.md) | Cancelar ou remarcar consulta — **entregue 2026-12-11** (fluxo em `fluxos/cancelar-ou-remarcar-consulta.md`) |
| [HU-011](produto/historias/HU-011-comunicacoes-de-agendamento.md) | Comunicações de agendamento — **entregue 2026-12-11** (fluxo em `fluxos/comunicacoes-de-agendamento.md`) |
| [HU-012](produto/historias/HU-012-registro-de-atendimento.md) | Registro de atendimento — **entregue 2026-12-11** (fluxo em `fluxos/registro-de-atendimento.md`) |
| [HU-013](produto/historias/HU-013-historico-clinico-do-paciente.md) | Histórico clínico do paciente (profissional) — **entregue 2026-12-11** (fluxo em `fluxos/historico-clinico-do-paciente.md`) |
| [HU-014](produto/historias/HU-014-pedido-de-exames.md) | Pedido de exames — **entregue 2026-12-11** (fluxo em `fluxos/pedido-de-exames.md`) |
| [HU-015](produto/historias/HU-015-historico-de-consultas-e-prontuario-do-paciente.md) | Histórico de consultas e prontuário do paciente — **entregue 2026-12-11** (fluxo em `fluxos/historico-e-prontuario-do-paciente.md`) |

## `docs/fluxos/` — nasce com a implementação

Fluxos detalhados (sequência por caso de uso) nascem **com a implementação**: cada HU implementada traz o diagrama do seu caminho crítico aqui, verificado pelo mesmo portão de Mermaid abaixo. Documentar fluxo antes do código seria inventar comportamento.

| Fluxo | HU | O que cobre |
|---|---|---|
| [`fluxos/cadastro-de-paciente.md`](fluxos/cadastro-de-paciente.md) | HU-002 | cadastro com sessão imediata, e-mail duplicado e o contrato de `POST /api/identidade/pacientes` |
| [`fluxos/acesso-do-paciente.md`](fluxos/acesso-do-paciente.md) | HU-002 | login, hash dummy anti-tempo, upgrade de hash e os portões anti-força-bruta (IP + conta) |
| [`fluxos/renovacao-e-logout-de-sessao.md`](fluxos/renovacao-e-logout-de-sessao.md) | HU-002 | arranque da SPA com renovação silenciosa, refresh rotativo em cookie `HttpOnly`, CSRF, reuso por família, logout real e o modelo de sessão do frontend |
| [`fluxos/recuperacao-de-acesso.md`](fluxos/recuperacao-de-acesso.md) | HU-002 | link de uso único via outbox + worker SMTP, redefinição com revogação em cascata e contrato de recuperação |
| [`fluxos/cadastro-de-profissional.md`](fluxos/cadastro-de-profissional.md) | HU-003 | cadastro com credenciamento pendente e sessão imediata, catálogo paginado, status do próprio credenciamento e o contrato de `POST /api/profissionais` |
| [`fluxos/perfil-publico-do-profissional.md`](fluxos/perfil-publico-do-profissional.md) | HU-004 | configuração do perfil (especialidades + local único), publicação derivada sem flag, visão pública anônima só-publicado e o contrato de `/meu-perfil` e `/perfil-publico` |
| [`fluxos/validacao-de-profissionais.md`](fluxos/validacao-de-profissionais.md) | HU-005 | fila de pendentes do administrador (FIFO paginada), aprovar publicando por derivação, rejeitar com motivo obrigatório, reenvio do profissional de volta à fila e o contrato das rotas de administração e reenvio |
| [`fluxos/busca-de-profissionais.md`](fluxos/busca-de-profissionais.md) | HU-006 | busca pública por especialidade obrigatória sobre publicados, refinamento por token sobre cidade/região (full-text search, ADR-0015), ordenação por nome e o contrato paginado anônimo |
| [`fluxos/disponibilidade-de-atendimento.md`](fluxos/disponibilidade-de-atendimento.md) | HU-007 | grade semanal e duração do profissional, exceções pontuais em relógio local convertidas ao UTC do fuso, recusa de bloqueio sobre consultas e horários livres calculados na leitura para publicados |
| [`fluxos/agendar-consulta.md`](fluxos/agendar-consulta.md) | HU-008 | confirmação imediata de horário livre exato com duração congelada, disputa e sobreposição resolvidas pelas restrições de exclusão do banco, vínculo criado na mesma transação e lista paginada de próximas consultas do paciente |
| [`fluxos/agenda-do-profissional.md`](fluxos/agenda-do-profissional.md) | HU-009 | agenda futura do profissional por data (paciente, horário, status), cancelar liberando o horário e marcar como realizada com guarda de dono, máquina de estados da consulta e o paciente vendo o cancelamento na própria lista |
| [`fluxos/cancelar-ou-remarcar-consulta.md`](fluxos/cancelar-ou-remarcar-consulta.md) | HU-010 | paciente cancela a própria consulta liberando o horário e remarca para outro horário livre do mesmo profissional numa só transação (disputa mantém a original), com guarda de dono e máquina de estados atualizada |
| [`fluxos/comunicacoes-de-agendamento.md`](fluxos/comunicacoes-de-agendamento.md) | HU-011 | confirmação, lembrete pré-criado de 24h, aviso de cancelamento e de remarcação por e-mail e central na mesma transação do fato, mapa evento×destinatário×canal, modelos de e-mail e o contrato da central (listar, marcar lida e marcar todas) |
| [`fluxos/registro-de-atendimento.md`](fluxos/registro-de-atendimento.md) | HU-012 | registro de atendimento sobre consulta realizada (um por consulta, edição só do autor), acesso por vínculo com 404 anti-enumeração, leitura cronológica do prontuário identificada por autor e consulta e o contrato de registro e prontuário |
| [`fluxos/pedido-de-exames.md`](fluxos/pedido-de-exames.md) | HU-014 | pedido de exames em texto livre a qualquer momento do vínculo (exames até 2.000, instruções opcionais até 4.000, edição só do autor), acesso negado sem vínculo com 404 anti-enumeração, timeline única do prontuário intercalando registros e pedidos e o contrato de `/pedidos-exames` |
| [`fluxos/historico-clinico-do-paciente.md`](fluxos/historico-clinico-do-paciente.md) | HU-013 | lista dos pacientes com vínculo do profissional (consulta mais recente, total de registros, filtro por nome sem acento), vínculo que sobrevive ao cancelamento, prontuário multi-autor negado sem vínculo e o contrato de `/meus-pacientes` |
| [`fluxos/historico-e-prontuario-do-paciente.md`](fluxos/historico-e-prontuario-do-paciente.md) | HU-015 | acesso do titular aos próprios dados: histórico de consultas em todas as situações (mais recente primeiro, filtro por situação no servidor), prontuário do paciente com autor e data, o que foi registrado em cada atendimento realizado (registro e pedidos vinculados), negação a terceiros e o contrato de `/meu-historico` e `/meu-prontuario` |

## Manutenção e portões

- **Regra de deriva:** contrato de API, schema ou fluxo mudou → a documentação correspondente é atualizada **no mesmo commit/PR** (constituição). ADR muda → ADR é a fonte e os documentos derivados apontam para ele, sem duplicar decisão.
- **Idiomas:** documentação e termos de negócio em **pt-BR**; código e identificadores em **inglês**; o [`glossario.md`](negocio/glossario.md) é o mapa oficial entre os dois.
- **Portões desta documentação** (precisam passar verde; diagrama que não renderiza é bug): os validadores de estrutura da árvore `docs/` e de sintaxe dos diagramas Mermaid rodam sobre este diretório e precisam terminar com 0 erros — a suíte de integração e a revisão de código conferem os dois a cada mudança de contrato, schema ou fluxo.

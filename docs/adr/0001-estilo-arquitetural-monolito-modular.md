# ADR-0001: Estilo arquitetural — monolito modular com SPA Angular por funcionalidades

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D1)
**Data:** 08/12/2026
**Relacionados:** ADR-0002 (stack backend), ADR-0003 (stack frontend), ADR-0004 (banco), ADR-0005 (não-conflito de agenda), ADR-0006 (disponibilidade), ADR-0007 (identidade), ADR-0008 (Result canônico), ADR-0011 (testes de arquitetura)

## Contexto

O VIVORA conecta paciente, profissional de saúde e administrador em torno de quatro capacidades com regras de negócio próprias e invariáveis: encontrar profissional (especialidade + cidade/região), publicar disponibilidade em grade semanal, agendar com slot garantido no momento da escolha e acompanhar o cuidado (prontuário único por paciente, acesso por vínculo). A primeira entrega utilizável vai de HU-001 a HU-008 e atravessa cadastro, busca, disponibilidade e agendamento de ponta a ponta. O produto é uma aplicação web única, com identidade visual e fluidez de navegação como característica central (AGENTS.md), desenvolvida por uma equipe pequena com squads de especialistas do APE. Não há requisito de escala, de times autônomos ou de deploys independentes declarado no backlog, e pagamento está fora do escopo inicial.

## Problema

Como manter separadas as regras de sete domínios que precisam conversar entre si — impedindo que "agenda", "vínculo" e "prontuário" se misturem ou se dupliquem em serviços compartilhados (Premissa II: proibido duplicar regra entre módulos ou camadas) — e ao mesmo tempo impedir que o mecanismo de persistência vaze para dentro do domínio (Premissa IV: acesso à persistência restrito à infraestrutura), **sem** pagar o custo operacional de um sistema distribuído em um produto que ainda está na primeira entrega? E, uma vez definido o desenho, como torná-lo fiscalizável por máquina (Premissa IX) em vez de depender de disciplina de revisão?

## Alternativas consideradas

| Alternativa | Quando faria sentido | Por que foi rejeitada para o VIVORA |
|---|---|---|
| **Microsserviços** (um serviço por domínio, deploy independente) | Contextos delimitados maduros, equipes autônomas, necessidades distintas de escala ou disponibilidade | O porte do produto não paga o custo: rede, transação distribuída (a remarcação atômica de HU-010 exigiria saga), observabilidade distribuída, contratos versionados e ambiente local com 7 serviços. Não há equipe autônoma nem requisito de escala no backlog. Introduziria acoplamento por rede exatamente onde o VIVORA precisa de transação única |
| **Clean Architecture / Hexagonal puros** (Entities → Use Cases → Adapters, portas e adaptadores formais em toda a fronteira) | Regras de negócio críticas com forte independência de frameworks e múltiplas infraestruturas intercambiáveis | A camada de projeto já exigida pela Premissa VII (Domain, Application, Infrastructure, Api) **já é** o corte da Clean/Hexagonal; dobrá-lo com portas e adaptadores em cada fronteira duplica a Premissa IV sem adicionar regra de negócio, contra a Premissa II ("nenhum padrão, abstração, interface, camada ou mecanismo de indireção sem justificativa técnica concreta"). Adotamos apenas o mecanismo de porta onde ele resolve um problema real: a comunicação entre módulos (regra R2) |
| **Monolito em camadas sem módulos** (Controller → Service → Repository) | Domínio simples, CRUD, prazo curto | Sete domínios com invariantes próprios virariam "serviços grandes" com regras dispersas; nada impede `ProntuarioService` de ler a agenda diretamente, nem a regra de vínculo de ser reimplementada em dois lugares. A fronteira entre domínios ficaria invisível e não fiscalizável por teste de arquitetura |
| **Monolito modular** (módulos por contexto de negócio dentro de um único deploy) — **adotada** | Domínio médio/grande, equipe única ou várias equipes no mesmo deploy, necessidade de fronteiras internas explícitas | Custo real é a disciplina de encapsulamento — que aqui é delegada a teste de arquitetura (ADR-0011), deixando de ser disciplina de revisão |

Também avaliadas e **não** adotadas por não servirem ao problema (Premissa II, KISS/YAGNI): CQRS com modelos de leitura separados (a leitura do VIVORA é relacional e atendida pelo mesmo banco), event-driven com broker externo (ver ADR-0009), event sourcing e vertical slice pura (duplicaria conceitos como "consulta" e "vínculo" entre fatias).

## Decisão

O VIVORA é um **monolito modular**: um único artefato implantável de backend em `VIVORA_SERVICE/` e uma **SPA Angular** em `VIVORA_CLIENT/`, que se comunica com o backend exclusivamente por HTTP/JSON (ADR-0003). Não há comunicação entre processos dentro do backend na primeira entrega.

Dentro do backend existem **7 módulos de negócio**, materializados como namespaces dentro de cada projeto da solução (um único projeto por camada, módulos como subnamespaces — ADR-0002). Cada módulo tem seu Domain, seus casos de uso na Application e seus adaptadores na Infrastructure, sempre dentro do mesmo par de projetos.

### Mapa dos módulos

| Módulo | Responsabilidade (o que o módulo possui) | HUs servidas |
|---|---|---|
| **Catalog** | Catálogo fixo de especialidades definido pelo produto; referência de leitura para cadastro, perfil e busca. Sem regra de escrita pelo usuário | HU-003, HU-004, HU-006 |
| **Identity** | Contas (paciente, profissional, administrador), credenciais, papéis, recuperação de acesso, emissão e revogação de tokens (ADR-0007) | HU-002, HU-003, HU-005 (papel), suporte a toda HU autenticada |
| **Profiles** | Credenciamento do profissional (registro no conselho, especialidades, status pendente/aprovado/rejeitado, reenvio), perfil público (especialidades + local único de atendimento) e busca por especialidade e cidade/região | HU-003, HU-004, HU-005, HU-006 |
| **Availability** | Grade semanal recorrente (dias e faixas), duração do atendimento, exceções pontuais (folga, feriado, bloqueio) e o cálculo em leitura dos horários livres (ADR-0006) | HU-007, HU-008 (leitura), HU-010 (leitura) |
| **Scheduling** | Agregado Consulta (agendada · cancelada · realizada), agendamento confirmado na escolha, garantia de não-conflito (ADR-0005), cancelamento, remarcação atômica, agenda do profissional, e o agregado **Vínculo de atendimento** (nasce no agendamento, sobrevive ao cancelamento) | HU-008, HU-009, HU-010 |
| **Notifications** | Central de notificações persistida, disparo de confirmação/lembrete/aviso de cancelamento, envio por e-mail, status por notificação, retentativa e lembrete de 24h re-marcado na remarcação (ADR-0009) | HU-011, apoio a HU-002, HU-003 (e-mail de recuperação), HU-005 (comunicação da rejeição), HU-009, HU-010 |
| **Clinical** | Registro de atendimento, pedido de exames, prontuário único por paciente, leitura agregada cronológica e autorização por vínculo/titular | HU-012, HU-013, HU-014, HU-015 |

HU-001 (landing page) não possui módulo de backend: é conteúdo do cliente (ADR-0003).

### Regras de dependência entre módulos

- **R1 — Comunicação apenas por contrato de Application.** Um módulo conversa com outro somente por contrato (interface + DTO) exposto pela Application do módulo dono do caso de uso, resolvido por injeção de dependência. Proibido a um módulo referenciar entidade interna, repositório concreto, `DbSet` ou tabela de outro módulo (Premissa IV).
- **R2 — Contrato pertence a quem consome, implementação a quem possui.** O contrato de leitura é declarado na Application do módulo consumidor e implementado por um adaptador na Infrastructure do módulo dono do dado. Isso mantém o grafo de dependências de compilação entre módulos acíclico e faz a dependência apontar para quem possui a informação (Premissa IV: "a comunicação entre camadas ocorre somente por contratos explícitos; o registro de implementações cabe ao mecanismo de injeção de dependência da própria camada").
- **R3 — EF Core/Npgsql somente em Infrastructure.** Domain e Application não referenciam o mecanismo de persistência (Premissa IV [B], ADR-0002).
- **R4 — Domain não depende de framework nem de outra camada.** Entidade sem atributo de EF ou ASP.NET (Premissa III, Premissa IV).
- **R5 — Endpoint é fino.** Autenticação, autorização de papel, validação de entrada, chamada de um caso de uso e conversão de `Result` em resposta (ADR-0008). Proibido regra de negócio em endpoint, repositório ou serviço de infraestrutura (Premissa III [B]).
- **R6 — Clinical lê Vínculo via contrato de Scheduling.** O vínculo de atendimento pertence a Scheduling; Clinical pergunta "este profissional tem vínculo com este paciente?" por contrato e nunca reimplementa nem reescreve essa regra (Premissa II [B], Premissa III).
- **R7 — Um agregado, um dono.** Cada tabela/agregado tem exatamente um módulo com direito de escrita; os demais leem por contrato. Proibido compartilhar entidade entre módulos.
- **R8 — Sem ciclos.** Exceto o par declarado abaixo, o grafo de contratos entre módulos é acíclico; a regra é verificada por teste de arquitetura (ADR-0011), não por revisão.

Par declarado: **Availability ↔ Scheduling**. Scheduling precisa saber se o período escolhido é atendível (dentro da grade, não bloqueado) e Availability precisa saber se há consultas marcadas no período que se quer bloquear (HU-007). Os dois sentidos convivem como dois contratos de consumidor (R2), sem ciclo de compilação. A garantia dura de não-sobreposição não passa por nenhum dos dois: é do banco (ADR-0005).

```mermaid
flowchart LR
  API["Api — endpoints finos (R5)"]
  CAT["Catalog"]
  ID["Identity"]
  PRO["Profiles"]
  AVL["Availability"]
  SCH["Scheduling (consulta + vínculo)"]
  NOT["Notifications"]
  CLI["Clinical"]

  API --> CAT
  API --> ID
  API --> PRO
  API --> AVL
  API --> SCH
  API --> NOT
  API --> CLI

  PRO --> ID
  PRO --> CAT
  AVL --> SCH
  SCH --> AVL
  SCH --> NOT
  NOT --> ID
  CLI --> SCH
```

A seta significa "consome contrato público de". A `Api` toca apenas a Application dos módulos.

### Estrutura de referência (Premissa VII)

```text
VIVORA_SERVICE/
  src/
    Domain/          # entidades, objetos de valor, invariantes — por namespace de módulo
    Application/     # casos de uso, contratos de repositório, contratos entre módulos, Result
    Infrastructure/  # EF Core, Npgsql, migrations, SMTP, adaptadores entre módulos
    Api/             # Minimal APIs, autenticação/autorização, ProblemDetails, Scalar
  tests/
    UnitTests/  IntegrationTests/  ArchitectureTests/

VIVORA_CLIENT/
  src/app/{core,layout,features,shared}   # detalhes e espelhamento dos módulos no ADR-0003
```

## Justificativa

O domínio do VIVORA é fortemente relacional e tem invariantes que só são garantidas numa única transação com o banco (ADR-0004, ADR-0005): o monolito mantém a remarcação de HU-010 e a disputa de HU-008 como operação atômica local, o que microsserviços transformariam em saga. Ao mesmo tempo, sete domínios com regras que se referenciam exigem fronteira explícita — o módulo dá essa fronteira dentro de um único deploy, e o teste de arquitetura (ADR-0011) transforma a fronteira em bloqueio de CI (Premissa IX) em vez de acordo verbal. A SPA separada preserva a exigência central de produto (experiência visual fluida e responsiva) com o framework escolhido pelo usuário, sem acoplar o ciclo de evolução da interface ao deploy do backend.

## Consequências

### Positivas

- Transação única e local para agendar, cancelar e remarcar: a atomicidade exigida por HU-010 é trivial de obter.
- Fronteiras nomeadas e legíveis: "onde entra esta regra?" tem resposta única (o mapa acima), o que reduz retrabalho de revisão.
- Regras R1–R8 viram testes de arquitetura bloqueantes; violação pega no PR, não em produção (Premissa IX).
- Ambiente local mínimo: banco + captador de e-mail (ADR-0012). Nenhum serviço extra para desenvolver.
- Reuso natural de leitores: a busca de HU-006 e a agenda de HU-009 consultam o mesmo dono de dado por contratos diferentes.
- Evolução possível: um módulo com contrato e dados próprios pode, um dia, ser extraído sem redesenhar os demais — sem pagar esse custo agora.

### Negativas

- Um deploy único: um defeito em qualquer módulo derruba todo o sistema, e a escala é do conjunto, não do módulo.
- O encapsulamento não é imposto pela compilação entre módulos (mesma assembly por camada); depende de disciplina + teste de arquitetura. A fronteira é menos visível no explorer do que pastas separadas por módulo.
- O par Availability ↔ Scheduling é um ponto de acoplamento reconhecido: mudança no conceito "período atendível" toca dois módulos.
- Sete módulos em quatro projetos exigem convenção de namespace respeitada; sem o teste de arquitetura, a fronteira degenera.
- A separação backend/SPA exige contrato explícito (OpenAPI/Scalar) e tratamento de erros acordado (ADR-0008) — custo que um app server-rendered não teria.

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-001 | Só cliente: páginas da SPA, sem módulo de backend. Identidade visual por tokens do ADR-0003 |
| HU-002 | Conta e recuperação em **Identity**; telas na feature `auth` do cliente |
| HU-003 | Dividido conscientemente: conta em **Identity**, credenciamento em **Profiles**; o caso de uso de cadastro fica em Profiles e usa contrato de Identity (R1/R2) |
| HU-004 | **Profiles** é dono do perfil público; a publicação condicionada a HU-005 vive nesse módulo, não na tela |
| HU-005 | **Profiles** possui o ciclo pendente/aprovado/rejeitado; **Identity** fornece o papel `admin` para autorizar a fila; rejeição comunica por **Notifications** |
| HU-006 | Busca é caso de uso de **Profiles** (leitura paginada pela Premissa V) lendo **Catalog** por contrato; visitante usa rota pública da SPA |
| HU-007 | **Availability** possui grade, duração e exceções; o aviso "há consultas neste período" é obtido do contrato de leitura de **Scheduling** (R2) — a regra continua em um só lugar |
| HU-008 | **Scheduling** é o único escriba de Consulta e Vínculo; valida período atendível pelo contrato de **Availability** e grava; a não-sobreposição é garantida no banco (ADR-0005), não por checagem em memória entre módulos |
| HU-009 | Agenda e "marcar realizada" em **Scheduling**; a marcação de realizada é o gatilho que libera HU-012 |
| HU-010 | Remarcação é **um** caso de uso de Scheduling dentro de uma transação única — consequência direta do monolito; não há fronteira de processo no meio do fluxo |
| HU-011 | **Notifications** é chamado por Scheduling ao agendar/cancelar/remarcar e resolve destinatários por contrato de **Identity** |
| HU-012 | **Clinical** cria o registro; a pergunta "tem vínculo?" e "a consulta foi realizada?" vêm por contrato de **Scheduling** (R6) |
| HU-013 | Leitura agregada do prontuário em **Clinical**, autorização pelo vínculo de **Scheduling**; o vínculo sobrevive ao cancelamento porque é dono de Scheduling |
| HU-014 | Pedido de exames entra no **Clinical** reusando vínculo, prontuário e regras de acesso de HU-012 |
| HU-015 | Acesso do titular em **Clinical** (autorização no caso de uso, Premissa III) + telas da feature do paciente |

## Referências

- `docs/engenharia/constitution.md` — Premissas II, III, IV, V, VII, IX (decisão), X (via ADR-0008)
- `docs/produto/backlog.md` e `docs/produto/historias/` — HU-001…HU-015
- `.ape/config.yaml` — `arquitetura: monolito-modular`, lista de `modulos`

# Modelo de dados conceitual (MER) — VIVORA

**Atualizado:** 2026-12-08 · **Território:** `ape-database` (redação inicial do blueprint) · **Engine:** PostgreSQL 17 (ADR-0004)

> **Escopo:** o **conceitual** — entidades, relações, cardinalidades e invariantes de negócio. O nome técnico (inglês, `snake_case`) aparece aqui só para amarrar o vocabulário ao código (`idioma_codigo: en`) e ao [`der.md`](der.md), onde estão colunas, tipos, constraints e índices.
>
> **Isto não é migration.** Não há DDL executável nem arquivo `.sql` neste documento — e não deve haver. A migration nasce com o `ape-pair`, com código na mão, lendo o `der.md`. Aqui se decide **quais entidades existem, o que significam e quais invariantes o banco precisa garantir**. (O mecanismo das duas invariantes de horário foi **executado uma vez**, em container descartável de PostgreSQL 17.12, sem deixar arquivo no repositório: resultado em §5.7 do [`der.md`](der.md).)

**Rastreabilidade:** cada entidade tem HU e/ou decisão de blueprint por trás. Nada foi acrescentado "por bom senso".

**ADRs:** `docs/adr/` está completo — **0001 a 0013, todos aceitos em 2026-12-08**. Os que governam este modelo: **ADR-0004** (PostgreSQL), **ADR-0005** (as duas `EXCLUDE`), **ADR-0006** (disponibilidade), **ADR-0007** (Identity: BCrypt + JWT curto + refresh rotativo guardado como hash, admin por seed), **ADR-0009** (notificações no banco + worker, sem broker), **ADR-0011** (Testcontainers) e **ADR-0012** (compose de infraestrutura: Postgres 17 + Mailpit; `btree_gist` vem por migration, não por script de init).

---

## Rastreabilidade: contexto × entidades × HUs

| Contexto | Entidades (nome ubíquo) | HUs que as geram |
|---|---|---|
| 1 · Identidade e perfis | Conta de Acesso, Paciente, Profissional, Administrador, Especialidade, Credenciamento do Profissional, Especialidade do Profissional, Local de Atendimento, Envio de Credenciamento, Análise de Credenciamento, Token de Atualização de Acesso, Token de Redefinição de Senha | HU-002, HU-003, HU-004, HU-005, HU-006 |
| 2 · Agenda | Configuração de Disponibilidade, Grade Semanal, Exceção de Disponibilidade, Consulta, Vínculo de Atendimento | HU-007, HU-008, HU-009, HU-010 |
| 3 · Prontuário | Registro de Atendimento, Pedido de Exames | HU-012, HU-013, HU-014, HU-015 |
| 4 · Comunicações | Notificação | HU-011 (e HU-005, aviso de rejeição) |

**HU-001 (landing page)** não gera entidade: conteúdo do cliente (ADR-0001).

**Total: 20 entidades** (12 + 5 + 2 + 1). No contexto 3, **Prontuário não é entidade persistida** — é leitura sobre Registro de Atendimento e Pedido de Exames do mesmo paciente (ADR-0004).

---

## 1 · Identidade e perfis

### 1.1 Contas, papéis e credenciais

```mermaid
erDiagram
  ACCOUNT ||--o| PATIENT : "papel paciente"
  ACCOUNT ||--o| PROFESSIONAL : "papel profissional"
  ACCOUNT ||--o| ADMIN : "papel administrador"
  ACCOUNT ||--o{ REFRESH_TOKEN : "mantem sessoes vivas"
  ACCOUNT ||--o{ PASSWORD_RESET_TOKEN : "recupera acesso"
```

- Uma **Conta de Acesso** existe no máximo sob um papel (HU-002 e HU-003 pedem a escolha entre paciente e profissional no cadastro; o administrador vem de seed). A relação 1:0..1 com cada tabela de papel **é** a garantia de que a mesma conta não é duas coisas.
- O e-mail é único **entre todos os papéis** — é por isso que existe uma conta só, e não três tabelas paralelas com e-mail próprio (HU-002 AC2 e HU-003 AC3 falam da mesma conta, sem distinguir papel).

### 1.2 Catálogo, credenciamento e perfil público

```mermaid
erDiagram
  PROFESSIONAL ||--|| PROFESSIONAL_CREDENTIALING : "credenciamento"
  PROFESSIONAL ||--o| PROFESSIONAL_LOCATION : "local unico de atendimento"
  PROFESSIONAL ||--o{ PROFESSIONAL_SPECIALTY : "atende"
  SPECIALTY ||--o{ PROFESSIONAL_SPECIALTY : "no catalogo"
  PROFESSIONAL ||--o{ CREDENTIALING_SUBMISSION : "envia para analise"
  PROFESSIONAL ||--o{ CREDENTIALING_REVIEW : "recebe decisao"
  ADMIN ||--o{ CREDENTIALING_REVIEW : "analisa cadastro"
```

- **Especialidade** vem do catálogo fixo do produto (AGENTS.md, HU-006); o profissional se relaciona com ela em muitos-para-muitos (HU-003 declara no cadastro, HU-004 mantém no perfil — os dados são os mesmos, uma única vez).
- **Local de Atendimento** é um por profissional (AGENTS.md, HU-004): a cardinalidade 1:0..1 é a forma do produto, e a unicidade fica declarada no banco (ver `der.md`).
- **Credenciamento** é a identidade que carrega o status pendente / aprovado / rejeitado (HU-003, HU-005). **Envio de Credenciamento** e **Análise de Credenciamento** são o histórico de reenvios e de quem analisou (plano de execução de HU-005 e ADR-0004).
- O **perfil publicado** não é entidade nova: é o resultado de credenciamento aprovado + local cadastrado + pelo menos uma especialidade (HU-004 AC1/AC3, HU-005 AC2). Publicar não ganha flag própria para não criar uma segunda verdade.

---

## 2 · Agenda

```mermaid
erDiagram
  PROFESSIONAL ||--o| AVAILABILITY_SETTINGS : "define duracao do atendimento"
  PROFESSIONAL ||--o{ WEEKLY_SCHEDULE : "publica grade semanal"
  PROFESSIONAL ||--o{ AVAILABILITY_EXCEPTION : "bloqueia dia ou horario"
  PATIENT ||--o{ APPOINTMENT : "agenda"
  PROFESSIONAL ||--o{ APPOINTMENT : "atende"
  PATIENT ||--o{ CARE_LINK : "compartilha cuidado"
  PROFESSIONAL ||--o{ CARE_LINK : "compartilha cuidado"
  CARE_LINK }o--o{ APPOINTMENT : "agrupa consultas"
```

- **Grade Semanal**, **Configuração de Disponibilidade** (duração do atendimento) e **Exceção de Disponibilidade** descrevem a intenção do profissional (HU-007). Os **horários livres não são entidade**: são calculados na leitura (ADR-0006) — não existe tabela de slots.
- **Consulta** é a linha que ocupa o tempo. É sobre ela que incidem as duas invariantes de não-conflito: por profissional **e** por paciente (HU-008 AC1/AC2/AC3, ADR-0005).
- **Vínculo de Atendimento** nasce no agendamento (HU-008 AC6), é **permanente** e sobrevive ao cancelamento (HU-013 AC2). É a base de permissão do prontuário (HU-012 AC4, HU-013 AC1/AC3, HU-014 AC1/AC3).

---

## 3 · Prontuário

```mermaid
erDiagram
  PATIENT ||--o{ CLINICAL_NOTE : "tem em seu prontuario"
  PROFESSIONAL ||--o{ CLINICAL_NOTE : "autoria do registro"
  APPOINTMENT |o--o| CLINICAL_NOTE : "gera registro"
  PATIENT ||--o{ EXAM_REQUEST : "recebe pedido"
  PROFESSIONAL ||--o{ EXAM_REQUEST : "autoria do pedido"
  APPOINTMENT |o--o{ EXAM_REQUEST : "origem opcional"
  CARE_LINK }o--o{ CLINICAL_NOTE : "autoriza acesso"
  CARE_LINK }o--o{ EXAM_REQUEST : "autoriza acesso"
```

- **Prontuário** é a **leitura agregada** dos registros e pedidos do paciente, em ordem cronológica, com autor identificado (HU-013 AC1, HU-015 AC2). Não há tabela de prontuário, nem cópia por perfil (ADR-0004).
- **Registro de Atendimento** só existe para consulta marcada como realizada (HU-012 AC2) e sua **versão atual** é o que os profissionais com vínculo veem — histórico de versões está fora de escopo da HU-012 (ver § "entidades que não existem").
- **Pedido de Exames** é texto livre de exames e instruções (HU-014), sem catálogo de exames e sem resultado de exame.
- A aresta `Vínculo de Atendimento → registro/pedido` representa a **regra de acesso**, não um vínculo físico obrigatório: quem decide "este profissional pode ver?" é o vínculo do paciente com o autor (pertence a Scheduling, lido por contrato pelo Clinical — ADR-0001/R6).

---

## 4 · Comunicações

```mermaid
erDiagram
  ACCOUNT ||--o{ NOTIFICATION : "recebe"
  APPOINTMENT ||--o{ NOTIFICATION : "gera"
  PROFESSIONAL ||--o{ NOTIFICATION : "gera sem consulta"
```

- **Notificação** é uma mensagem para **um destinatário**, em **um canal** (central da plataforma ou e-mail), com evento (confirmação, lembrete, cancelamento), status lida/não-lida e status de envio com retentativa (HU-011, ADR-0009).
- `gera sem consulta` cobre a rejeição de credenciamento comunicada ao profissional (HU-005 AC3; ADR-0001 lista "comunicação da rejeição" no módulo Notifications).

---

## Tabela de entidades

Legenda: **HU/decisão** = de onde a entidade nasce. A invariante que o banco **declara** está marcada com ✱ (detalhe no `der.md`).

### Contexto 1 · Identidade e perfis

| # | Entidade (ubíquo pt-BR) | Tabela | Responsabilidade | Invariantes de negócio | HU / decisão |
|---|---|---|---|---|---|
| 1 | Conta de Acesso | `users` | Raiz de autenticação comum aos três papéis: e-mail, nome, credencial. | E-mail único entre todos os papéis ✱; credencial em hash, nunca em claro ✱; sem confirmação de e-mail no cadastro (HU-002 AC1). | HU-002, HU-003, ADR-0007 |
| 2 | Paciente | `patients` | Papel "paciente": dá tipo e identidade de negócio a quem agenda e a quem pertence o prontuário. | Uma linha por conta ✱; é o **titular** dos dados clínicos (HU-015 AC3). | HU-002, HU-008, HU-013, HU-015 |
| 3 | Profissional | `professionals` | Papel "profissional": âncora de agenda, perfil e prontuário; carrega o fuso local. | Uma linha por conta ✱; fuso IANA próprio, default `America/Sao_Paulo` ✱ (grade interpretada nesse fuso, datas absolutas em UTC). | HU-003, HU-004, ADR-0006 (D9) |
| 4 | Administrador do VIVORA | `admins` | Papel "administrador": valida cadastros de profissionais. | Uma linha por conta ✱; só conta de administrador analisa credenciamento ✱ (HU-005 AC6); conta vem de seed por variável de ambiente, sem HU de gestão. | HU-005, decisão D7 |
| 5 | Especialidade | `specialties` | Catálogo fixo de especialidades definido pelo produto; referência de leitura. | Catálogo fixo, sem escrita do usuário; código único ✱; FKs do profissional apontam para ele ✱ (HU-003 AC2). | HU-003, HU-004, HU-006 |
| 6 | Credenciamento do Profissional | `professional_credentialing` | O que o administrador valida: registro no conselho + status do cadastro. | Um credenciamento por profissional ✱; status ∈ {pendente, aprovado, rejeitado} ✱ (HU-003 AC1); registro no conselho + especialidade obrigatórios para concluir o cadastro (HU-003 AC2); **publicar na busca exige aprovado** (HU-004/HU-005/HU-006). | HU-003, HU-004, HU-005, HU-006 |
| 7 | Especialidade do Profissional | `professional_specialties` | Relação muitos-para-muitos entre profissional e catálogo. | Par único ✱; pelo menos uma especialidade para o perfil aparecer na busca (HU-003 AC2, HU-004 AC3); edição imediata, sem nova validação (HU-004 AC4). | HU-003, HU-004, HU-006 |
| 8 | Local de Atendimento | `professional_locations` | O único local presencial do profissional, com cidade/região para o refinamento da busca. | **No máximo um** por profissional ✱ (AGENTS.md, HU-004); sem local, o perfil não aparece na busca (HU-004 AC3); cidade/região é o eixo do refinamento (HU-006 AC2). | HU-004, HU-006 |
| 9 | Envio de Credenciamento | `credentialing_submissions` | Registro de que o profissional submeteu (ou reenviou) o cadastro para análise. | Um envio por ato de submissão; reenvio de cadastro rejeitado o devolve para pendente (HU-005 AC4). | HU-005 (histórico de reenvios) |
| 10 | Análise de Credenciamento | `credentialing_reviews` | A decisão do administrador: aprovar ou rejeitar, com motivo e autor. | Rejeição **exige motivo** (HU-005 AC3); quem analisou fica registrado (sugestão de auditoria da HU-005); linha de histórico, nunca editada. | HU-005 |
| 11 | Token de Atualização de Acesso | `refresh_tokens` | Sessão: token de atualização **rotativo**, guardado como hash. | Guardar só o hash ✱; token rotativo substitui o anterior (revogação em cascata); expiração e revogação registradas; violação de reuso revoke a família. | ADR-0007 |
| 12 | Token de Redefinição de Senha | `password_reset_tokens` | Recuperação de acesso: link para definir nova senha. | **Uso único** ✱ (marcado como consumido); expiração; guardar só o hash; solicitar por e-mail inexistente não revela a existência da conta. | HU-002 AC5, HU-003 AC5, ADR-0007 |

### Contexto 2 · Agenda

| # | Entidade (ubíquo pt-BR) | Tabela | Responsabilidade | Invariantes de negócio | HU / decisão |
|---|---|---|---|---|---|
| 13 | Configuração de Disponibilidade | `availability_settings` | Parâmetros do profissional: **duração do atendimento** que recorta a grade em horários livres. | Uma configuração por profissional ✱; duração > 0 ✱ e deve caber na menor faixa da grade (regra de domínio, ADR-0006 item 8); a duração vigente no agendamento é **congelada** na consulta (ADR-0006 item 2). | HU-007 AC1, ADR-0006 |
| 14 | Grade Semanal | `weekly_schedules` | O padrão recorrente: dia da semana + faixa de horário (manhã e tarde = duas linhas no mesmo dia). | Faixa com fim depois do início ✱; dia da semana dentro do domínio ✱; faixas do mesmo dia não se sobrepõem (regra de domínio, ADR-0006 item 8); editar a grade **não** toca consultas existentes (HU-007 AC5). | HU-007, ADR-0006 |
| 15 | Exceção de Disponibilidade | `availability_exceptions` | Folga, feriado ou bloqueio pontual sobre datas concretas, com início e fim. | Intervalo não vazio ✱; exceção **não cancela** consulta: bloqueio que colide com consulta existente é recusado com aviso (HU-007 AC3, ADR-0006); remover a exceção reabre horários (HU-007 AC4); feriado não é automático. | HU-007, ADR-0006 |
| 16 | Consulta | `appointments` | O atendimento marcado: paciente, profissional, intervalo e status. Ciclo agendada → realizada \| cancelada. | Não sobreposição **por profissional** ✱ e **por paciente** ✱ (HU-008 AC2/AC3, ADR-0005); consulta cancelada **libera o horário** (HU-009 AC2, HU-010 AC1) — a linha sai da garantia deixando de participar do intervalo protegido; cancelar ou remarcar consulta passada é bloqueado (HU-010 AC4); autor e data do cancelamento registrados (sugestão HU-010). | HU-008, HU-009, HU-010, ADR-0005 |
| 17 | Vínculo de Atendimento | `care_links` | Vínculo paciente ↔ profissional que autoriza o prontuário. | Par único ✱; nasce no primeiro agendamento (HU-008 AC6); **permanente** — sobrevive ao cancelamento (HU-013 AC2); sem vínculo, todo acesso clínico é negado (HU-012 AC4, HU-013 AC3, HU-014 AC3). | HU-008, HU-013, ADR-0001 (R6) |

### Contexto 3 · Prontuário

| # | Entidade (ubíquo pt-BR) | Tabela | Responsabilidade | Invariantes de negócio | HU / decisão |
|---|---|---|---|---|---|
| 18 | Registro de Atendimento | `clinical_notes` | Conteúdo clínico de texto livre do que foi avaliado, combinado e conduzido; **versão atual** apenas. | Exige consulta **realizada** (HU-012 AC2); autor é profissional com vínculo; conteúdo visível a todos com vínculo (HU-012 AC3); identificação de autor e consulta na leitura (HU-012 AC5); dado clínico nunca vai para log (Premissa VI). | HU-012, HU-013, HU-015 |
| 19 | Pedido de Exames | `exam_requests` | Pedido de texto livre (exames e instruções) para um paciente atendido. | Autor precisa de vínculo com o paciente (HU-014 AC1/AC3); entra no prontuário com autor e data, na sequência cronológica dos registros (HU-014 AC4); sem catálogo de exames, sem resultado de exame. | HU-014, HU-013, HU-015 |

### Contexto 4 · Comunicações

| # | Entidade (ubíquo pt-BR) | Tabela | Responsabilidade | Invariantes de negócio | HU / decisão |
|---|---|---|---|---|---|
| 20 | Notificação | `notifications` | Central de notificações persistida + fila de envio de e-mail: evento, destinatário, canal, leitura, envio e retentativa. | Um envio por evento-consulta-destinatário-canal ✱ (idempotência do worker); lembrete calculado 24h antes do instante **UTC** da consulta e **re-marcado** na remarcação (HU-011 AC2, sugestão da HU); e-mail com retentativa, central como canal garantido (sugestão HU-011); sem SMS, push ou preferências de opt-out. | HU-011, ADR-0009 |

---

## Entidades que **não** existem — e por quê

| Candidato óbvio | Por que não existe | Fonte |
|---|---|---|
| **Prontuário** (tabela) | É leitura agregada sobre `clinical_notes` + `exam_requests` do paciente; uma tabela própria duplicaria dado clínico e criaria segunda verdade | ADR-0004, HU-013, HU-015 |
| **Slot / horário materializado** | Horários livres são calculados na leitura sobre o horizonte; slot materializado explodiria e duplicaria "livre/ocupado", competindo com a constraint do ADR-0005 | ADR-0006 |
| **Pagamento / consulta paga** | Fora do escopo inicial do produto — tratado como evolução futura | AGENTS.md, backlog, HU-008 |
| **Versão de registro clínico** (histórico de edições) | HU-012 coloca "histórico de versões ou auditoria de alterações" fora de escopo; vale só a versão atual | HU-012 |
| **Resultado de exame** | Nenhum fluxo recebe resultado; HU-014 deixa explícito | HU-014 |
| **Documento comprobatório** do credenciamento | A validação considera apenas os dados declarados no cadastro | HU-003, HU-005 |
| **Mensagem / chat** entre paciente e profissional | Comunicação livre não é escopo; só os eventos de agendamento | HU-011 |
| **Second local de atendimento / sala** | Produto fixa um único local por profissional | AGENTS.md, HU-004, HU-007 |
| **Papel / permissão** (tabela de roles) | O papel é o que a tabela-âncora declara; tabela de roles não tem HU e é fixa por produto (três papéis) | HU-002, HU-003, HU-005 |
| **Auditoria de acesso ao prontuário** | Não há HU ainda; sugerida em HU-012/HU-013 como exigência LGPD. Vira **pendência P5** no `der.md`, não tabela antecipada | HU-012, HU-013 |
| **Reserva temporária de horário** | Sugestão da HU-008; a garantia real é a constraint. Sem decisão de produto, sem tabela | HU-008, ADR-0005 |

---

## Máquina de estados da Consulta (para amarrar as invariantes)

```mermaid
stateDiagram-v2
  direction LR
  [*] --> Agendada
  Agendada : ocupa horario e participa das constraints de nao-sobreposicao
  Realizada : libera o registro de atendimento no prontuario
  Cancelada : libera o horario e mantem o vinculo de atendimento
  Agendada --> Realizada : profissional marca como realizada HU-009
  Agendada --> Cancelada : paciente ou profissional cancela HU-009 e HU-010
  Agendada --> Agendada : remarcacao troca o intervalo em uma transacao HU-010
  Realizada --> [*]
  Cancelada --> [*]
```

- Só **agendada** ocupa horário (as duas constraints de exclusão, ADR-0005). `realizada` e `cancelada` participam do histórico, não do tempo.
- Remarcação **não** cria estado intermediário: o mesmo identificador da consulta troca de intervalo numa única transação (HU-010 AC2).
- `realizada` é o gatilho que libera o registro de atendimento (HU-009 AC4 → HU-012 AC1).

---

## Como ler os diagramas

- Rótulos de aresta sem acento: o parser do Mermaid no `erDiagram` trata entidade, tipo e atributo como identificadores ASCII, e o portão `validate_mermaid.py` reprova bloco quebrado. O nome de negócio correto (com acento) está nas tabelas acima e no glossário (`docs/negocio/glossario.md`, jurisdição `ape-docs`).
- Cardinalidades usadas são as oficiais do `erDiagram` do Mermaid: `||` exatamente um, `|o` e `o|` zero ou um, `o{` e `}o` zero ou mais, `|{` e `}|` um ou mais. Nenhum símbolo foi inventado.
- Nomes de entidade aqui são os **conceitos**; a tabela física correspondente está na coluna `Tabela` e o detalhe de colunas/tipos/constraints está em [`der.md`](der.md).

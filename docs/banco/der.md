# Modelo de dados lógico (DER) — VIVORA

**Atualizado:** 2026-12-10 (delta HU-002 em produção: §1.9, §1.10 e §4.1 — evento `password_recovery` e coluna `payload`; **delta HU-003 materializado:** §1.2 `professionals`, §1.3 `specialties` com o seed inicial do catálogo, §1.4 `professional_credentialing`, §1.5 `professional_specialties` e §1.7 `credentialing_submissions` criados pela migration `ProfissionaisECatalogo`, com os CHECKs nomeados e o seed de 12 especialidades aprovadas pelo produto; **delta HU-004 materializado:** §1.6 `professional_locations` criado pela migration `PerfilPublicoDoProfissional` (UNIQUE por profissional, CHECK `ck_professional_locations_city_not_blank` e índice `ix_professional_locations_city`) — a publicação segue derivada por política na aplicação, consumida pela visão pública do perfil, até a busca da HU-006; **delta HU-006 materializado:** migration `BuscaDeProfissionais` — índice parcial `ix_professional_credentialing_approved`, extensão `unaccent`, configuração de texto `vivora_busca_pt` e índice GIN `ix_professional_locations_city_fts` (ADR-0015) sustentando o refinamento por localidade da busca; **delta HU-008 materializado:** §2.4 `appointments` e §2.5 `care_links` criados pela migration `AgendarConsulta` — coluna gerada `active_range`, as duas `EXCLUDE` do §5 e os CHECKs nomeados em SQL explícito na migration) · **Fonte:** migrations aplicadas · **Engine:** PostgreSQL 17 (ADR-0004) · **Acessado por:** EF Core / Npgsql (ADR-0002)

> **Escopo:** o **lógico** — tabelas, colunas, tipos Postgres, PK/FK, `UNIQUE`, índices e as **constraints de integridade** que declaram as invariantes do produto. É o contrato que a migration vai materializar.
>
> **Isto não é migration e não é DDL executável.** Os blocos `sql` abaixo são **ilustrativos**: existem para fixar a forma exata da constraint de não-conflito e da transação de remarcação. **Nenhum arquivo `.sql` deve ser criado** — a migration nasce com o `ape-pair` (EF Core, versionada, uma mudança coesa por migration), e o conteúdo abaixo é a especificação que ela segue.
>
> Conceitos, cardinalidades e invariantes de negócio: [`mer.md`](mer.md).

**Convenções**: tabelas e colunas em `snake_case` inglês (`idioma_codigo: en`), tabela no plural, PK `id`, FK `<tabela_singular>_id`. Nomes: PK `pk_<tabela>` · FK `fk_<tabela>_<referência>` · único `ux_<tabela>_<colunas>` · índice `ix_<tabela>_<colunas>` · check `ck_<tabela>_<regra>` · exclusão `ex_<tabela>_<regra>`.

**Regra transversal:** nenhuma tabela tem coluna de exclusão lógica (`is_deleted`). O produto não exclui nada: cancela (status), revoga (token), desativa (catálogo). Nenhum `DELETE` em cascata: toda FK é `ON DELETE RESTRICT`, inclusive as clínicas — o destino de dado clínico em exclusão de conta é a **pendência P6** (LGPD), não um cascade silencioso.

---

## Chave primária: `uuid` (v7), não `bigint`

Escolha registrada e justificada (exigida pelo enunciado da modelagem):

| Critério | `uuid` v7 — **adotado** | `bigint GENERATED ALWAYS AS IDENTITY` |
|---|---|---|
| Identificador aparece na API (`/appointments/{id}`, prontuário, notificação) | Não enumerável: não revela volume de contas nem permite varredura de IDs de dado clínico — defesa a mais para LGPD sem regra nova | Sequencial: expõe volume e convida a IDOR (`/clinical-notes/17`) |
| Ordenação e localidade de índice | **v7** (versionado no tempo) é ordenado: inserção quase sequencial, sem a fragmentação do `uuid` v4 aleatório | Ótima, mas já é o que o v7 entrega na prática |
| Geração antes do `INSERT` | O agregado pode nascer com id conhecido — útil na **remarcação em uma transação** (HU-010) e ao gravar notificação apontando para a consulta criada | Exige round-trip/`RETURNING` |
| Custo de índice | 16 bytes por coluna; custo aceito nas tabelas quentes (`appointments`, `notifications`) | 8 bytes — a única vantagem real |

Consequências: `uuid` entra em **todas** as PKs e FKs; as FKs quentes têm índice próprio (o Postgres **não** cria índice de FK automaticamente). Se uma tabela futura for estritamente interna e de alto volume (logs, filas), `bigint` é aceitável **com justificativa registrada** — não por padrão.

**Quem gera o `uuid` (verificado contra o PostgreSQL 17.12):** `DEFAULT` do banco é **`gen_random_uuid()`** — nativo desde o Postgres 13. **`uuidv7()` NÃO existe no 17**: é recurso do **PostgreSQL 18** (confirmado por teste: `ERROR: function uuidv7() does not exist`). A ordenação temporal do v7 vem da **aplicação**, com `Guid.CreateVersion7()` (.NET 9+, disponível no .NET 10 do ADR-0002): o id nasce no agregado antes do `INSERT`, o banco tem `gen_random_uuid()` só como rede de segurança para *seed* e migration. Se preferirem não gerar no cliente, a alternativa honesta é v4 puro — aceita a fragmentação de índice, sem perda de integridade.

Efeito colateral honesto do v7: quem vê o identificador sabe o **instante de criação** do registro. Aqui é aceitável (o id não revela conteúdo clínico e o volume não fica exposto como com `bigint`); seria razão para repensar o v7 em identificador de algo sensível.

**Datas:** `timestamptz` em todo lugar, valores absolutos em UTC (ADR-0006, D9). A única exceção tipada é a **grade semanal**, que usa `time` deliberadamente — é relógio local do profissional, convertido ao fuso IANA dele na expansão (ver §2.2). Nunca `timestamp` sem fuso.

**Enum de domínio:** coluna `text` + `CHECK` com o conjunto de valores — nunca `ENUM` nativo do Postgres (alteração dolorosa). Os valores são em inglês; o nome ubíquo pt-BR está em [`mer.md`](mer.md) e no glossário.

---

## Dono da escrita por tabela (ADR-0001/R7 — um agregado, um dono)

| Tabela | Módulo (único escriba) | HUs |
|---|---|---|
| `users`, `patients`, `professionals`, `admins`, `refresh_tokens`, `password_reset_tokens` | **Identity** | HU-002, HU-003, HU-005 (papel) |
| `specialties` | **Catalog** | HU-003, HU-004, HU-006 (seed do produto, sem escrita de usuário) |
| `professional_credentialing`, `professional_specialties`, `professional_locations`, `credentialing_submissions`, `credentialing_reviews` | **Profiles** | HU-003, HU-004, HU-005, HU-006 |
| `availability_settings`, `weekly_schedules`, `availability_exceptions` | **Availability** | HU-007 |
| `appointments`, `care_links` | **Scheduling** | HU-008, HU-009, HU-010 |
| `clinical_notes`, `exam_requests` | **Clinical** | HU-012, HU-013, HU-014, HU-015 |
| `notifications` | **Notifications** | HU-002 (e-mail de recuperação), HU-005 (rejeição), HU-011 (agendamento) |

**Decisão de modelagem que a arquitetura precisa confirmar (P0):** o cadastro (HU-003) cria linhas em tabelas de **dois** módulos — `professionals` (Identity) e `professional_credentialing` / `professional_specialties` (Profiles). Isso só funciona como **um caso de uso do Profiles chamando um contrato de Identity na mesma transação** (ADR-0001/R1). A alternativa seria fundir as duas tabelas numa só, o que daria a duas módulos direito de escrita sobre a mesma tabela e violaria R7.

---

## 1 · Identidade e perfis

```mermaid
erDiagram
  USERS {
    uuid id PK "v7 gerado na aplicacao"
    text email UK "unico entre todos os papeis"
    text password_hash "BCrypt, nunca em claro"
  }
  PATIENTS {
    uuid id PK "PK compartilhado com users"
  }
  PROFESSIONALS {
    uuid id PK "PK compartilhado com users"
    text timezone "IANA, default America"
  }
  ADMINS {
    uuid id PK "PK compartilhado com users"
  }
  PROFESSIONAL_CREDENTIALING {
    uuid professional_id PK "1 para 1 por construcao"
    text credentialing_status "pending approved rejected"
  }
  PROFESSIONAL_LOCATIONS {
    uuid id PK
    uuid professional_id UK "local unico por profissional"
    text city "eixo do refinamento da busca"
  }
  PROFESSIONAL_SPECIALTIES {
    uuid professional_id PK "parte da PK composta"
    uuid specialty_id PK "parte da PK composta"
  }
  SPECIALTIES {
    uuid id PK
    text code UK "catalogo fixo"
  }
  CREDENTIALING_REVIEWS {
    uuid id PK
    uuid professional_id FK
    uuid reviewer_admin_id FK "so admin analisa"
    text decision "approved rejected"
  }
  CREDENTIALING_SUBMISSIONS {
    uuid id PK
    uuid professional_id FK
    timestamptz submitted_at "reenvios"
  }
  REFRESH_TOKENS {
    uuid id PK
    uuid user_id FK
    text token_hash UK "so o hash"
  }
  PASSWORD_RESET_TOKENS {
    uuid id PK
    uuid user_id FK
    text token_hash UK "uso unico"
  }
  USERS ||--o| PATIENTS : "papel paciente"
  USERS ||--o| PROFESSIONALS : "papel profissional"
  USERS ||--o| ADMINS : "papel administrador"
  USERS ||--o{ REFRESH_TOKENS : "sessoes"
  USERS ||--o{ PASSWORD_RESET_TOKENS : "recuperacao"
  PROFESSIONALS ||--|| PROFESSIONAL_CREDENTIALING : "credenciamento"
  PROFESSIONALS ||--o| PROFESSIONAL_LOCATIONS : "local unico"
  PROFESSIONALS ||--o{ PROFESSIONAL_SPECIALTIES : "atende"
  SPECIALTIES ||--o{ PROFESSIONAL_SPECIALTIES : "catalogo"
  PROFESSIONALS ||--o{ CREDENTIALING_SUBMISSIONS : "reenvia"
  PROFESSIONALS ||--o{ CREDENTIALING_REVIEWS : "recebe decisao"
  ADMINS ||--o{ CREDENTIALING_REVIEWS : "analisa"
```

### 1.1 `users` — Conta de Acesso

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `email` | `text` | não | `UNIQUE` `ux_users_email` | HU-002 AC2, HU-003 AC3. Aplicação normaliza em minúsculo antes de gravar; a unicidade é do banco, não da checagem prévia |
| `password_hash` | `text` | não | `ck_users_password_hash_length` (`length >= 60`) | BCrypt (ADR-0007). Nunca em claro, nunca em log (Premissa VI) |
| `full_name` | `text` | não | `ck_users_full_name_not_blank` | Nome de exibição dos três papéis (HU-002 AC1, HU-005 AC1) |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | |

**Não existe coluna `role`** (decisão M4): o papel é declarado por qual tabela-âncora tem a linha — uma única verdade, sem coluna que possa divergir dela e sem gatilho para sincronizar. Consequência útil: `users` é a **raiz compartilhada** que torna o e-mail único entre paciente, profissional e administrador.

### 1.2 `patients` · `professionals` · `admins` — tabelas-âncora de papel

| Tabela | Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|---|
| `patients` | `id` | `uuid` | não | `PK` **e** `FK → users(id)` `ON DELETE RESTRICT` | 1:1 por construção (a PK é a FK) |
| | `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `professionals` | `id` | `uuid` | não | `PK` **e** `FK → users(id)` `RESTRICT` | idem |
| | `timezone` | `text` | não | `DEFAULT 'America/Sao_Paulo'` | IANA (ADR-0006 item 6, D9). Validada na aplicação — o Postgres não valida nomes de fuso |
| | `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `admins` | `id` | `uuid` | não | `PK` **e** `FK → users(id)` `RESTRICT` | Conta criada por *seed* via variável de ambiente (D7); sem HU de gestão de admins |
| | `created_at` | `timestamptz` | não | `DEFAULT now()` | |

Por que existem se são finas: para **tipar as FKs do domínio**. `appointments.patient_id → patients(id)` garante no banco que uma consulta nunca aponta para um administrador; se a âncora não existisse, a FK apontaria para `users` e o papel seria checagem de aplicação. É integridade declarada, não burocracia.

### 1.3 `specialties` — Catálogo de Especialidades

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `code` | `text` | não | `UNIQUE` `ux_specialties_code` | Código estável do catálogo fixo; é a chave do *seed* e sobrevive a renomeação do nome |
| `name` | `text` | não | | Nome exibido (HU-006) |
| `active` | `boolean` | não | `DEFAULT true` | Desativar preserva o histórico de quem já declarou a especialidade; sem `DELETE` de catálogo |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |

### 1.4 `professional_credentialing` — Credenciamento do Profissional

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `professional_id` | `uuid` | não | `PK`, `FK → professionals(id)` `RESTRICT` | 1:1 por construção: um credenciamento por profissional |
| `council_name` | `text` | não | `ck_professional_credentialing_council_not_blank` | Registro no conselho (HU-003 AC1) |
| `council_registration` | `text` | não | idem, não em branco | HU-003 AC2 exige presença; **formato não validado** (sugestão da HU) |
| `credentialing_status` | `text` | não | `DEFAULT 'pending'`, `ck_professional_credentialing_status` ∈ (`pending`, `approved`, `rejected`) | HU-003 AC1, HU-005. `pending` já permite usar a plataforma; só a publicação na busca fica bloqueada (HU-003 AC4, HU-005 AC5) |
| `submitted_at` | `timestamptz` | não | `DEFAULT now()` | Início do ciclo de análise vigente; reenvio atualiza (HU-005 AC4) |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | |

**Não declarado:** `UNIQUE (council_name, council_registration)`. A HU-003 deixa em aberto se o mesmo registro pode aparecer em mais de uma conta — é a **pendência P2**. A constraint está pronta para entrar numa migration nova assim que o produto decidir; **não** entra agora porque quebraria cadastro legítimo se a resposta for "pode".

O **motivo da rejeição não mora aqui**: mora em `credentialing_reviews.reason` (HU-005 AC3). Manter uma cópia "da última rejeição" aqui seria regra duplicada (Premissa II).

### 1.5 `professional_specialties` — Especialidade do Profissional

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT` | PK composta `(professional_id, specialty_id)` |
| `specialty_id` | `uuid` | não | `FK → specialties(id)` `RESTRICT` | só existe catálogo fixo (HU-003 AC2) |

`UNIQUE (specialty_id, professional_id)` `ux_professional_specialties_specialty` — a PK cobre o caminho "profissional → especialidades"; este índice cobre o caminho inverso, que é a **busca da HU-006 AC1/AC3**. O mesmo conjunto de linhas serve ao cadastro (HU-003) e ao perfil (HU-004): uma única vez, sem duplicar entre "cadastro" e "perfil".

### 1.6 `professional_locations` — Local de Atendimento

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, **`UNIQUE`** `ux_professional_locations_professional` | **É assim que "um único local de atendimento por profissional" (AGENTS.md, HU-004 AC1) fica declarado no banco.** Uma segunda linha é recusada |
| `address` | `text` | sim | | Endereço de exibição no perfil público (HU-004 AC2); não é eixo de busca |
| `city` | `text` | não | `ck_professional_locations_city_not_blank` | Eixo do refinamento (HU-006 AC2), casado por token via full-text search com acento dobrado (ADR-0015). Texto livre — ver **pendência P1** |
| `region` | `text` | sim | | "cidade/região" da HU-006 AC2; refinamento opcional |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Edição vale imediatamente, sem nova validação (HU-004 AC4) |

### 1.7 `credentialing_submissions` — Envio de Credenciamento (reenvios)

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT` | `ix_credentialing_submissions_professional (professional_id, submitted_at DESC)` |
| `submitted_at` | `timestamptz` | não | `DEFAULT now()`, `UNIQUE (professional_id, submitted_at)` `ux_credentialing_submissions_once` | Um envio por ato |

Linha de histórico *append-only*: é o "histórico de reenvios" pedido pelo plano de execução de HU-005 e a resposta objetiva a "quantas vezes este cadastro já foi reenviado". Se o produto dispensar a auditoria, esta é a **primeira tabela a cair** (ver P9).

### 1.8 `credentialing_reviews` — Análise de Credenciamento

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT` | `ix_credentialing_reviews_professional (professional_id, decided_at DESC)` |
| `reviewer_admin_id` | `uuid` | não | `FK → admins(id)` `RESTRICT` | **Declarativo:** só conta de administrador consegue registrar uma análise (HU-005 AC6), além da autorização no endpoint |
| `decision` | `text` | não | `ck_credentialing_reviews_decision` ∈ (`approved`, `rejected`) | |
| `reason` | `text` | sim | `ck_credentialing_reviews_rejection_reason` — `decision = 'approved' OR reason IS NOT NULL` | **Rejeição sem motivo é recusada pelo banco** (HU-005 AC3) |
| `decided_at` | `timestamptz` | não | `DEFAULT now()` | |

`append-only`: quem analisou cada cadastro fica registrado (sugestão de auditoria da HU-005). Aprovar tem efeito de publicação porque a publicação é derivada (ver §Vistas), não porque esta tabela escreva em outro lugar.

### 1.9 `refresh_tokens` — Token de Atualização de Acesso

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `user_id` | `uuid` | não | `FK → users(id)` `RESTRICT`, `ix_refresh_tokens_user (user_id, expires_at)` | |
| `token_hash` | `text` | não | `UNIQUE` `ux_refresh_tokens_token_hash` | Só o **hash** é persistido (ADR-0007); o valor do token nunca vai para log (Premissa VI) |
| `issued_at` | `timestamptz` | não | `DEFAULT now()` | `ck_refresh_tokens_window` (`expires_at > issued_at`) |
| `expires_at` | `timestamptz` | não | | |
| `revoked_at` | `timestamptz` | sim | | Revogação explícita (logout, reuso suspeito) |
| `replaced_by_id` | `uuid` | sim | `FK → refresh_tokens(id)` `RESTRICT` | **Rotativo:** o novo token substitui o anterior; a cadeia permite revogar a família inteira quando um token revogado é reapresentado |

### 1.10 `password_reset_tokens` — Token de Redefinição de Senha

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `user_id` | `uuid` | não | `FK → users(id)` `RESTRICT`, `ix_password_reset_tokens_user (user_id)` | |
| `token_hash` | `text` | não | `UNIQUE` `ux_password_reset_tokens_token_hash` | Só o hash |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | `ck_password_reset_tokens_window` (`expires_at > created_at`) |
| `expires_at` | `timestamptz` | não | | Validade do link: **30 min** (`Auth:Jwt:PasswordResetMinutes`, default de código) — resolve a sugestão da HU-002 |
| `used_at` | `timestamptz` | sim | | **Uso único** (HU-002 AC5): ao consumir, marca-se `used_at`; token com `used_at` definido não é aceito de novo. Índice parcial `ix_password_reset_tokens_open (user_id) WHERE used_at IS NULL` |

---

## 2 · Agenda

```mermaid
erDiagram
  PROFESSIONALS {
    uuid id PK "PK compartilhado com users"
    text timezone "fuso da grade"
  }
  AVAILABILITY_SETTINGS {
    uuid professional_id PK "1 para 1"
    int appointment_duration_minutes "duracao do atendimento"
  }
  WEEKLY_SCHEDULES {
    uuid id PK
    uuid professional_id FK
    smallint weekday "1 segunda a 7 domingo"
    time start_time "hora local do fuso do profissional"
    time end_time
  }
  AVAILABILITY_EXCEPTIONS {
    uuid id PK
    uuid professional_id FK
    text exception_type "day_off holiday block"
    timestamptz starts_at "UTC"
    timestamptz ends_at "UTC"
  }
  APPOINTMENTS {
    uuid id PK
    uuid patient_id FK
    uuid professional_id FK
    timestamptz starts_at "UTC"
    timestamptz ends_at "UTC"
    text status "scheduled cancelled completed"
    tstzrange active_range "gerada, protegida por EXCLUDE"
  }
  CARE_LINKS {
    uuid id PK
    uuid patient_id FK
    uuid professional_id FK
  }
  PATIENTS {
    uuid id PK "PK compartilhado com users"
  }
  PROFESSIONALS ||--o| AVAILABILITY_SETTINGS : "duracao"
  PROFESSIONALS ||--o{ WEEKLY_SCHEDULES : "grade semanal"
  PROFESSIONALS ||--o{ AVAILABILITY_EXCEPTIONS : "excecoes"
  PATIENTS ||--o{ APPOINTMENTS : "agenda"
  PROFESSIONALS ||--o{ APPOINTMENTS : "atende"
  PATIENTS ||--o{ CARE_LINKS : "vinculo"
  PROFESSIONALS ||--o{ CARE_LINKS : "vinculo"
```

### 2.1 `availability_settings` — Configuração de Disponibilidade (duração)

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `professional_id` | `uuid` | não | `PK`, `FK → professionals(id)` `RESTRICT` | 1:1 por construção: uma configuração por profissional |
| `appointment_duration_minutes` | `int` | não | `DEFAULT 30`, `ck_availability_settings_duration` (`> 0 AND <= 480`) | Duração do atendimento que recorta a grade em horários livres (HU-007 AC1) e define o fim do intervalo da consulta (ADR-0006 item 2). Limite superior: `CHECK` físico, não regra de negócio |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | |

**Não é coluna** do banco: o **horizonte visível** (60 dias à frente) — parâmetro de configuração da aplicação (ADR-0006 item 7). Ficaria congelado por profissional se virasse coluna, e o valor ainda não é do produto.

### 2.2 `weekly_schedules` — Grade Semanal

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, `ix_weekly_schedules_professional (professional_id, weekday)` | |
| `weekday` | `smallint` | não | `ck_weekly_schedules_weekday` (`BETWEEN 1 AND 7`) | **ISO-8601: 1 = segunda … 7 = domingo.** Convenção registrada porque `0` e `1` como início de semana é fonte clássica de bug de agenda |
| `start_time` | `time` | não | `ck_weekly_schedules_range` (`end_time > start_time`) | **Relógio local**, sem fuso, deliberadamente: interpretado no `professionals.timezone` na expansão para a janela (ADR-0006 item 6). Nunca `timestamp` |
| `end_time` | `time` | não | idem acima | Múltiplas faixas no mesmo dia = múltiplas linhas (manhã e tarde, ADR-0006 item 1) |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Editar a grade não toca `appointments` (HU-007 AC5, ADR-0006 item 5) |

**Escolha registrada:** faixas sobrepostas do mesmo dia **não** têm constraint no banco — é regra de domínio que devolve `Result` (ADR-0006 item 8). Não há `EXCLUDE` pronto para isso no PG17 porque **não existe tipo de intervalo nativo sobre `time`** (os nativos são `int4range`, `int8range`, `numrange`, `tsrange`, `tstzrange`, `daterange`). O caminho, se o produto quiser a garantia declarada, é `EXCLUDE USING gist (professional_id WITH =, weekday WITH =, int4range(start_minute, end_minute) WITH &&)` sobre duas colunas `smallint` geradas a partir das horas — mesma extensão, sem tipo novo. Registrado na **pendência P7**.

### 2.3 `availability_exceptions` — Exceção de Disponibilidade

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, `ix_availability_exceptions_professional_starts (professional_id, starts_at)` | |
| `exception_type` | `text` | não | `ck_availability_exceptions_type` ∈ (`day_off`, `holiday`, `block`) | Folga, feriado, bloqueio (HU-007 AC2). Feriado **não** é automático por região |
| `starts_at` | `timestamptz` | não | `ck_availability_exceptions_range` (`ends_at > starts_at`) | Intervalo absoluto em UTC, no fuso do profissional para exibição |
| `ends_at` | `timestamptz` | não | idem acima | |
| `reason` | `text` | sim | | Texto opcional para o próprio profissional |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Remover a exceção = excluir a linha, o que reabre os horários (HU-007 AC4) — única exclusão física do schema, e é dado de intenção, não de negócio |

Exceção **não** interfere nas constraints de `appointments`: bloquear um período com consulta marcada é recusado pelo caso de uso, que lê as consultas do período pelo contrato de Scheduling (HU-007 AC3, ADR-0005/R2).

### 2.4 `appointments` — Consulta ⭐ tabela central

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `patient_id` | `uuid` | não | `FK → patients(id)` `RESTRICT` | Tipada pela âncora: nunca um administrador ou outro profissional |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT` | |
| `starts_at` | `timestamptz` | não | | Instante UTC (ADR-0006). Exibição no fuso do usuário (HU-015) |
| `ends_at` | `timestamptz` | não | `ck_appointments_range` (`ends_at > starts_at`) | |
| `duration_minutes` | `int` | não | `ck_appointments_duration` (`> 0`) | **Congelada** no agendamento a partir de `availability_settings` (ADR-0006 item 2): mudar a duração depois não reescreve o passado |
| `status` | `text` | não | `DEFAULT 'scheduled'`, `ck_appointments_status` ∈ (`scheduled`, `cancelled`, `completed`) | HU-009 AC2/AC4, HU-010 AC1 |
| `active_range` | **`tstzrange`** | sim | `GENERATED ALWAYS AS (...) STORED` | **Coluna protegida**: é o intervalo que as duas `EXCLUDE` vigiam. Vazia quando a consulta deixa de estar de pé. Ver §5 |
| `cancelled_by_user_id` | `uuid` | sim | `FK → users(id)` `RESTRICT` | Autor do cancelamento, paciente ou profissional (HU-009, HU-010; sugestão "quem cancelou") |
| `cancelled_at` | `timestamptz` | sim | `ck_appointments_cancellation_pair` — `status <> 'cancelled' OR (cancelled_by_user_id IS NOT NULL AND cancelled_at IS NOT NULL)` | Paridade de colunas, não fluxo: cancelar sem autor/data é linha inválida |
| `completed_at` | `timestamptz` | sim | `ck_appointments_completed_pair` — `status <> 'completed' OR completed_at IS NOT NULL` | `completed` é o gatilho que libera o registro clínico (HU-009 AC4 → HU-012 AC1) |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Remarcação mexe só em `starts_at`/`ends_at`/`updated_at` (HU-010 AC2) |

**Não existe coluna de slot, reserva ou "ocupado":** a única representação de ocupação é `active_range` (ADR-0005, ADR-0006).

**Não existe linha fantasma:** tentativa que perde a disputa não deixa linha (HU-008 AC2, ADR-0005) — o rollback cuida disso.

Índices:

| Índice | Atende |
|---|---|
| `ix_appointments_professional_starts (professional_id, starts_at)` | Agenda do profissional por dia/semana (HU-009 AC1); detecção de consulta existente num bloqueio pretendido (HU-007 AC3); leitura de conflito |
| `ix_appointments_patient_starts (patient_id, starts_at)` | Histórico do paciente em ordem cronológica (HU-015 AC1); leitura do conflito do próprio paciente (HU-008 AC3) |
| `ix_appointments_reminder_window (starts_at) WHERE status = 'scheduled'` | Varredura do **lembrete de 24h** (HU-011 AC2, ADR-0009): só consultas de pé entram |
| `ix_appointments_cancelled_by (cancelled_by_user_id)` | Índice de FK (o Postgres não cria sozinho) |
| os dois gist criados pelas `EXCLUDE` | Garantia de não-conflito (§5) — não são índice "extra" |

### 2.5 `care_links` — Vínculo de Atendimento

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `patient_id` | `uuid` | não | `FK → patients(id)` `RESTRICT`; **`UNIQUE (patient_id, professional_id)`** `ux_care_links_pair` | Vínculo único por par; `created_at` do primeiro agendamento é o instante em que nasceu (HU-008 AC6) |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, `ix_care_links_professional (professional_id, patient_id)` | HU-013 AC4: "lista apenas os pacientes com os quais tenho vínculo" — é este índice que serve a lista |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | |

Sem `updated_at`, sem coluna de status e sem exclusão: o vínculo é **permanente** — sobrevive ao cancelamento (HU-013 AC2) e é a base de permissão do prontuário (HU-012 AC4, HU-013 AC3, HU-014 AC3). É de Scheduling; o Clinical pergunta por contrato, nunca reescreve a regra (ADR-0001/R6).

---

## 3 · Prontuário

```mermaid
erDiagram
  CLINICAL_NOTES {
    uuid id PK
    uuid patient_id FK
    uuid professional_id FK "autor"
    uuid appointment_id UK "uma nota por consulta"
    text content "texto livre"
    timestamptz created_at "ordem cronologica"
  }
  EXAM_REQUESTS {
    uuid id PK
    uuid patient_id FK
    uuid professional_id FK "autor"
    uuid appointment_id FK "origem opcional"
    text exams_text "exames"
    text instructions_text "instrucoes"
  }
  PATIENTS {
    uuid id PK "PK compartilhado com users"
  }
  APPOINTMENTS {
    uuid id PK
  }
  PROFESSIONALS {
    uuid id PK "PK compartilhado com users"
  }
  PATIENTS ||--o{ CLINICAL_NOTES : "prontuario"
  PROFESSIONALS ||--o{ CLINICAL_NOTES : "autoria"
  APPOINTMENTS |o--o| CLINICAL_NOTES : "gera"
  PATIENTS ||--o{ EXAM_REQUESTS : "recebe"
  PROFESSIONALS ||--o{ EXAM_REQUESTS : "solicita"
  APPOINTMENTS |o--o{ EXAM_REQUESTS : "origem opcional"
```

**Prontuário não é tabela.** É a leitura agregada de `clinical_notes` + `exam_requests` do mesmo paciente (ADR-0004, HU-013 AC1, HU-015 AC2) — ver §Vistas. Copiar registro para uma tabela de prontuário criaria segunda verdade sobre dado clínico, exatamente o que a LGPD não perdoa.

### 3.1 `clinical_notes` — Registro de Atendimento

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `patient_id` | `uuid` | não | `FK → patients(id)` `RESTRICT`, `ix_clinical_notes_patient_created (patient_id, created_at, id)` | Prontuário do paciente; **dado sensível** (LGPD): nunca em log (Premissa VI), acesso só por vínculo |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, `ix_clinical_notes_professional (professional_id)` | **Autor** (HU-012 AC5, HU-013 AC1) |
| `appointment_id` | `uuid` | não | `FK → appointments(id)` `RESTRICT`, **`UNIQUE`** `ux_clinical_notes_appointment` | Registro nasce da consulta realizada (HU-012 AC1). A unicidade é a interpretação "um registro por consulta" — ver **P4** |
| `content` | `text` | não | `ck_clinical_notes_content_not_blank` | **Texto livre** único (avaliação, conduta, combinado): `text`, não `jsonb` — ADR-0004 proíbe JSONB sem justificativa e nenhuma HU consulta chaves do conteúdo |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | Ordenação cronológica do prontuário (HU-013 AC1) com paginação *keyset* `(created_at, id)` (Premissa V) |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Edição pelo autor atualiza o conteúdo no lugar: **só a versão atual existe** (HU-012 AC3; histórico de versões fora de escopo da HU-012) |

Não há constraint que expresse "a consulta precisa estar `completed`" nem "o autor precisa ter vínculo": a primeira depende de duas tabelas e a segunda de `care_links` — as duas são regra de domínio com `Result` (HU-012 AC2/AC4), autorizadas pelo ADR-0001/R6. O que o banco garante é a relação e a unicidade.

### 3.2 `exam_requests` — Pedido de Exames

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `patient_id` | `uuid` | não | `FK → patients(id)` `RESTRICT`, `ix_exam_requests_patient_created (patient_id, created_at, id)` | Entra no prontuário do paciente (HU-014 AC1) |
| `professional_id` | `uuid` | não | `FK → professionals(id)` `RESTRICT`, `ix_exam_requests_professional (professional_id)` | Autor, identificado na leitura (HU-014 AC1/AC4) |
| `appointment_id` | `uuid` | **sim** | `FK → appointments(id)` `RESTRICT`, `ix_exam_requests_appointment (appointment_id) WHERE appointment_id IS NOT NULL` | **Opcional** (P3 respondida na HU-014: o pedido nasce a qualquer momento do vínculo). Desde a HU-015 o profissional pode, ao criar, vincular o pedido a uma consulta **realizada** do mesmo par — regra de aplicação; o vínculo não muda na edição. Nula = pedido avulso — ver **P3** |
| `exams_text` | `text` | não | `ck_exam_requests_exams_not_blank` | Exame(s) em **texto livre**: catálogo de exames está fora de escopo (HU-014). Até 2.000 caracteres, regra de aplicação |
| `instructions_text` | `text` | sim | | Instruções ao paciente (HU-014 AC1); opcionais, até 4.000 caracteres (regra de aplicação), nulas quando ausentes |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | Aparece na sequência cronológica ao lado dos registros (HU-014 AC4) |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | Edição pelo autor, caminho simples sugerido pela HU-014 |

Sem tabela de **resultado de exame**: não existe fluxo que o receba (HU-014).

---

## 4 · Comunicações

```mermaid
erDiagram
  NOTIFICATIONS {
    uuid id PK
    uuid recipient_user_id FK "destinatario"
    text event "created rescheduled cancelled reminder password_recovery"
    text channel "inbox email"
    uuid appointment_id FK "nula em credenciamento e recuperacao"
    timestamptz scheduled_for "lembrete em menos 24h"
    timestamptz read_at "lida ou nao lida"
    text delivery_status "pending sent failed"
    int delivery_attempts "retentativa"
    varchar payload "capacidade do link de recuperacao"
  }
  USERS {
    uuid id PK "destinatario e todo papel"
  }
  APPOINTMENTS {
    uuid id PK
  }
  USERS ||--o{ NOTIFICATIONS : "recebe"
  APPOINTMENTS ||--o{ NOTIFICATIONS : "gera"
```

### 4.1 `notifications` — Notificação (central + fila de e-mail)

| Coluna | Tipo | Nulo | Constraint / default | Nota |
|---|---|---|---|---|
| `id` | `uuid` | não | `PK`, `DEFAULT gen_random_uuid()` | v7 gerado na aplicação — ver **Chave primária**, acima |
| `recipient_user_id` | `uuid` | não | `FK → users(id)` `RESTRICT` | Destinatário é **conta**: paciente e profissional recebem o mesmo tipo de mensagem (HU-011 AC1/AC3) |
| `event` | `text` | não | `ck_notifications_event` ∈ (`appointment_created`, `appointment_rescheduled`, `appointment_cancelled`, `appointment_reminder`, `credentialing_rejected`, `password_recovery`) | Confirmação, lembrete, cancelamento (HU-011) + rejeição de cadastro (HU-005 AC3, ADR-0001) + **link de recuperação de acesso (HU-002 AC5 — delta materializado pela migration `IdentityBaseline`)** |
| `channel` | `text` | não | `ck_notifications_channel` ∈ (`inbox`, `email`) | Central da plataforma e e-mail (ADR-0009). Sem SMS/push (HU-011) |
| `title` | `text` | não | | Texto exibido na central (HU-011 AC4) |
| `body` | `text` | sim | | Conteúdo completo; template de e-mail é do Notifications, não do schema |
| `payload` | `varchar(256)` | sim | | **Instantâneo do conteúdo (ADR-0009 item 9):** na recuperação, a *capacidade do link* — o valor opaco de uso único que o ADR-0007 item 6 proíbe em `password_reset_tokens` (lá vive apenas o hash), que expira junto do token (o worker revalida o hash, `used_at` e a janela antes de enviar — nunca dispara link quebrado). Nos e-mails de agendamento (HU-011), o caminho da página do destinatário que o link absoluto aponta. **Limpo após o envio** nos dois casos. Nunca dado clínico (Premissa VI) |
| `appointment_id` | `uuid` | sim | `FK → appointments(id)` `RESTRICT` | Nula em `credentialing_rejected`. Índice parcial `ix_notifications_appointment (appointment_id) WHERE appointment_id IS NOT NULL` |
| `scheduled_for` | `timestamptz` | não | `DEFAULT now()` | Momento em que a mensagem vence. **Lembrete = `appointments.starts_at − 24h`**, calculado no instante UTC da consulta (HU-011 AC2, ADR-0006 item 7) |
| `read_at` | `timestamptz` | sim | | Lida / não-lida na central (HU-011 AC4). Sempre nula em `channel = 'email'` |
| `delivery_status` | `text` | não | `DEFAULT 'pending'`, `ck_notifications_delivery_status` ∈ (`pending`, `sent`, `failed`) | Linha de `inbox` nasce `sent` — a central é o canal garantido (sugestão da HU-011) |
| `delivery_attempts` | `int` | não | `DEFAULT 0`, `ck_notifications_attempts_non_negative` (`>= 0`) | Retentativa do envio de e-mail (ADR-0009) |
| `next_attempt_at` | `timestamptz` | sim | | Próxima tentativa do worker; política de *backoff* é da aplicação |
| `last_error` | `text` | sim | | Diagnóstico do worker. **Proibido** conteúdo de dado clínico aqui (Premissa VI) |
| `sent_at` | `timestamptz` | sim | | |
| `created_at` | `timestamptz` | não | `DEFAULT now()` | Ordem cronológica da central |
| `updated_at` | `timestamptz` | não | `DEFAULT now()` | |

Constraints e índices:

| Nome | Definição | Por quê |
|---|---|---|
| `ux_notifications_once_per_event` | `UNIQUE (event, appointment_id, recipient_user_id, channel) WHERE appointment_id IS NOT NULL` | **Idempotência do worker**: um lembrete por consulta-destinatário-canal, sem bloquear a nova tentativa (que atualiza a linha) nem as notificações sem consulta |
| `ix_notifications_recipient_created` | `(recipient_user_id, created_at DESC)` | Central em ordem cronológica com lida/não-lida (HU-011 AC4), paginada (Premissa V) |
| `ix_notifications_pending` | `(scheduled_for, next_attempt_at) WHERE delivery_status IN ('pending', 'failed')` | O worker acha o que vence e o que precisa de retentativa sem varrer a tabela inteira |
| `ix_notifications_unread` | `(recipient_user_id) WHERE channel = 'inbox' AND read_at IS NULL` | Contador de não lidas exibido na central; índice parcial pequeno e específico |

**Lembrete e remarcação (HU-011, sugestão da própria HU):** a linha de `appointment_reminder` é criada junto do agendamento com `scheduled_for = starts_at − 24h`; na remarcação ela é **atualizada** (novo `scheduled_for`), não duplicada nem orfada — a `ux_notifications_once_per_event` torna a duplicação impossível. Consultas canceladas saem da varredura pelo índice parcial de `appointments`. Cancelar ou realizar remove as linhas de lembrete ainda não disparadas na mesma transação do encerramento. **Materializado** pela migration `ComunicacoesDeAgendamento` (coluna `appointment_id`, FK `fk_notifications_appointments` e os dois índices desta seção; o CHECK de eventos já vinha da baseline).

---

## 5 · Integridade crítica: **um horário não é ocupado duas vezes** (ADR-0005)

É a seção mais importante do documento. A regra do produto é literal — *"conflito de horário é impedido pelo sistema"* (AGENTS.md) — e ela é uma propriedade **entre linhas**, não dentro de uma linha: só o banco, no instante da escrita e sob concorrência, consegue garanti-la (HU-008 AC1/AC2/AC3, HU-009 AC2, HU-010 AC2/AC3).

### 5.1 Os dois movimentos, dois sujeitos

| Constraint | Sujeito | Critério coberto |
|---|---|---|
| `ex_appointments_no_overlap_professional` | o **profissional** | dois pacientes não levam o mesmo horário do mesmo profissional (HU-008 AC1/AC2) |
| `ex_appointments_no_overlap_patient` | o **paciente** | o paciente não tem duas consultas sobrepostas — inclusive com profissionais diferentes (HU-008 AC3) |

**Por que duas, e não uma só com os dois sujeitos:** numa `EXCLUDE`, o conflito exige que **todas** as comparações `WITH =` sejam verdadeiras *e* os intervalos se sobreponham. Com `professional_id` e `patient_id` na mesma constraint, duas consultas de pacientes diferentes com o mesmo profissional nunca teriam os dois `=` verdadeiros — e a agenda do profissional ficaria desprotegida. As duas constraints são independentes e as duas são obrigatórias.

### 5.2 A coluna protegida (`active_range`) e o que "livre" significa

O Postgres **não** aceita predicado `WHERE` em `EXCLUDE`. Então a saída para "consulta cancelada devolve o horário" (HU-009 AC2, HU-010 AC1) é a coluna `active_range`, **gerada** a partir do status: enquanto a consulta está de pé, ela carrega `tstzrange(starts_at, ends_at, '[)')`; quando passa a `cancelled` ou `completed`, a expressão produz `NULL` — e uma `EXCLUDE` sobre `NULL` nunca conflita. A linha continua no banco, com histórico intacto (HU-015 AC1), mas sai da garantia.

Gerada, não escrita pela aplicação: assim **não há como divergir do status** (Premissa II). Coluna gerada exige expressão *immutable* — `tstzrange(timestamptz, timestamptz, text)` é, mas isso é item de verificação na migration (checklist, item 3). Se o EF Core não mapear bem a coluna gerada, a alternativa é o adaptador escrever a coluna no mesmo comando que grava o status — opção **pior** (abre espaço para divergir), registrada como decisão a confirmar com o backend na primeira entrega que tocar em `appointments`.

### 5.3 Forma exata (ilustrativo — **não** é arquivo `.sql`)

```sql
-- (1) Extensao: precisa existir na PRIMEIRA migration do projeto.
--     btree_gist e o que permite comparar uuid com = dentro de um indice gist.
--     Condicao do ambiente: a producao precisa permitir CREATE EXTENSION (ADR-0012).
CREATE EXTENSION IF NOT EXISTS btree_gist;

-- (2) A coluna que as constraints vigiam: derivada do status, nunca escrita a mao.
ALTER TABLE appointments
    ADD COLUMN active_range tstzrange
    GENERATED ALWAYS AS (
        CASE WHEN status = 'scheduled'
             THEN tstzrange(starts_at, ends_at, '[)')   -- inicio incluido, fim excluido
        END
    ) STORED;

-- (3) NAO-CONFLITO POR PROFISSIONAL  (HU-008 AC1/AC2)
ALTER TABLE appointments
    ADD CONSTRAINT ex_appointments_no_overlap_professional
    EXCLUDE USING gist (
        professional_id WITH =,
        active_range    WITH &&
    );

-- (4) NAO-CONFLITO POR PACIENTE  (HU-008 AC3)
ALTER TABLE appointments
    ADD CONSTRAINT ex_appointments_no_overlap_patient
    EXCLUDE USING gist (
        patient_id      WITH =,
        active_range    WITH &&
    );
```

`'[)'` é deliberado: consulta que termina 10:30 e consulta que começa 10:30 **não** conflitam.

### 5.4 Proibido (para a garantia não virar ilustração)

- **Proibido** tratar "livre" só filtrando `status` na consulta da aplicação. A leitura continua filtrando por status, mas a **garantia** é a constraint (ADR-0005 item 2).
- **Proibido** "consultar se está livre e depois inserir" como mecanismo de proteção: é corrida. A checagem de disponibilidade (grade, exceção) é de domínio e **não** substitui a constraint.
- **Proibido** reserva por `pg_advisory_lock`, cache externo ou *optimistic concurrency* com retry para resolver não-conflito (alternativas rejeitadas no ADR-0005).
- **Proibida** tabela de slots materializados: criaria uma segunda representação de "ocupado" competindo com estas constraints (ADR-0006).

### 5.5 Remarcação: liberação do horário antigo + garantia do novo na **mesma transação**

HU-010 AC2 (a consulta nunca fica sem horário) e AC3 (disputa no novo horário deixa a consulta original intacta) são consequência direta de **uma única transação** sem commit intermediário. Movimento lógico: solta o intervalo antigo, toma o novo. Movimento físico recomendado: **um só `UPDATE`** no intervalo — a linha nunca some, o histórico não ganha fantasma (HU-015), e as duas `EXCLUDE` decidem a disputa no instante da escrita.

```sql
BEGIN;

-- Libera o intervalo antigo e garante o novo no mesmo movimento.
-- As duas EXCLUDE sao verificadas aqui; se outro paciente ocupou o horario,
-- esta linha falha com SQLSTATE 23P01 (exclusion_violation).
UPDATE appointments
   SET starts_at  = '2026-12-15T15:00:00+00:00',
       ends_at    = '2026-12-15T15:30:00+00:00',
       updated_at = now()
 WHERE id = :'appointment_id'
   AND status = 'scheduled'
   AND starts_at > now();          -- HU-010 AC4: consulta passada nao e remarcavel

-- Lembrete re-marcado na MESMA transacao (HU-011 AC2 e sugestao da HU).
UPDATE notifications
   SET scheduled_for = '2026-12-14T15:00:00+00:00',
       updated_at    = now()
 WHERE appointment_id = :'appointment_id'
   AND event = 'appointment_reminder';

-- Aviso de remarcao para os dois lados, nos dois canais (HU-011).
INSERT INTO notifications (recipient_user_id, event, channel, title, appointment_id, scheduled_for, delivery_status)
VALUES (:'patient_user_id',       'appointment_rescheduled', 'inbox', :'titulo', :'appointment_id', now(), 'sent'),
       (:'professional_user_id',  'appointment_rescheduled', 'inbox', :'titulo', :'appointment_id', now(), 'sent');

COMMIT;
-- Sem COMMIT: se o UPDATE violar a constraint, o rollback desfaz os tres movimentos.
-- Resultado observado pelo paciente: "horario indisponivel", e a consulta segue no horario antigo.
```

**Concorrência real:** dois pacientes disputando o mesmo horário — a segunda transação espera o resultado da primeira (lock do entry do gist) e recebe `23P01`; o vencedor fica. O mesmo vale para `UPDATE` concorrente de remarcação para o mesmo alvo.

**Testes de integração obrigatórios contra o Postgres real** (Testcontainers, ADR-0011) — sem eles a constraint é decorativa:

1. Mesmo profissional, mesmo intervalo, duas transações → uma inserção vence, a outra falha com `23P01` e **nenhuma** segunda linha existe (HU-008 AC2).
2. Paciente com consulta sobreposta, mesmo profissional e com profissional diferente → bloqueado (HU-008 AC3).
3. Cancelamento → o horário volta a ser inserível (HU-009 AC2, HU-010 AC1).
4. Remarcação com o novo horário já ocupado → rollback total, consulta original inalterada, lembrete inalterado, nenhuma notificação gravada (HU-010 AC3).
5. Remarcar para **o mesmo** horário → sucesso, sem auto-conflito (comportamento esperado; a suíte fixa isso).
6. Consulta `completed` não ocupa horário, mas permanece no histórico (HU-009 AC4, HU-015 AC1).

### 5.6 A violação chega como negócio, nunca como exceção de domínio

`23P01` é **fluxo normal** do VIVORA, não erro raro. O adaptador na borda da `Infrastructure` captura a falha de persistência e a converte no `Result` tipado ("horário indisponível" / "você já tem consulta nesse horário") — ADR-0008 e Premissa X. A exceção não sobe para Application nem para a `Api`, o domínio não lança exceção por isso, e o frontend recebe o contrato tipado para exibir o estado de erro (HU-008 AC2, HU-010 AC3). Consequência de manutenção: mudar a constraint exige atualizar o **mapeamento de erros** e os testes de contrato, na mesma entrega.

### 5.7 Este desenho foi executado, não só escrito

O esqueleto desta seção e das tabelas §1–§4 foi aplicado e testado **uma vez**, em container descartável de `postgres:17-alpine` (PostgreSQL **17.12**), fora do repositório — nenhum arquivo `.sql` entrou no projeto, e a suíte permanente continua sendo obrigação do `ape-pair` (Testcontainers, ADR-0011). Resultado, com o SQLSTATE observado:

| Verificação | Esperado | Observado |
|---|---|---|
| DDL completo (20 tabelas, todas as `CHECK`/`UNIQUE`/índices parciais, coluna gerada, as duas `EXCLUDE`, as duas vistas) | aplicar sem erro | **aplicou sem erro nem aviso** |
| `DEFAULT uuidv7()` no PG17 | — | **falhou**: a função é do **18**. Por isso o `DEFAULT` do documento é `gen_random_uuid()` |
| Dois pacientes, mesmo profissional, mesmo intervalo | bloqueado | `23P01` em `ex_appointments_no_overlap_professional` |
| Paciente com consulta sobreposta em profissional **diferente** | bloqueado | `23P01` em `ex_appointments_no_overlap_patient` |
| Encosto exato: consulta até 13:30 e outra a partir de 13:30 | permitido | `00000` — confirma o `'[)'` |
| Cancelar sem autor/data | bloqueado | `23514` em `ck_appointments_cancellation_pair` |
| Cancelar com autor/data → reinserir o mesmo horário | permitido | `00000` — `active_range` ficou vazio na linha cancelada |
| Remarcar para horário já ocupado | bloqueado | `23P01`; a consulta original seguiu no horário antigo |
| Remarcar para **o mesmo** horário | permitido | `00000` — a constraint não conflita com a própria linha |
| `completed` sem `completed_at` / com | bloqueado / permitido | `23514` / `00000`; a linha permanece no histórico e libera o horário |
| Lembrete duplicado (mesmo evento-consulta-destinatário-canal) | bloqueado | `23505` em `ux_notifications_once_per_event`; outro canal passa; notificações sem consulta coexistem |
| Rejeição de credenciamento sem motivo / análise registrada por não-admin | bloqueado | `23514` / `23503` — a FK para `admins` sozinha recusa o não-admin |
| Segundo local para o mesmo profissional / vínculo duplicado no par / segundo registro na mesma consulta | bloqueado | `23505` nas três (`ux_professional_locations_professional`, `ux_care_links_pair`, `ux_clinical_notes_appointment`) |
| `v_published_professional_search` com credenciamento `pending` → `approved` → sem local | 0 → 1 → 0 | **0 → 1 → 0** — publicação derivada funciona sem flag |
| **Corrida real:** duas transações simultâneas, mesmo horário, uma inserindo e outra dormindo 1s dentro da transação | uma vence | A primeira comitou; a segunda **esperou** e recebeu `23P01`. Estado final: **1 linha**, nenhuma linha fantasma |
| Planos de leitura (HU-006 busca, HU-009 agenda, HU-011 lembrete/worker, não lidas) | usar os índices da modelagem | `ix_professional_credentialing_approved` + `ix_professional_locations_city` + `ux_professional_specialties_specialty` (*index only*), `ix_appointments_professional_starts`, `ix_appointments_reminder_window`, `ix_notifications_pending`, `ix_notifications_unread` (*index only*) |

Duas observações que valem registro:

- A `CHECK` de hash (`length >= 60`) recusou uma carga de teste com hash curto — a rede de segurança de credencial funciona, e um *seed* mal formado falha cedo.
- O índice gist da constraint de paciente **também** atende igualdade por `patient_id`; o `ix_appointments_patient_starts` continua necessário para ordenar por `starts_at` e filtrar período (o plano da consulta ordenada mostrou `Sort` sobre o gist). Não é redundância a remover sem medir.

---

## Vistas de leitura (sem regra de negócio dentro)

Duas leituras aparecem em mais de uma HU e não têm tabela própria. São **vistas de leitura puras** — seleção e junção, sem regra de domínio, sem `UPDATE`, sem *trigger* (a regra da skill proíbe lógica de negócio na migration). Se o `ape-pair` preferir a mesma forma como consulta do contrato de leitura em vez de objeto no schema, é decisão de entrega (P8) — o conteúdo lógica é este.

### `v_published_professional_search` — quem aparece na busca (HU-004 AC3, HU-005 AC2, HU-006 AC1/AC4)

```sql
CREATE VIEW v_published_professional_search AS
SELECT ps.professional_id,
       ps.specialty_id,
       pl.city,
       pl.region
  FROM professional_credentialing pc
  JOIN professional_locations   pl ON pl.professional_id = pc.professional_id
  JOIN professional_specialties ps ON ps.professional_id = pc.professional_id
 WHERE pc.credentialing_status = 'approved';
```

- **Publicar não é flag.** O perfil só aparece quando há credenciamento aprovado **e** linha de local **e** pelo menos uma especialidade: os `JOIN`s internos fazem isso sozinhos, e por isso não existe coluna `published` que poderia divergir (HU-004 AC3).
- Índices que sustentam o plano da HU-006 (especialidade + cidade/região sobre publicados):
  - `ix_professional_credentialing_approved ON professional_credentialing (professional_id) WHERE credentialing_status = 'approved'` — é o "índice parcial sobre perfil publicado" prometido pelo ADR-0004;
  - `ux_professional_specialties_specialty ON professional_specialties (specialty_id, professional_id)` — é o único do §1.5, e já serve o filtro por especialidade: nenhum índice extra aqui;
  - `ix_professional_locations_city ON professional_locations (city, region)` — refinamento por localidade (HU-006 AC2).
  - `ix_professional_locations_city_fts ON professional_locations USING GIN (to_tsvector('vivora_busca_pt', city || ' ' || coalesce(region, '')))` — o refinamento por token da HU-006 (ADR-0015): a configuração `vivora_busca_pt` (cópia do português remapeada com `unaccent` + `portuguese_stem`) dobra o acento e reduz à raiz morfológica dos dois lados da comparação. O índice parcial de aprovados e o GIN foram materializados na migration `BuscaDeProfissionais`, junto da extensão `unaccent` e da configuração de texto (SQL explícito: objetos fora do modelo do ORM, como os CHECKs nomeados).
- **Sem *materialized view*:** seria uma segunda verdade sobre publicação, atualizada por job — o ADR-0009 não prevê fila para isso e a Premissa V se resolve com os índices acima e paginação.

### `v_medical_record` — prontuário único por paciente (HU-013 AC1, HU-014 AC4, HU-015 AC2/AC4)

```sql
CREATE VIEW v_medical_record AS
SELECT 'clinical_note'::text AS kind,
       cn.patient_id,
       cn.professional_id    AS author_professional_id,
       cn.appointment_id,
       cn.created_at         AS occurred_at,
       cn.id                 AS entry_id,
       cn.content            AS body
  FROM clinical_notes cn
UNION ALL
SELECT 'exam_request',
       er.patient_id,
       er.professional_id,
       er.appointment_id,
       er.created_at,
       er.id,
       er.exams_text
  FROM exam_requests er;
```

- **Materialização (HU-014):** a leitura do prontuário executa esta união como consulta parametrizada (`UNION ALL` de `clinical_notes` e `exam_requests` por paciente, com o nome do autor), ordenada por `(created_at, id)` e paginada por deslocamento no banco; a vista não foi criada como objeto do schema. **HU-015:** a mesma leitura serve o titular em ordem decrescente e, com uma consulta informada, recortada ao registro dela e aos pedidos com aquele `appointment_id`; a perna de pedidos junta `appointments` (junção externa) para devolver o intervalo do atendimento de origem.
- Ordem cronológica determinística: `ORDER BY patient_id, occurred_at, id` com paginação *keyset* `(occurred_at, id)` — servida por `ix_clinical_notes_patient_created` e `ix_exam_requests_patient_created` (Premissa V).
- **A vista não autoriza nada.** O filtro de vínculo (profissional) e o de titularidade (paciente) são do caso de uso, via contrato de Scheduling (ADR-0001/R6). Uma vista que já filtrasse por papel esconderia a regra de acesso do revisor e duplicaria a decisão (Premissa II).

---

## Cobertura: HU × o que o schema garante

| HU | Entidades / garantias no schema |
|---|---|
| HU-001 | nenhuma (conteúdo do cliente) |
| HU-002 | `users` (e-mail `UNIQUE`), `patients`, `password_reset_tokens` (uso único), `refresh_tokens` (rotativo, cadeia de família) + fila de e-mail do link (`notifications` `password_recovery` com `payload`) |
| HU-003 | `professionals`, `professional_credentialing` (status `pending` default), `professional_specialties` (FK do catálogo), `credentialing_submissions` |
| HU-004 | `professional_locations` (`UNIQUE professional_id` = local único), `professional_specialties`, `v_published_professional_search` (incompleto some da busca) |
| HU-005 | `admins` + `credentialing_reviews.reviewer_admin_id` (`FK → admins`: só admin analisa), `ck_credentialing_reviews_rejection_reason` (rejeição com motivo), histórico de reenvios |
| HU-006 | `v_published_professional_search` + índices de busca (parcial de aprovados, especialidade, cidade e GIN de texto `ix_professional_locations_city_fts` com a configuração `vivora_busca_pt`); `specialties` como catálogo (ADR-0015) |
| HU-007 | `weekly_schedules` (dias/faixas), `availability_settings` (duração), `availability_exceptions` (bloqueio pontual) |
| HU-008 | `appointments` + as **duas `EXCLUDE`** + `care_links` (vínculo nasce aqui) |
| HU-009 | `appointments.status`, `cancelled_by_user_id`/`cancelled_at`, `completed_at`; `ix_appointments_professional_starts` |
| HU-010 | remarcação em uma transação (UPDATE do intervalo), `ck_appointments_*`, autor do cancelamento |
| HU-011 | `notifications` (evento, destinatário, canal, `read_at`, `delivery_status`, `delivery_attempts`, `scheduled_for`) + `ix_notifications_pending` / `ix_appointments_reminder_window` |
| HU-012 | `clinical_notes` (autor, consulta, conteúdo, `updated_at` = versão atual), `ux_clinical_notes_appointment` |
| HU-013 | `care_links` (permanente, índice por profissional) + `v_medical_record` |
| HU-014 | `exam_requests` (texto livre, autor, vínculo com o prontuário) |
| HU-015 | `v_medical_record` + `ix_appointments_patient_starts` (histórico do titular) |

---

## Pendências de schema (explícitas — nada aqui é decisão minha)

| # | Pendência | O que trava | Impacto no schema quando decidir |
|---|---|---|---|
| **P0** | Cadastro do profissional escreve em tabelas de **dois** módulos (Identity + Profiles) | ADR-0001/R1, R7 | Um caso de uso do Profiles chama contrato de Identity na mesma transação; se a arquitetura preferir outra forma, `professionals`/`professional_credentialing` se fundem e R7 é reaberto |
| **P1** | Cidade/região: **texto livre ou lista de localidades (IBGE)?** (sugestão HU-006) | Refinamento da busca é impreciso em texto livre; acento e grafia dividem resultados | Se lista: tabela de referência `localities` (código IBGE + UF) e `professional_locations.ibge_city_code` com FK; `city`/`region` viram exibição. **Resposta parcial na HU-006 (ADR-0015):** o texto livre segue, refinado por token via full-text search (acento dobrado, raiz morfológica) — a lista IBGE permanece evolução possível, sem mudança de contrato quando chegar |
| **P2** | `UNIQUE (council_name, council_registration)` — o mesmo registro pode aparecer em mais de uma conta? (sugestão HU-003) | Sem a constraint, dois cadastros com o mesmo registro podem ser aprovados | Constraint nova numa migration (sem editar a aplicada), com checagem de duplicidade prévia |
| **P3** | Pedido de exames nasce **sempre** de uma consulta realizada? (sugestão HU-014) — **respondida na HU-014: não**, nasce a qualquer momento do vínculo; **HU-015: vínculo opcional** a uma consulta realizada do par, indicado na criação | Navegação e permissão do pedido | Nenhum: `exam_requests.appointment_id` já é nulo-permitido; preenchido só quando o profissional vincula |
| **P4** | Um registro de atendimento por consulta, ou vários? | `ux_clinical_notes_appointment` assume "um" | Se vários, a `UNIQUE` sai e entra índice comum em `appointment_id` |
| **P5** | **Auditoria de acesso ao prontuário** (LGPD) — sugerida em HU-012/HU-013, sem HU | Dado sensível acessado sem rastro | Tabela nova (`clinical_access_logs`: quem, qual paciente, quando, por qual caso de uso) por decisão de produto + `ape-seguranca` |
| **P6** | **Retenção e anonimização** de dado clínico quando o paciente encerra a conta (sugestão HU-013) | Todas as FKs são `RESTRICT`: hoje **não há** como excluir conta com histórico | Política LGPD define: anonimizar `clinical_notes.content` + manter `appointments`? Excluir em cascata? Precisa de ADR |
| **P7** | Faixas sobrepostas da grade: manter como regra de domínio ou declarar no banco? (ADR-0006 item 8) | Sobreposição de faixa só é pega pela aplicação | `EXCLUDE USING gist (professional_id WITH =, weekday WITH =, int4range(start_minute, end_minute) WITH &&)`: exige duas colunas `smallint` geradas (`start_minute`, `end_minute`) porque o Postgres **não** tem tipo de intervalo nativo sobre `time` — a alternativa seria criar um `CREATE TYPE timerange AS RANGE (subtype = time)`, mais objeto no schema pelo mesmo ganho |
| **P8** | Vistas no schema **ou** contrato de leitura puro | Mapeamento EF Core de vista sem chave | Nenhuma mudança lógica; muda onde a consulta vive |
| **P9** | Vale manter `credentialing_submissions` (histórico de reenvios)? | Tabela fina sem AC direto (vem do plano de HU-005) | Se não, ela é a primeira a sair |
| **P10** | Prazo/antecedência para cancelar (sugestão HU-009/HU-010) e horizonte de agenda (60 dias, ADR-0006) | Regra de produto ausente | Nenhuma coluna: regra de domínio + parâmetro de configuração. Se virar política, só o `Result` muda |
| **P11** | Reserva temporária de horário durante a escolha (sugestão HU-008) | Paciente pode descobrir o conflito só no fim do fluxo | Nova decisão (ADR) e nova tabela de reserva; **não** entra agora |

---

## Checklist para a migration (quem executa é o `ape-pair`)

1. **Migration 0 — `CREATE EXTENSION IF NOT EXISTS btree_gist`** (ADR-0005, ADR-0012). Verificar no ambiente gerenciado se `CREATE EXTENSION` é permitido; se não for, o ADR-0005 é reavaliado antes de qualquer tabela.
2. Tabelas na ordem das dependências: `users` → âncoras (`patients`, `professionals`, `admins`) → `specialties` → Profiles → Availability → `appointments` → `care_links` → Clinical → `notifications`.
3. `appointments` nasce **com** a coluna gerada `active_range` e com as duas `EXCLUDE` já na primeira versão — em banco vazio não há linhas conflitantes. A expressão da coluna gerada é aceita como *immutable* no 17.12 (§5.7), então não é preciso trocar para coluna escrita pelo adaptador. Adicionar a constraint depois, em banco populado, exige varredura de sobreposições antes (a migration falha se houver conflito).
4. Todo índice listado aqui entra **junto** da tabela (ADR-0004: índice é parte da história). Em banco populado, índice novo é `CREATE INDEX CONCURRENTLY` em migration sem transação.
5. *Seed*: `specialties` (catálogo fixo do produto) e **uma conta de administrador via variável de ambiente** (D7). Seeds sintéticos; dado real nunca (skill `ape-database`). Cuidado com `password_hash` sintético: o `CHECK` de comprimento mínimo recusa a migration inteira — o §5.7 mostrou isso falhando em teste.
6. **Identificadores:** o `DEFAULT` do banco é `gen_random_uuid()`; o v7 ordenado no tempo é gerado pela aplicação (`Guid.CreateVersion7()`). Não escrever `uuidv7()` na migration — a função não existe no PostgreSQL 17 e a migration falha.
7. **Não** editar migration aplicada; erro se corrige com migration nova. Testar o *rollback* de cada uma em dev (skill `ape-database`), e rodar os seis testes de integração de §5.5 (ADR-0011) contra Testcontainers-Postgres 17 — o cenário de corrida (duas transações no mesmo horário) é o que prova que a constraint não é decorativa.
8. Migration fica sob `VIVORA_SERVICE/` (Premissa VII), gerada/ajustada pelo EF Core e **revisada linha a linha** contra este documento antes do commit — ORM recria coluna em renomeação.

---

## Como ler este documento

- Diagramas `erDiagram` mostram **PK/FK/UK** e os tipos que decidem forma; a coluna `Constraint / default` das tabelas é a especificação completa. Nenhum símbolo é inventado: cardinalidades oficiais do Mermaid (`||`, `|o`, `o|`, `}o`, `o{`, `}|`, `|{`) e atributos na forma `tipo nome [PK|FK|UK] ["comentário"]`.
- Rótulos e comentários dentro dos blocos Mermaid saem **sem acento** porque o portão `validate_mermaid.py` e o parser do Mermaid tratam entidade, tipo e atributo como identificadores ASCII; o nome ubíquo correto (com acento) está em [`mer.md`](mer.md).
- `text` sem limite: limite só entra quando o limite **é** regra de negócio (skill `ape-database`). Nenhum `varchar(255)` reflexo, nenhum tipo `money` (não há pagamento), nenhum `ENUM` nativo.
- `updated_at` é mantido pelo EF Core; o `DEFAULT now()` no banco é rede de segurança, não o mecanismo oficial.



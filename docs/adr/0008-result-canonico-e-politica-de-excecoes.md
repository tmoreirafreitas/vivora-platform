# ADR-0008: `Result<T>` canônico e política de exceções

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (regulamenta a Premissa X da constituição v1.1); **parcialmente substituída pelo ADR-0014** (10/12/2026) apenas quanto à localização do kernel — `Result`/`AppError`/`InvariantViolationException` residem em `Vivora.Domain.Kernel`; todas as demais regras deste ADR seguem vigentes
**Data:** 08/12/2026
**Relacionados:** ADR-0001 (regras R1/R5), ADR-0002 (FluentValidation, Scalar), ADR-0003 (consumo no cliente), ADR-0005 (violação de constraint em negócio), ADR-0011 (teste de arquitetura)

## Contexto

A constituição do VIVORA foi emendada (v1.1, 2026-12-08) especificamente para criar a **Premissa X**: condições previsíveis de negócio — regra não atendida, entrada inválida, comando inconsistente, conflito de negócio — devem ser **resultado explícito e estruturado**, com **um único mecanismo canônico** em domínio, aplicação e interface, exceções reservadas a falha técnica ou a violação de invariante causada por erro de programação, bases distintas e identificáveis, e regra equivalente no frontend ("proibido controlar o fluxo da interface capturando exceção da requisição"). As histórias estão cheias de condições previsíveis que são o produto, não exceções: e-mail duplicado (HU-002, HU-003), cadastro incompleto (HU-003), bloqueio que colide com consultas (HU-007), horário indisponível e auto-sobreposição (HU-008), tentativa de remarcar horário já tomado (HU-010), cancelar consulta passada (HU-010), registrar atendimento de consulta não realizada (HU-012), acesso sem vínculo ou sem ser titular (HU-012, HU-013, HU-014, HU-015).

## Problema

Definir **qual** é o mecanismo canônico e suas fronteiras, de modo que: (a) ele seja um só em Domain, Application e Api (Premissa X [B]); (b) a validação de entrada não crie um segundo mecanismo paralelo; (c) a violação de constraint do banco (ADR-0005) chegue ao paciente como negócio, não como exceção; (d) ainda haja um caminho correto e distinto para falha técnica e para invariante violada por erro de programação; (e) o contrato HTTP e o contrato do frontend sejam derivados do mesmo vocabulário de erros, sem mapeamento manual por endpoint; e (f) tudo isso seja bloqueável por teste de arquitetura (Premissa IX).

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Exceção como controle de fluxo de negócio** (`throw` de exceção de regra capturado no endpoint) | Menos verboso no caminho feliz | Rejeitada: é exatamente o que a Premissa X [B] proíbe; encobre a regra no `catch`, torna o teste de regra um teste de exceção (também proibido) e permite vazar detalhe interno |
| **Mecanismos paralelos** — exceção no domínio, `Result` na aplicação, mensagens soltas na API | Cada camada faz o que é mais cômodo | Rejeitada: proibido pela Premissa X [B]; três vocabulários de erro e três superfícies de teste |
| **Um único *exception handler* global convertendo exceções de domínio em `ProblemDetails`** | Padrão difundido no ecossistema .NET | Rejeitada como mecanismo de negócio: continua sendo exceção conduzindo fluxo previsível. Mantida **apenas** para o que a Premissa X autoriza: falha técnica e invariante violada por erro de programação |
| **Só FluentValidation como fonte de erro** | Zero código de erro próprio | Rejeitada: validação de entrada não expressa regra de agregado nem conflito de concorrência ("horário indisponível"), que são de domínio/banco |
| **Adotar um `Result` de biblioteca externa** (FluentResults e similares) | Rápido de adotar; API conhecida | Rejeitada para a primeira entrega: um tipo pequeno na Application cobre o necessário sem dependência nova e permite erro **tipado do domínio** (código estável por regra); a Premissa II pede justificativa concreta para pacote novo. Revisitar se o tipo crescer demais |
| **`Result<T>` com erros tipados (Notification Pattern) único em todo o sistema** — **adotada** | Verbosidade em cada ponto de chamada; ganho: fluxo previsível explícito e verificável | **Adotada** |

## Decisão

O VIVORA adota **um único mecanismo canônico de resultado: `Result<T>` com erros tipados**, no *kernel* compartilhado da Application, usado por **Domain, Application e Api** (Notification Pattern: o resultado carrega uma coleção de erros, cada um com código estável, mensagem em pt-BR pronta para exibição e, quando aplicável, o campo a que se refere).

Regras vinculantes:

1. **Forma única.** Proibido `bool Success` solto, proibido devolver `null`/coleção vazia como sinal de falha, proibido segundo tipo de resultado. Operações sem valor devolvido usam `Result` (sem payload).
2. **Domínio devolve `Result` para regra de negócio** — cadastro incompleto, cancelamento de consulta passada, registro de consulta não realizada, transição de status inválida. O domínio **não lança exceção** por condição previsível (Premissa X [B]).
3. **Caso de uso compõe e devolve `Result`.** Nenhum caso de uso lança ou captura exceção fora da base de defesa de invariante (Premissa X [B]).
4. **FluentValidation produz um resultado de validação**, convertido para o mesmo `Result` na borda — validação de entrada entra no mesmo mecanismo, sem canal paralelo (ADR-0002). Continua havendo invariante no agregado: FluentValidation não substitui o domínio.
5. **Falha de persistência previsível vira negócio no adaptador.** A violação das constraints de não-conflito (ADR-0005) é capturada na borda da `Infrastructure` e convertida em erro tipado (`horario-indisponivel`, `conflito-de-agenda-do-paciente`). Nunca chega à Application ou à `Api` como exceção.
6. **A `Api` converte `Result` em `ProblemDetails` (RFC 9457)** por um único conversor, com **código de erro estável** no campo `type`/código e erros por campo na extensão `errors`. Tabela de status fixada:

   | Classe de erro | HTTP |
   |---|---|
   | Validação de entrada (campo) | 400 |
   | Regra de negócio não atendida / comando inconsistente | 422 |
   | Conflito de estado ou de concorrência (horário indisponível, e-mail já em uso) | 409 |
   | Recurso inexistente | 404 |
   | Não autenticado | 401 |
   | Autenticado sem direito (papel, dono, vínculo, titular) | 403 |
   | Falha técnica (persistência, SMTP, timeout) | 500 com detalhe genérico |

   O contrato é publicado no Scalar/OpenAPI (ADR-0002) como parte do contrato, não como nota.
7. **Exceções: duas bases distintas e identificáveis** — (a) falha técnica (persistência, conexão, SMTP, timeout, infraestrutura) e (b) violação de invariante por erro de programação (estado que não deveria existir). Domain e Application só podem lançar/capturar a base (b); a base (a) é tratada no limite da aplicação por um único *middleware*, que devolve `ProblemDetails` sem pilha, sem detalhe interno e sem dado sensível (Premissa X [B], Premissa VI [B]).
8. **Testes asserem sobre o `Result`**, nunca capturam exceção para validar regra de negócio (Premissa X [B]); o nome do teste declara o erro esperado, no padrão da Premissa VIII (por exemplo, o teste de HU-008 que espera "horário indisponível").
9. **Frontend consome o formato tipado** (ADR-0003): os códigos de erro viram tipos no cliente e estados de tela; proibido `try/catch` governando fluxo de negócio. Rede/timeout é tratado como estado de requisição (carregando/erro), não como regra.
10. **Verificação por teste de arquitetura** (ADR-0011): Domain/Application não referenciam ASP.NET nem EF; não há `throw` de base técnica em Domain/Application; só existe um tipo de resultado no sistema; os endpoints não contêm regra (R5 do ADR-0001).

## Justificativa

A Premissa X existe no VIVORA porque quase toda regra do produto **é** uma condição previsível que o usuário precisa entender: "o horário não está mais disponível", "faltam dados do cadastro", "você não tem acesso a este prontuário". Um único `Result` torna isso visível na assinatura do método — a regra aparece na revisão e no teste — enquanto exceção esconde a condição no fluxo de pilha. Derivar o `ProblemDetails` do mesmo tipo elimina a deriva entre o que o backend pensa e o que o frontend exibe, e dá ao ADR-0005 (violação de constraint) um caminho honesto: o banco decide, o adaptador traduz, ninguém lança. Como o mecanismo é um só, o teste de arquitetura consegue proibir o desvio (Premissa IX) em vez de contar com disciplina.

## Consequências

### Positivas

- Regra de negócio aparece no tipo de retorno: ler o caso de uso revela as condições de falha (Premissa III, legibilidade).
- Contrato de erro único e publicado (Scalar): frontend e backend falam o mesmo vocabulário, e o estado de erro de HU-008/HU-010/HU-002 é uma tela, não um `catch`.
- Violação de constraint (ADR-0005) deixa de ser exceção de domínio — a garantia do banco e a linguagem do negócio coexistem.
- Testes de regra viram asserção sobre `Result`, com nome de teste declarando o comportamento (Premissa VIII).
- Erro técnico fica isolado em um único *middleware*: nada de pilha de chamadas ou dado sensível na resposta (Premissas VI e X).
- O conversor único impede que cada endpoint invente seu formato — menos duplicação (Premissa II).

### Negativas

- Verbosidade: todo ponto de chamada precisa tratar a falha; há risco real de ignorar o resultado (`if (result.IsFailure)` vazio). Mitigado por revisão e por teste que cobre o cenário de falha — o que a constituição já exige (Premissa I).
- Erros tipados precisam de **catálogo mantido**: código novo de erro sem registro no contrato deixa o cliente sem tratamento; exige disciplina de changelog de API.
- A distinção "erro previsível × invariante violada por erro de programação" nem sempre é óbvia na escrita; vai precisar de convenção e de exemplos na revisão.
- Traduzir violação de constraint em código de negócio acopla o adaptador ao formato exato da constraint (ADR-0005); se a constraint mudar de nome/forma, o mapeamento quebra silenciosamente — por isso o teste de integração com Postgres real (ADR-0011) é obrigatório, não opcional.
- `ProblemDetails` com `type` URI e códigos próprios é mais verboso que um `{ error: "mensagem" }` simples; o cliente precisa de tipos gerados/manuais para não comparar string solta.
- O mecanismo não cobre cancelamento de requisição (`CancellationToken`), que é um terceiro caminho e deve ser tratado como ausência de resultado, não como erro de negócio.

## Impactos nas Histórias de Usuário

| HU | Impacto do mecanismo de resultado |
|---|---|
| HU-002 | "E-mail já em uso" (409) e "credenciais inválidas" (422) como erros tipados; tela do paciente mostra a orientação pedida pelo critério 2 |
| HU-003 | "Cadastro incompleto — falta registro no conselho ou especialidade" como erro de validação estruturado por campo (critério 2) |
| HU-005 | "Rejeição exige motivo" como regra de negócio em `Result`; acesso de não-admin como 403 (critério 6) |
| HU-006 | Estado vazio não é erro: é coleção vazia paginada (Premissa V) com metadados — distinto de falha |
| HU-007 | "Bloqueio colide com consultas existentes" retorna os elementos que impedem o bloqueio, para o cliente orientar o cancelamento prévio (critério 3) |
| HU-008 | "Horário indisponível" e "conflito com consulta sua" (409) vindos da constraint do ADR-0005, sem exceção; nenhuma consulta criada (critérios 2 e 3) |
| HU-009 | "Você não é o profissional desta consulta" (403) e transição de status inválida como `Result` (critério 5) |
| HU-010 | Remarcação disputada devolve "horário indisponível" enquanto a consulta original permanece — o resultado de erro não desfaz o estado (critério 3); consulta passada é recusada (critério 4) |
| HU-011 | Falha de envio de e-mail é **erro técnico** tratado no limite, com retentativa e status por notificação (ADR-0009) — nunca exceção propagada ao usuário |
| HU-012 | "Consulta ainda não foi realizada" (422) e "sem vínculo" (403) tipados (critérios 2 e 4) |
| HU-013 | Prontuário sem vínculo → 403, sem vazar existência do paciente (LGPD) |
| HU-014 | Pedido sem vínculo → 403 (critério 3) |
| HU-015 | Acesso de terceiro ao histórico/prontuário → 403 (critério 3) |

## Referências

- `docs/engenharia/constitution.md` — Premissa X (integridade da decisão), Premissas II, III, IV, VI, VIII, IX
- ADR-0002 (FluentValidation na borda, Scalar), ADR-0003 (tipos e estados no cliente), ADR-0005 (mapeamento de violação de constraint), ADR-0011 (teste de arquitetura e asserção sobre `Result`)

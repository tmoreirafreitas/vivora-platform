# ADR-0010: Observabilidade — logs estruturados e correlação W3C do frontend à persistência

**Status:** Aceita — aprovada pelo usuário em 2026-12-08
**Data:** 08/12/2026
**Relacionados:** ADR-0002 (middleware ASP.NET, interceptor EF), ADR-0003 (interceptor Angular), ADR-0004/0005 (consultas e constraints), ADR-0008 (falha técnica), ADR-0009 (worker), ADR-0011 (varredura no pipeline)

## Contexto

A Premissa VI é **[B]** em dois pontos: logs estruturados com **identificador de correlação propagado do frontend até a persistência**, e **proibição de credencial, dado pessoal sensível ou informação confidencial em logs, traces ou métricas**, com verificação por revisão e varredura automatizada quando disponível. Ela ainda pede, como [I], métricas de latência/erro/throughput das operações críticas e registro de consultas lentas e falhas de persistência com contexto suficiente. O VIVORA opera dado clínico (LGPD) — prontuário, registros de atendimento e pedidos de exames —, e os incidentes mais prováveis e mais sensíveis são justamente de agenda: dois pacientes disputando o mesmo horário (HU-008), remarcação que falhou preservando a consulta original (HU-010), e-mail não enviado (HU-011) e busca lenta (HU-006).

## Problema

Como reconstruir o caminho de uma requisição — clique no navegador → endpoint → caso de uso → SQL — com um único identificador, sem um sistema de tracing distribuído (há um só serviço), e como registrar o suficiente para diagnosticar sem vazar dado clínico ou credencial, o que é infração direta da Premissa VI e exposição LGPD?

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Gerar o identificador só na API** | Zero trabalho no cliente | Rejeitada: a Premissa VI exige correlação **do frontend** à persistência; sem o id vindo do navegador, o relato do usuário ("cliquei em confirmar e falhou") não liga com o log |
| **Id proprietário em header próprio** (`X-Request-Id` nosso) | Simples | Rejeitada frente ao padrão aberto **W3C `traceparent`** (Premissa VI [I]: "a instrumentação segue um padrão aberto, uniforme em todo o sistema"), que o ASP.NET Core já entende nativamente e que permite ligar com qualquer APM no futuro |
| **APM/ tracing distribuído completo** (OpenTelemetry Collector + Jaeger/Tempo, Application Insights) | Trace visual, métricas, dashboards | **Adiada** para a primeira entrega: com um único serviço e um worker, o custo de operar não se justifica (Premissa II). A decisão de usar o padrão W3C deixa a porta aberta; adotar APM é novo ADR |
| **Plataforma de logs** (ELK, Loki, Seq) | Busca centralizada | **Adiada**: o log estruturado em JSON no *stdout* do processo já é pesquisável e compatível com qualquer coletor depois; operar stack de logs é fora do porte atual |
| **Logar tudo, incluindo payload de requisição e parâmetros SQL** | Diagnóstico rico | Rejeitada e proibida: prontuário, e-mail e credencial jamais vão para log (Premissa VI [B], LGPD) |

## Decisão

**Logs estruturados em JSON, correlacionados por `traceparent` (W3C), do navegador ao SQL, sem dado sensível.**

1. **Origem no cliente.** O interceptor do `core/` do Angular (ADR-0003) gera ou propaga o `traceparent` em toda requisição HTTP. Se o header não vier, a API gera um novo no middleware de correlação, no início do pipeline.
2. **Propagação no backend.** O middleware de correlação coloca o id de atividade no contexto de log de toda requisição; o ASP.NET Core já encadeia `Activity` para chamadas internas. O id é devolvido no cabeçalho da resposta (junto de um id curto exibível), para que o cliente possa mostrar "código do incidente" ao usuário e o suporte localize o log.
3. **Chegada à persistência.** Um interceptor de comando do EF Core registra toda consulta com: id de correlação, duração, tipo de operação e **comando sem valores de parâmetro sensíveis**. Consultas acima do limiar configurado são registradas como **consulta lenta** (Premissa VI [I]); violação de constraint (ADR-0005) e falha de persistência são registradas com contexto suficiente para diagnóstico — sem pilha na resposta ao usuário (ADR-0008).
4. **Conteúdo proibido em log, trace e métrica** (Premissa VI [B]): senha, hash, token de acesso/refresh, token de recuperação, chave, cookie, **conteúdo clínico** (registro de atendimento, pedido de exames, histórico), documento de identificação, e-mail completo e telefone. O que se registra é o **identificador interno** (id da conta, da consulta, da notificação) e o resultado tipado (o código do ADR-0008). Endereço de e-mail é referenciado por id de destinatário, nunca em claro.
5. **Formato e níveis**: JSON com timestamps em UTC (ADR-0006), nível, mensagem de modelo, correlação, módulo (Catalog/Identity/Profiles/Availability/Scheduling/Notifications/Clinical) e usuário autenticado por id. O log do worker (ADR-0009) carrega a correlação do item que processa quando existir; senão, cria a sua própria.
6. **Métricas mínimas das operações críticas** (Premissa VI [I]): agendamento (HU-008), remarcação (HU-010), busca (HU-006) e envio de e-mail (HU-011) expõem latência, erro e throughput pelos logs estruturados; dashboard fica fora do escopo da primeira entrega.
7. **Varredura no pipeline** (Premissa VI): quando houver ferramenta disponível no CI (ADR-0011), entra uma varredura de segredo/PII em código e em log de exemplo; enquanto não houver, a proibição do item 4 é fiscalizada por revisão de código com lista de campos proibidos.

## Justificativa

Com um único serviço e um worker, a correlação de pontas — navegador e SQL — entrega praticamente todo o valor de um tracing distribuído a custo de dois interceptors e um middleware. Usar `traceparent` (padrão aberto) em vez de header próprio cumpre a Premissa VI [I] e transforma uma futura adoção de APM em configuração, não em reforma. A linha dura sobre conteúdo é inegociável porque o dado do VIVORA é clínico: logar conteúdo de prontuário para "diagnosticar melhor" criaria um segundo depósito de dado sensível fora do controle de acesso por vínculo (ADR-0007).

## Consequências

### Positivas

- Um id liga a reclamação do usuário ao log do SQL — essencial para investigar HU-008/HU-010, onde "quem ganhou a disputa" só se sabe pelo histórico.
- Consulta lenta e falha de persistência viram evidência objetiva, útil para as leituras paginadas exigidas pela Premissa V.
- Log JSON pesquisável facilita filtro por módulo e por correlação sem plataforma dedicada.
- Adoção futura de OpenTelemetry/APM não exige mudar o cabeçalho nem a semântica de correlação.
- A lista explícita de campos proibidos torna a revisão de segurança objetiva em vez de subjetiva.

### Negativas

- **Perde-se poder de diagnóstico** ao não logar parâmetros: uma consulta lenta sem os valores fica mais difícil de reproduzir; mitiga-se pelo id de correlação + id de entidade.
- Risco permanente de vazamento por conveniência — um `ToString()` de entidade ou um log de request "só no dev" pode levar dado clínico ao log. Depende de revisão e de varredura, e a varredura ainda **não existe** no pipeline (lacuna registrada).
- Volume de log cresce com interceptor de comando EF (toda consulta logada); precisa de nível configurável para não poluir o dev.
- Sem dashboard, medir latência/erro/throughput hoje é consulta manual em log — o item [I] da Premissa VI fica cumprido no sentido estrito, não no prático.
- Correlação gerada no navegador pode ser perdida em requisições fora do `HttpClient` tipado; convenção de usar sempre o service de feature (ADR-0003) precisa ser mantida.
- Não há *alerta*: nenhum mecanismo avisa quando a taxa de erro de agendamento sobe — evolução natural depois do primeiro deploy.

## Impactos nas Histórias de Usuário

| HU | Impacto da observabilidade |
|---|---|
| HU-002 | Pedido de recuperação de senha rastreável por correlação (sem registrar o token nem o e-mail em claro) — necessário para provar que o link foi gerado |
| HU-005 | Fila de validação: registro de quem analisou cada cadastro fica como dado de negócio; log não substitui o registro auditable |
| HU-006 | Busca é a leitura mais provável de estourar o limiar de consulta lenta; o interceptor EF dá a evidência para cumprir a Premissa V |
| HU-007 | Conflito entre bloqueio e consultas existentes fica rastreável (critério 3) |
| HU-008 | **Ponto central**: disputa de horário deixa rastro de qual transação violou a restrição (ADR-0005) e qual paciente recebeu o erro — sem expor dado clínico |
| HU-010 | Remarcação que falhou e preservou a consulta original é auditável pela correlação, o que responde à sugestão da HU-010 sobre registro de quem cancelou/quando |
| HU-011 | Envio de e-mail com falha é registrado com id de destinatário e contagem de tentativas (ADR-0009), sem endereço em claro |
| HU-012 / HU-013 / HU-014 | **Restrição forte**: conteúdo clínico, diagnóstico e pedido de exames jamais em log, trace ou métrica; acesso ao prontuário é registrado por id de conta e de prontuário |
| HU-015 | Acesso do titular rastreável sem copiar conteúdo clínico para log |

## Referências

- `docs/engenharia/constitution.md` — Premissa VI ([B] e [I]), Premissas X (limite de tratamento de falha técnica) e IX (varredura no pipeline)
- `AGENTS.md` — LGPD e privacidade clínica
- ADR-0002 (middleware e interceptor EF), ADR-0003 (interceptor de origem), ADR-0005 (violação de restrição), ADR-0009 (worker), ADR-0011 (varredura quando disponível)

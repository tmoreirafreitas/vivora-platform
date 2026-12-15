# ADR-0009: Comunicações — central de notificações persistida no banco + e-mail SMTP com worker in-process

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2/D5)
**Data:** 08/12/2026
**Relacionados:** ADR-0001 (Notifications), ADR-0004 (banco), ADR-0005 (consultas), ADR-0006 (lembrete e fuso), ADR-0007 (e-mail de recuperação), ADR-0008 (falha técnica), ADR-0010 (logs), ADR-0012 (Mailpit)

## Contexto

HU-011 exige dois canais para três eventos: confirmação de agendamento, lembrete de 24 horas e aviso de cancelamento — todos por **e-mail** e por **central de notificações** na plataforma, com a central listando as mensagens em ordem cronológica e com indicação de lida/não lida. A sugestão da própria história pede tratamento e retentativa para falha de envio de e-mail, afirmando que "a central de notificações fica como canal garantido", e pede que o lembrete antigo seja cancelado e reagendado quando a consulta é remarcada (HU-010). Fora de escopo declarado: SMS, push, preferências/opt-out por canal e e-mails institucionais. A HU-002 e a HU-003 dependem do mesmo canal desde cedo, para o e-mail de recuperação de senha, e a HU-005 precisa comunicar o motivo da rejeição ao profissional.

## Problema

Como entregar comunicação confiável sem introduzir infraestrutura que o porte do produto não sustenta — broker de mensagens, serviço de fila, sistema de agendamento externo — garantindo que: (a) a notificação **exista** mesmo se o envio de e-mail falhar; (b) o lembrete de 24h seja disparado sem relógio distribuído e continue correto depois de remarcação e cancelamento; (c) a tentativa de envio não atrase nem atravesse a operação de agendamento; e (d) nada disso viole a Premissa X (falha de SMTP é erro técnico, não exceção no fluxo do usuário) nem a Premissa VI (conteúdo clínico nunca em log)?

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Enviar e-mail de dentro do caso de uso, de forma síncrona** | Nenhum worker; implementação imediata | Rejeitada: latência e falha de SMTP passariam a depender do sucesso do agendamento (HU-008). SMTP fora do ar não pode impedir o paciente de confirmar um horário |
| **Eventos de domínio em memória no mesmo processo** (`in-memory dispatcher`) | Leve, sem tabela | Rejeitada: se o processo cai depois do commit, a comunicação se perde sem rastro; não há retentativa nem estado por destinatário |
| **Broker externo** (RabbitMQ, Redis Streams, Kafka, SQS) | Entrega desacoplada, escala, reordenação | Rejeitada: porte não paga o custo (mais um serviço no ambiente local e na produção, mais um ponto de falha, mais contrato); nenhum requisito de volume no backlog (Premissa II, YAGNI). Revisitável por novo ADR se o volume justificar |
| **Biblioteca de agendamento de jobs** (Hangfire, Quartz) | Retry e recorrência prontos | Rejeitada: exige armazenamento/configuração extra e resolve um problema que uma coluna indexada de vencimento + *polling* resolve no mesmo banco (Premissa II) |
| **Provedor de e-mail por API** (SES, SendGrid, Postmark) | Entregabilidade, métricas de *bounce* | **Adiada**: o acesso a e-mail é uma abstração com implementação SMTP nesta entrega; trocar para API de provedor é mexer no adaptador da `Infrastructure`, sem tocar o domínio. Produção vai exigir relay real (item operacional aberto) |
| **Notificação persistida no banco + worker in-process** — **adotada** | Simplicidade e canal garantido; custo é rodar com o próprio aplicativo | **Adotada** |

## Decisão

Comunicação do VIVORA é feita por **notificações persistidas no PostgreSQL** (canal garantido) mais **e-mail por SMTP**, com um **worker in-process** no mesmo deploy. Sem broker, sem serviço de fila, sem segundo banco.

1. **A notificação é gravada junto do fato de negócio.** Quando Scheduling confirma, cancela ou remarca uma consulta, o caso de uso cria as linhas de notificação **na mesma transação** da mudança de negócio (padrão *outbox* sem broker). Assim, "a consulta aconteceu" e "a comunicação existe" são um só commit — o critério da central de HU-011 não depende de nenhum processo externo estar de pé.
2. **Central de notificações é o canal garantido**: a lista cronológica, com lida/não lida, lê direto a tabela (Premissa V: paginada e ordenada de forma determinística).
3. **E-mail é o canal melhor esforço**: cada notificação tem um ou mais **registros de envio por canal** com estado (`pendente`, `enviado`, `falhou`), contagem de tentativas, última falha e instante da próxima tentativa. Falha de SMTP não desfaz a notificação nem a consulta; é tratada como erro técnico no limite (ADR-0008, Premissa X) e registrada com correlação (ADR-0010) **sem** endereço completo nem conteúdo clínico no log (Premissa VI).
4. **Worker `BackgroundService` no mesmo deployável** do backend, com duas funções: (a) processar envios pendentes com retentativa e *backoff* limitados; (b) disparar lembretes vencidos. Lotes têm tamanho máximo explícito (Premissa V [B]) e a transição de estado é idempotente — reler o mesmo item não duplica envio.
5. **Lembrete de 24h é um campo indexado de vencimento** na notificação, calculado no agendamento a partir do instante UTC da consulta (ADR-0006). **Remarcar re-escreve o vencimento** para o novo horário (HU-010); **cancelar** faz o lembrete pendente deixar de ser disparado. Sem agenda de *timers* em memória: o estado vive no banco e sobrevive a reinício do processo.
6. **Recuperação de senha (HU-002, HU-003) usa este mesmo canal desde a primeira entrega de HU-002**, antes de HU-011 existir: o envio de e-mail de recuperação é uma notificação com vencimento de uso único (ADR-0007), para não criar um segundo mecanismo de e-mail.
7. **Rejeição de cadastro (HU-005) e confirmação de credenciamento** também geram notificação na central; o motivo da rejeição é visível na área do profissional.
8. **Dev local**: SMTP apontado para o **Mailpit** do ADR-0012 (`localhost:1025`, UI em `http://localhost:8025`), que captura sem entregar. Proibido apontar dev para entrega real.
9. **Conteúdo do e-mail** é modelo por evento mantido na `Infrastructure`; o corpo pode conter nome do profissional, data/hora da consulta e o que o destinatário já vê na plataforma — nunca conteúdo clínico (HU-012/HU-013/HU-014) nem credencial.

## Justificativa

Persistir a notificação no mesmo banco e na mesma transação do fato é a forma mais barata de tornar a central de notificações um canal que **nunca perde** o evento — que é justamente a exigência registrada na HU-011 — e transforma o e-mail em uma tentativa re-executável com estado consultável. O worker in-process remove um serviço inteiro do ambiente local e da produção (ADR-0012) porque o volume esperado do VIVORA (consultas por profissional por dia) não justifica fila distribuída; um campo indexado de vencimento com *polling* limitado cobre o lembrete sem scheduler externo. Essa decisão depende diretamente da escolha do monolito (ADR-0001): num sistema distribuído o *outbox* sem broker não existiria.

## Consequências

### Positivas

- HU-011 tem canal garantido mesmo com SMTP fora do ar, e o diagnóstico de "por que o paciente não recebeu" é uma consulta na tabela.
- Lembrete sobrevive a reinício e é corrigido automaticamente pela remarcação — critério explícito da sugestão da HU-011.
- Ambiente local com um só captador de e-mail (Mailpit); nenhum serviço extra para subir (ADR-0012).
- Retentativa e estado por envio são dados, visíveis em tela de suporte e em teste de integração.
- O mesmo mecanismo serve recuperação de senha (HU-002/HU-003) e comunicação de credenciamento (HU-005): um único envio de e-mail no sistema.
- Assinatura de "evento × destinatário × canal" fica documentável como mapa, como pede o plano de execução da HU-011.

### Negativas

- **Uma instância assumida**: com duas instâncias do backend rodando o mesmo worker, o *polling* precisa reivindicar itens com segurança (coluna de bloqueio ou `SKIP LOCKED`). Sem isso há risco de envio duplicado. Na primeira entrega o deploy é de instância única; escalar horizontalmente reabre este ADR.
- Lembrete depende do aplicativo estar de pé: se o processo cair, o lembrete atrasa (compensado pelo *polling* ao subir).
- Entregabilidade de e-mail é problema operacional não resolvido por este ADR: produção precisa de relay SMTP com SPF/DKIM/DMARC; sem isso os e-mails caem em spam. Ficou como item operacional aberto.
- Sem fila, um SMTP lento ocupa o worker e atrasa os demais envios (mitigado por *timeout* e lote limitado).
- Sem SMS, push e sem opt-out por canal (fora de escopo declarado): se o produto mudar, novo ADR.
- A notificação guarda um instantâneo do conteúdo; mudanças posteriores de nome/horário não se refletem em notificações já escritas — é desejável, mas precisa ser entendido como comportamento.
- Exige teste de integração com o worker (cronômetro controlado) — não é trivial de testar em unidade pura (ADR-0011).

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-002 | E-mail de recuperação de senha usa este canal desde a primeira entrega; link único com vencimento (ADR-0007). A sugestão da HU-002 ("o envio de recuperação usa o mesmo canal da HU-011") fica resolvida a favor do reuso |
| HU-003 | Mesmo canal para recuperação do profissional |
| HU-005 | Rejeição gera notificação na central com o motivo; aprovação também comunica (critério 3 de HU-005) |
| HU-008 | Consulta confirmada gera notificação de confirmação (paciente) e aviso ao profissional, gravadas na mesma transação do agendamento |
| HU-009 | Cancelamento pelo profissional gera aviso ao outro lado; a visibilidade na lista do paciente (critério 3) vem da central persistida |
| HU-010 | Cancelar cancela o lembrete pendente; remarcar **re-escreve o vencimento** do lembrete para o novo horário — critério explícito da sugestão da HU-011 e caso de teste obrigatório |
| HU-011 | **Coberta central.** Confirmação (critério 1), lembrete de 24h nos dois lados (critério 2), aviso de cancelamento (critério 3) e central cronológica com lida/não lida (critério 4) — tudo lido/escrito nesta tabela, com retentativa de e-mail e canal garantido |
| HU-012 | Nenhum disparo automático; o registro clínico não pode aparecer no corpo do e-mail (restrição de conteúdo) |
| demais HUs | Nenhum impacto direto |

## Referências

- `docs/produto/historias/HU-011-comunicacoes-de-agendamento.md` — critérios e sugestões (retentativa, reagendamento do lembrete)
- `docs/engenharia/constitution.md` — Premissas V, VI, X (e I para o teste do worker)
- ADR-0001 (Notifications como módulo), ADR-0007 (tokens de recuperação), ADR-0008 (falha de SMTP como erro técnico), ADR-0012 (Mailpit em dev)

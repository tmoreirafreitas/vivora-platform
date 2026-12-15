# [HU-016-desfecho-de-consultas-passadas]

> Backlog: [HU-016-desfecho-de-consultas-passadas](../backlog.md) · Requer: [HU-009-agenda-do-profissional](HU-009-agenda-do-profissional.md)

## História
Como profissional de saúde, quero registrar o desfecho das consultas cujo horário já passou — realizada, falta do paciente ou cancelada —, mesmo depois do expediente, para manter minha agenda fiel ao que de fato aconteceu.

## Critérios de aceitação
- [ ] **Dado** que tenho uma consulta cujo horário já passou e que ainda não tem desfecho, **quando** abro minha agenda, **então** ela continua visível, destacada como "pendente de desfecho".
- [ ] **Dado** que estou na minha agenda, **quando** navego para dias anteriores, **então** vejo todas as consultas daquele dia com o respectivo desfecho — realizada, falta do paciente, cancelada ou pendente —, com as pendentes destacadas.
- [ ] **Dado** que o horário de uma consulta minha já começou, **quando** a marco como realizada ou como falta do paciente, **então** ela assume esse desfecho, o registro de atendimento fica disponível apenas para a realizada e o paciente é avisado na central de notificações — no caso de falta, também por e-mail, com acesso aos meus horários livres para remarcar.
- [ ] **Dado** que uma consulta minha ainda não começou, **quando** tento marcá-la como realizada ou como falta do paciente, **então** a ação não é permitida.
- [ ] **Dado** que o horário de uma consulta minha já passou, **quando** a cancelo, **então** o motivo é obrigatório; com o motivo informado, ela fica cancelada e o paciente é avisado na central e por e-mail, com o motivo e o acesso aos meus horários livres.
- [ ] **Dado** que uma consulta passada está pendente há mais de 7 dias do seu horário, **quando** registro o desfecho, **então** preciso informar o motivo do atraso e o desfecho fica registrado.
- [ ] **Dado** que sou paciente e o horário da minha consulta já passou, **quando** consulto minhas consultas, **então** vejo "aguardando atualização do profissional" enquanto não houver desfecho, e o desfecho registrado depois disso.
- [ ] **Dado** que não sou o profissional responsável pela consulta, **quando** tento registrar seu desfecho, **então** a ação é negada sem revelar que a consulta existe.

## Plano de execução
- **Dependência:** HU-009 (agenda do profissional, com cancelamento e marcação de realizada) entregue.
- **Dados:** novo desfecho "falta do paciente"; motivo do cancelamento após o horário e motivo de atraso no registro; instante de registro do desfecho.
- **Backend:** regras de desfecho pelo horário (realizada e falta só depois do início; cancelamento após o horário só com motivo; motivo de atraso depois de 7 dias), autorizadas pelo profissional responsável; leitura da agenda por período, incluindo o passado; situação "aguardando atualização" na leitura do paciente; avisos na central e por e-mail conforme o desfecho, sem conteúdo clínico no corpo.
- **Frontend:** agenda com navegação para dias anteriores e destaque das pendentes; ações de desfecho na consulta passada, com motivo quando exigido; situação "aguardando atualização do profissional" nas consultas do paciente.
- **Testes:** pendente visível na agenda; navegação pelo passado com todos os desfechos; realizada e falta antes e depois do início; cancelamento após o horário com e sem motivo; registro após 7 dias exige motivo; visão do paciente antes e depois do desfecho; ação negada para quem não é o responsável; avisos enviados por desfecho.
- **Docs:** fluxo da agenda do profissional e dos desfechos; regras de negócio atualizadas (cancelamento após o horário pelo profissional e fim da marcação de realizada em consulta futura).

## Fora de escopo
- Correção de um desfecho já registrado e histórico das alterações (HU-056).
- Lembrete diário e painel de pendências (HU-017).
- Visão operacional do dia (HU-018).
- Marcar nova consulta a partir da consulta passada (HU-022).
- Novo seletor de data e horário no acesso aos horários livres (HU-019, HU-021).
- Confirmação de presença e contagem de faltas por paciente (HU-023).
- Correção de desfecho pelo administrador (HU-058) e restrição por faltas reincidentes (HU-052).

## Sugestões
- No lançamento, todas as consultas antigas que ficaram como agendadas viram "pendentes de desfecho" de uma só vez. Vale decidir se elas aparecem normalmente, se o motivo de atraso é dispensado para elas, ou se recebem um tratamento de transição.
- Hoje é possível marcar como realizada uma consulta futura. Consultas que já estejam nessa situação não serão alteradas, mas vale confirmar se existe alguma na base real antes da entrega.
- O "dia" da agenda deve seguir o fuso do profissional, para que uma consulta tarde da noite não apareça no dia seguinte.
- Quando os dependentes existirem (HU-037), os avisos de desfecho devem ir ao responsável.

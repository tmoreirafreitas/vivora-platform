# [HU-021-cancelamento-com-sugestao-de-horarios]

> Backlog: [HU-021-cancelamento-com-sugestao-de-horarios](../backlog.md) · Requer: [HU-019-escolha-de-data-e-horario](HU-019-escolha-de-data-e-horario.md)

## História
Como profissional de saúde, quero cancelar uma consulta informando o motivo e oferecer ao paciente acesso direto aos meus próximos horários livres, para que ele remarque com facilidade quando eu tiver um imprevisto.

## Critérios de aceitação
- [ ] **Dado** que tenho uma consulta agendada que ainda não começou, **quando** tento cancelá-la sem informar o motivo, **então** o cancelamento não é aceito e a consulta continua agendada.
- [ ] **Dado** que informei o motivo, **quando** confirmo o cancelamento, **então** a consulta fica cancelada, o horário volta a ficar livre e o paciente é avisado por e-mail e na central de notificações, com o motivo e um acesso direto aos meus horários livres.
- [ ] **Dado** que sou o paciente e recebi o aviso, **quando** sigo o acesso direto, **então** abro a escolha de dia e horário daquele profissional, com os horários livres calculados naquele momento.
- [ ] **Dado** que escolhi um novo horário a partir do aviso, **quando** confirmo, **então** uma nova consulta é criada com as mesmas regras de qualquer agendamento, e a consulta cancelada permanece cancelada.
- [ ] **Dado** que sou o paciente, **quando** consulto a consulta cancelada pelo profissional, **então** vejo o motivo informado.
- [ ] **Dado** que não sou o profissional responsável pela consulta, **quando** tento cancelá-la, **então** a ação é negada sem revelar que a consulta existe.

## Plano de execução
- **Dependência:** HU-019 (escolha de dia e horário) entregue.
- **Dados:** motivo do cancelamento feito pelo profissional.
- **Backend:** cancelamento pelo profissional com motivo obrigatório; aviso ao paciente na central e por e-mail com o motivo e o endereço da escolha de horários do profissional; motivo disponível na leitura das consultas do paciente.
- **Frontend:** campo de motivo obrigatório no cancelamento da agenda; motivo exibido nas consultas do paciente; o acesso do aviso abre a escolha de dia e horário do profissional.
- **Testes:** cancelamento com e sem motivo; horário liberado; conteúdo dos avisos nos dois canais; acesso do aviso abrindo a escolha do profissional; novo agendamento a partir do aviso; motivo visível ao paciente; ação negada para quem não é o responsável.
- **Docs:** fluxo da agenda do profissional e das comunicações de agendamento atualizados.

## Fora de escopo
- Lista de horários no corpo do e-mail: o aviso leva à escolha, que mostra os horários do momento.
- Reserva de horário para o paciente afetado ou prioridade na remarcação.
- Ligação entre a consulta cancelada e a nova (a ligação existe só para consultas passadas, na HU-022).
- Motivo no cancelamento feito pelo paciente.
- Cancelamento em lote de um dia inteiro.

## Sugestões
- O cancelamento de consulta já passada (HU-016) também leva o paciente aos horários livres. Vale usar o mesmo acesso direto nos dois avisos, para uma experiência única.
- Abrir a escolha já no primeiro dia com horário livre depois da consulta cancelada é um ganho simples quando o paciente quer remarcar "na mesma semana".
- O motivo é lido pelo paciente. Vale orientar o profissional, na própria tela, a não escrever informação clínica nesse campo, porque ele trafega no e-mail.

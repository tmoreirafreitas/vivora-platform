# [HU-022-nova-consulta-a-partir-de-consulta-passada]

> Backlog: [HU-022-nova-consulta-a-partir-de-consulta-passada](../backlog.md) · Requer: [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md), [HU-019-escolha-de-data-e-horario](HU-019-escolha-de-data-e-horario.md)

## História
Como profissional de saúde, quero marcar uma nova consulta para o paciente a partir de uma consulta passada que não aconteceu, mantendo as duas ligadas, para dar continuidade ao cuidado com o histórico honesto do que ocorreu.

## Critérios de aceitação
- [ ] **Dado** que tenho uma consulta passada com desfecho "falta do paciente" ou "cancelada", **quando** escolho marcar nova consulta a partir dela, **então** abro a escolha de dia e horário com os meus horários livres, sem os limites de horizonte e antecedência mínima da minha janela de agendamento.
- [ ] **Dado** que escolhi um horário livre, **quando** confirmo, **então** a nova consulta nasce confirmada para o mesmo paciente e ele é avisado por e-mail e na central de notificações, recebendo depois o lembrete como em qualquer consulta.
- [ ] **Dado** que a nova consulta foi marcada, **quando** eu ou o paciente abrimos os detalhes de qualquer uma das duas, **então** vemos a ligação entre elas, e o desfecho da consulta de origem continua o mesmo.
- [ ] **Dado** que a consulta passada foi realizada, ainda está pendente de desfecho ou ainda não começou, **quando** a abro, **então** a ação de marcar nova consulta a partir dela não está disponível.
- [ ] **Dado** que o horário escolhido foi ocupado ou o paciente já tem outra consulta nesse horário, **quando** confirmo, **então** recebo o aviso de horário indisponível e nenhuma consulta é criada.
- [ ] **Dado** que não sou o profissional responsável pela consulta de origem, **quando** tento marcar uma nova consulta a partir dela, **então** a ação é negada sem revelar que a consulta existe.

## Plano de execução
- **Dependências:** HU-016 (desfecho de consultas passadas) e HU-019 (escolha de dia e horário) entregues.
- **Dados:** ligação entre a consulta de origem e a nova consulta; indicação de que a nova consulta foi marcada pelo profissional.
- **Backend:** marcação pelo profissional em nome do paciente, permitida só a partir de consulta passada com falta ou cancelamento; só horários livres da grade, com as mesmas garantias de não conflito, sem aplicar a janela de agendamento; confirmação e lembrete como em qualquer agendamento; ligação disponível na leitura das duas consultas, para os dois lados.
- **Frontend:** ação "marcar nova consulta" nos detalhes da consulta passada elegível, usando a escolha de dia e horário; ligação exibida nos detalhes da consulta para profissional e paciente.
- **Testes:** marcação a partir de falta e de cancelada; ação indisponível para realizada, pendente e futura; janela ignorada e grade respeitada; conflito de horário do profissional e do paciente; avisos e lembrete; ligação visível aos dois lados; ação negada para quem não é o responsável.
- **Docs:** fluxo da agenda do profissional atualizado com a nova consulta a partir da passada.

## Fora de escopo
- Retorno a partir de consulta realizada.
- Encaixe fora da grade semanal.
- Aceite prévio do paciente: a consulta nasce confirmada, e o paciente cancela ou remarca como qualquer consulta.
- Agendamento pelo profissional sem consulta de origem.

## Sugestões
- Definir se uma mesma consulta de origem pode originar mais de uma nova consulta (por exemplo, quando a primeira nova também é cancelada) ou se a ligação deve formar uma sequência.
- O retorno após consulta realizada é a continuação natural desta capacidade e pode virar história própria.
- Quando a confirmação de presença (HU-023) existir, a consulta marcada pelo profissional deve passar pelo mesmo lembrete com confirmação, já que o paciente não escolheu o horário.

# [HU-009-agenda-do-profissional]

> Backlog: [HU-009-agenda-do-profissional](../backlog.md) · Requer: [HU-008-agendar-consulta](HU-008-agendar-consulta.md)

## História
Como profissional de saúde, quero visualizar minha agenda e cancelar uma consulta já marcada, comunicando o paciente, para me organizar e liberar horários com clareza.

## Critérios de aceitação
- [x] Dado que tenho consultas marcadas, quando abro minha agenda, então vejo as consultas organizadas por data, com paciente, horário e status.
- [x] Dado que tenho uma consulta futura na agenda, quando a cancelo, então ela fica marcada como cancelada e o horário volta a ficar livre para agendamento.
- [x] Dado que cancelei uma consulta, quando o paciente vê suas consultas, então a consulta aparece como cancelada para ele.
- [x] Dado que tenho uma consulta futura na agenda, quando a marco como realizada, então ela passa ao status de realizada, liberando o registro do atendimento no prontuário.
- [x] Dado que não sou o profissional responsável pela consulta, quando tento cancelá-la ou marcá-la como realizada, então a ação não é permitida.

## Plano de execução
- Dependência: HU-008 (agendamento) entregue.
- Dados: status da consulta (agendada, cancelada, realizada); liberação do horário no cancelamento.
- Backend: casos de uso de listagem da agenda, cancelamento pelo profissional (com liberação do slot) e marcação de realizada, com autorização restrita ao profissional dono da consulta.
- Frontend: agenda do profissional com visão por dia/semana, ações de cancelar (com confirmação) e de marcar como realizada.
- Testes: agenda lista as consultas corretas, cancelamento libera o horário, marcação de realizada habilita o registro posterior, autorização de terceiros negada, paciente enxerga o cancelamento na sua lista.
- Docs: fluxo da agenda e máquina de estados da consulta.

## Fora de escopo
- Cancelamento e remarcação pelo paciente (HU-010).
- Comunicação ativa por e-mail e central de notificações (HU-011) — aqui o paciente vê o cancelamento na sua lista.
- Registro do conteúdo do atendimento (HU-012).
- Reagendamento pelo profissional — produto define remarcação apenas pelo paciente.

## Sugestões
- O "comunicando o paciente" do texto da HU fica dividido: a visibilidade do cancelamento é desta história; a notificação ativa (e-mail + central) é o artefato da HU-011, disparada a partir deste evento — coordenar na implementação.
- Oferecer campo opcional de motivo ao cancelar ajuda o paciente a entender; não definido, ficou fora dos critérios.
- Consultas passadas não canceláveis: confirmar se o profissional pode "cancelar" uma consulta não realizada que já passou, ou se o fluxo correto é marcar realizada.

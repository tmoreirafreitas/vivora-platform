# [HU-010-cancelar-ou-remarcar-consulta]

> Backlog: [HU-010-cancelar-ou-remarcar-consulta](../backlog.md) · Requer: [HU-008-agendar-consulta](HU-008-agendar-consulta.md)

## História
Como paciente, quero cancelar uma consulta ou movê-la para outro horário do mesmo profissional em um único fluxo, para me adaptar sem perder o vínculo com o atendimento.

## Critérios de aceitação
- [x] Dado que tenho uma consulta futura, quando escolho cancelá-la, então ela fica marcada como cancelada e o horário volta a ficar livre.
- [x] Dado que tenho uma consulta futura, quando uso a remarcação e escolho outro horário livre do mesmo profissional, então o horário anterior é liberado e o novo é confirmado na mesma operação — a consulta nunca fica sem horário.
- [x] Dado que o novo horário escolhido foi ocupado por outro paciente durante meu fluxo, quando confirmo a remarcação, então recebo a mensagem de horário indisponível e a consulta original permanece inalterada no horário antigo.
- [x] Dado que o horário da consulta já passou, quando tento cancelar ou remarcar, então a ação não é permitida.
- [x] Dado que cancelei ou remarquei, quando o profissional vê sua agenda, então ele vê a consulta cancelada ou o novo horário.

## Plano de execução
- Dependência: HU-008 (agendamento) entregue.
- Backend: caso de uso de cancelamento pelo paciente (status + liberação do horário) e caso de uso de remarcação executado como operação atômica — libera o slot antigo e garante o novo com a mesma verificação de conflito de horário e de sobreposição do paciente.
- Frontend: opções de cancelar (com confirmação) e remarcar na consulta do paciente; na remarcação, a escolha de horário livre do mesmo profissional em um único fluxo, com estado de erro para horário ocupado.
- Testes: cancelamento libera horário; remarcação bem-sucedida troca os dois lados de uma vez; disputa no novo horário mantém a consulta original intacta; consulta passada bloqueada; visão do profissional atualizada.
- Docs: fluxo de cancelamento/remarcação e atualização da máquina de estados da consulta.

## Fora de escopo
- Cancelamento pelo profissional (HU-009).
- Comunicação ativa por e-mail/notificações (HU-011).
- Remarcar para outro profissional — seria um novo agendamento, não remarcação.
- Política de prazo/antecedência para cancelar — sem regra fixa nesta entrega.

## Sugestões
- Sem prazo de cancelamento definido agora; quando o produto criar a política (ex.: 24h), ela afeta este fluxo e o do profissional.
- Manter registro de quem cancelou e quando em cada consulta — útil para histórico e eventual disputa.

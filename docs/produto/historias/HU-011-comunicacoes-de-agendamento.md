# [HU-011-comunicacoes-de-agendamento]

> Backlog: [HU-011-comunicacoes-de-agendamento](../backlog.md) · Requer: [HU-008-agendar-consulta](HU-008-agendar-consulta.md)

## História
Como paciente ou profissional de saúde, quero receber confirmações, lembretes e avisos de cancelamento por e-mail e na central de notificações da plataforma, para nunca perder ou deixar de atender uma consulta.

## Critérios de aceitação
- [x] Dado que uma consulta foi agendada, quando o agendamento é confirmado, então o paciente recebe e-mail de confirmação e ambos veem a notificação na central da plataforma.
- [x] Dado que uma consulta está marcada para as próximas 24 horas, quando atinge o período de lembrete, então paciente e profissional recebem o lembrete por e-mail e na central de notificações.
- [x] Dado que uma consulta é cancelada por qualquer um dos lados, quando o cancelamento acontece, então o outro lado recebe o aviso por e-mail e na central de notificações.
- [x] Dado que tenho notificações, quando abro a central de notificações, então vejo minhas mensagens em ordem cronológica, com indicação de lida/não lida.

## Plano de execução
- Dependência: HU-008 (agendamento) entregue; eventos de cancelamento vêm de HU-009/HU-010.
- Dados: notificação com evento (confirmação, lembrete, cancelamento), destinatário, canal e status de leitura.
- Backend: geração de notificação nos eventos de agendamento e cancelamento; agendamento do lembrete para 24h antes da consulta; envio de e-mail nos três eventos.
- Frontend: central de notificações acessível para paciente e profissional, com marcação de leitura.
- Testes: eventos geram notificação para os destinatários certos; lembrete disparado na janela de 24h (inclusive para consultas remarcadas); cancelamento avisa o outro lado; central lista e marca leitura.
- Docs: mapa de eventos × destinatários × canais e modelos de e-mail.

## Fora de escopo
- Notificações por SMS ou push.
- Preferências e opt-out por canal — vale tudo que o produto define.
- Comunicação livre entre paciente e profissional (mensagens/chat).
- E-mails institucionais (boas-vindas, marketing).

## Sugestões
- Definir tratamento e retentativa para falha de envio de e-mail — a central de notificações fica como canal garantido.
- O horário do lembrete deve usar o fuso da consulta; confirmar quando a HU-007 definir o fuso da grade.
- Se a consulta for remarcada (HU-010), o lembrete antigo deve ser cancelado e o novo reagendado — cobrir no plano de testes.

# [HU-007-disponibilidade-de-atendimento]

> Backlog: [HU-007-disponibilidade-de-atendimento](../backlog.md) · Requer: [HU-003-cadastro-e-acesso-do-profissional](HU-003-cadastro-e-acesso-do-profissional.md)

## História
Como profissional de saúde, quero publicar minha grade semanal de atendimento e bloquear dias ou horários pontuais, para que meus horários livres apareçam corretamente para os pacientes.

## Critérios de aceitação
- [x] Dado que estou autenticado como profissional, quando publico minha grade semanal com dias e faixas de horário e defino a duração de cada atendimento, então horários livres são gerados a partir dessa grade para os pacientes.
- [x] Dado que minha grade está publicada, quando bloqueio um dia ou horário pontual (folga, feriado), então nenhum agendamento novo é aceito no período bloqueado e o restante da agenda segue normal.
- [x] Dado que o período que quero bloquear já tem consultas marcadas, quando tento bloquear, então sou avisado e preciso cancelar as consultas afetadas antes de concluir o bloqueio.
- [x] Dado que criei um bloqueio pontual, quando o removo, então os horários daquele período voltam a ficar livres.
- [x] Dado que edito minha grade semanal, quando salvo, então os agendamentos futuros passam a seguir a nova grade.

## Plano de execução
- Dependência: HU-003 (cadastro do profissional) entregue.
- Dados: grade semanal recorrente (dias, faixas de horário), duração do atendimento e exceções pontuais (datas/horários bloqueados); geração de horários livres combinando grade, duração e exceções.
- Backend: casos de uso para publicar/editar a grade, criar e remover exceções, e detectar consultas existentes no período de um bloqueio.
- Frontend: tela de grade semanal editável e calendário de exceções, com aviso e orientação quando um bloqueio colidir com consultas marcadas.
- Testes: geração de horários a partir da grade e duração, bloqueio sem consultas, bloqueio com consultas exige cancelamento prévio, remoção de exceção reabre horários, edição de grade vale para o futuro.
- Docs: modelo de dados de disponibilidade e fluxo de publicação.

## Fora de escopo
- Agendamento pelo paciente (HU-008).
- Cancelamento de consultas (HU-009, HU-010).
- Feriados automáticos por região — o profissional bloqueia manualmente.
- Duas ou mais salas/locais de atendimento — produto define um único local por profissional.

## Sugestões
- Confirmar o comportamento esperado quando a grade muda e já existem consultas no novo padrão — recomenda-se preservar as consultas existentes e aplicar a nova grade só a horários ainda livres.
- Definir o fuso/horário de referência da grade.
- Definir por quantos dias à frente os horários são gerados (ex.: grade recorrente "infinita" vs. janela visível).

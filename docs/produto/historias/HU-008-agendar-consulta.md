# [HU-008-agendar-consulta]

> Backlog: [HU-008-agendar-consulta](../backlog.md) · Requer: [HU-006-busca-de-profissionais-por-especialidade](HU-006-busca-de-profissionais-por-especialidade.md), [HU-007-disponibilidade-de-atendimento](HU-007-disponibilidade-de-atendimento.md)

## História
Como paciente, quero escolher um horário livre na agenda de um profissional e tê-lo confirmado no mesmo momento, para garantir meu atendimento sem conflito de horários.

## Critérios de aceitação
- [x] Dado que estou autenticado como paciente e escolho um horário livre do profissional, quando confirmo o agendamento, então a consulta é confirmada imediatamente e o horário deixa de estar livre para outros pacientes.
- [x] Dado que outro paciente ocupou o horário enquanto eu escolhia, quando confirmo, então recebo a mensagem de que o horário não está mais disponível e nenhuma consulta é criada.
- [x] Dado que eu já tenho outra consulta em horário que se sobrepõe ao escolhido, quando confirmo, então o sistema impede o agendamento e explica o conflito.
- [x] Dado que sou um visitante sem login, quando tento agendar, então sou levado ao login/cadastro e nenhuma consulta é criada.
- [x] Dado que o agendamento foi confirmado, quando vejo minhas consultas, então a consulta aparece na minha lista com data, hora e profissional.
- [x] Dado que a consulta foi confirmada, quando qualquer um dos dois lados acessa a consulta, então o vínculo de atendimento entre paciente e profissional já existe, para os fluxos de prontuário.

## Plano de execução
- Dependências: HU-006 (busca e perfil) e HU-007 (disponibilidade publicada) entregues.
- Dados: consulta com paciente, profissional, data/hora e status; vínculo paciente-profissional criado no agendamento; ocupação de horário por consulta.
- Backend: caso de uso de agendamento com confirmação imediata e verificação atômica de dois conflitos — horário do profissional ocupado e sobreposição de agenda do próprio paciente.
- Frontend: calendário de horários livres a partir da disponibilidade, confirmação com estado de erro para horário ocupado, exigência de login para agendar, lista de consultas do paciente.
- Testes: caminho feliz, dois pacientes disputando o mesmo horário (apenas um confirma), paciente com sobreposição bloqueada, visitante bloqueado, vínculo criado.
- Docs: fluxo de agendamento, modelo de consulta/vínculo e contrato da API.

## Fora de escopo
- Cancelamento e remarcação pelo paciente (HU-010) e pelo profissional (HU-009).
- Confirmações, lembretes e avisos por e-mail/notificação (HU-011).
- Pagamento — fora do escopo inicial do produto.
- Aprovação do agendamento pelo profissional — produto define confirmação imediata.

## Sugestões
- Manter sem limite de antecedência por decisão atual; revisar se horários muito próximos (ex.: em menos de 1h) devem ser exibidos diferente.
- Considerar reserva temporária do horário durante o fluxo de confirmação para reduzir a disputa — a concorrência já é coberta pelo critério de conflito, mas a reserva melhora a UX.
- O vínculo criado aqui é a base de permissão do prontuário (HU-013); implementar já com essa semântica.

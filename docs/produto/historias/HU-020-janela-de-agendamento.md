# [HU-020-janela-de-agendamento]

> Backlog: [HU-020-janela-de-agendamento](../backlog.md) · Requer: [HU-007-disponibilidade-de-atendimento](HU-007-disponibilidade-de-atendimento.md)

## História
Como profissional de saúde, quero definir até quando no futuro e com quanta antecedência mínima os pacientes podem agendar comigo, para não ser surpreendido por consultas em cima da hora nem comprometer datas distantes.

## Critérios de aceitação
- [ ] **Dado** que estou na minha disponibilidade, **quando** defino o horizonte de agendamento entre 7 e 180 dias e a antecedência mínima entre 0 e 72 horas cheias, **então** a configuração é salva e passa a valer para os novos agendamentos.
- [ ] **Dado** que informo um horizonte ou uma antecedência fora das faixas permitidas, **quando** salvo, **então** a configuração é recusada com a indicação da faixa válida e a anterior permanece.
- [ ] **Dado** que nunca configurei minha janela, **quando** um paciente consulta meus horários, **então** vale o horizonte de 60 dias e a antecedência mínima de 2 horas.
- [ ] **Dado** que um paciente consulta meus horários, **quando** a lista é exibida, **então** não aparecem horários além do meu horizonte nem horários que começam antes da minha antecedência mínima.
- [ ] **Dado** que um paciente tenta agendar ou remarcar para um horário fora da minha janela, **quando** confirma, **então** a operação é recusada e nenhuma consulta é criada ou alterada.
- [ ] **Dado** que já tenho consultas marcadas, **quando** altero minha janela, **então** nenhuma delas é alterada ou cancelada.

## Plano de execução
- **Dependência:** HU-007 (disponibilidade de atendimento) entregue.
- **Dados:** horizonte de agendamento e antecedência mínima por profissional, com os valores padrão para quem não configurou.
- **Backend:** salvar a janela com validação das faixas, sempre do próprio profissional; o cálculo de horários livres, o agendamento e a remarcação passam a respeitar a janela do profissional em vez do horizonte único atual.
- **Frontend:** campos de horizonte e antecedência na tela de disponibilidade, com as faixas indicadas e os valores atuais.
- **Testes:** salvar dentro e fora das faixas; valores padrão; horários fora da janela ausentes da lista; agendamento e remarcação recusados fora da janela; consultas existentes intactas após a mudança.
- **Docs:** fluxo de disponibilidade e regra de negócio da janela de agendamento.

## Fora de escopo
- Antecedência mínima para o cancelamento pelo paciente.
- Janela diferente por dia da semana ou por período.
- Aplicação da janela às consultas marcadas pelo próprio profissional (HU-022).

## Sugestões
- A antecedência padrão de 2 horas muda o comportamento atual, que hoje aceita qualquer horário futuro. Vale avisar os profissionais já cadastrados sobre o novo padrão na entrega.
- Avaliar se a antecedência mínima deve valer também para o paciente cancelar (por exemplo, "cancelamento até 2 horas antes"). Ela protege o profissional de cancelamentos em cima da hora, mas é uma regra diferente.

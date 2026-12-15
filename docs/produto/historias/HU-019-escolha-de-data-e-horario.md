# [HU-019-escolha-de-data-e-horario]

> Backlog: [HU-019-escolha-de-data-e-horario](../backlog.md) · Requer: [HU-008-agendar-consulta](HU-008-agendar-consulta.md)

## História
Como paciente, quero escolher primeiro o dia e depois o horário livre daquele dia, para encontrar a consulta que me serve sem percorrer listas extensas de horários.

## Critérios de aceitação
- [ ] **Dado** que abro os horários de um profissional, **quando** a tela carrega, **então** vejo uma faixa com 14 dias a partir de hoje, com os dias sem horário livre desabilitados e o primeiro dia com horário livre já selecionado.
- [ ] **Dado** que estou na faixa de dias, **quando** uso as setas, **então** avanço ou volto 14 dias, sem ir antes de hoje nem além do horizonte de agendamento do profissional.
- [ ] **Dado** que escolhi um dia, **quando** os horários aparecem, **então** estão agrupados em manhã (até 12h), tarde (12h às 18h) e noite (a partir de 18h), com até 8 horários visíveis por período.
- [ ] **Dado** que um período do dia escolhido tem mais de 8 horários livres, **quando** aciono "mostrar mais" naquele período, **então** vejo os demais horários desse período, sem alterar os outros.
- [ ] **Dado** que o profissional não tem nenhum horário livre dentro do horizonte de agendamento, **quando** abro seus horários, **então** vejo a indicação de que não há horários disponíveis no momento.
- [ ] **Dado** que escolhi um horário que outra pessoa ocupou enquanto eu decidia, **quando** confirmo o agendamento, **então** recebo o aviso de horário indisponível, nenhuma consulta é criada e os horários do dia são atualizados.
- [ ] **Dado** que estou remarcando uma consulta minha, **quando** escolho o novo horário, **então** uso a mesma escolha de dia e horário, com as mesmas regras.

## Plano de execução
- **Dependência:** HU-008 (agendamento confirmado na escolha) entregue.
- **Backend:** leitura dos dias com horário livre em um intervalo de datas e leitura dos horários livres de um dia, ambas calculadas na consulta, sem estocar horários, e limitadas ao horizonte de agendamento.
- **Frontend:** escolha de dia em faixa de 14 dias com setas e dias sem vaga desabilitados; horários do dia agrupados por período, com "mostrar mais" por período; o mesmo componente substitui a lista atual na página pública do profissional e no fluxo de remarcação.
- **Testes:** dias desabilitados e primeiro dia selecionado; limites das setas (hoje e horizonte); agrupamento por período e "mostrar mais"; ausência total de horários; horário ocupado na confirmação; uso na remarcação.
- **Docs:** fluxos de agendamento e de remarcação atualizados com a nova escolha de dia e horário.

## Fora de escopo
- Horizonte e antecedência configuráveis pelo profissional (HU-020); até lá, vale o horizonte atual, igual para todos.
- Acesso direto aos horários a partir dos avisos de cancelamento (HU-021).
- Calendário mensal.
- Lista de espera por horários mais cedo (HU-054).

## Sugestões
- Hoje os horários são exibidos no fuso de quem acessa. Como o atendimento é presencial, um paciente em outro fuso pode ver o dia e o horário deslocados. Vale decidir se a escolha passa a mostrar o horário local do consultório.
- Abrir a escolha já no dia sugerido pelos links dos avisos (HU-021) é simples de aproveitar quando aquela história for entregue.
- A busca já exibe o "próximo horário livre" de cada profissional. Levar o paciente direto para esse dia na escolha aproveita a mesma informação.

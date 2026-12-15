# [HU-018-agenda-do-dia]

> Backlog: [HU-018-agenda-do-dia](../backlog.md) · Requer: [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md)

## História
Como profissional de saúde, quero uma visão operacional do meu dia com as consultas de hoje, o próximo atendimento e o acesso rápido ao prontuário, para conduzir o expediente sem procurar informação.

## Critérios de aceitação
- [ ] **Dado** que tenho consultas hoje, **quando** abro a agenda do dia, **então** vejo as consultas de hoje em ordem de horário, com paciente, horário e situação — agendada, pendente de desfecho, realizada, falta do paciente ou cancelada —, considerando o dia no meu fuso.
- [ ] **Dado** que tenho consultas hoje ainda não encerradas, **quando** abro a agenda do dia, **então** a consulta em andamento ou, se não houver, a próxima a começar aparece em destaque.
- [ ] **Dado** que estou na agenda do dia, **quando** escolho uma consulta, **então** acesso diretamente o prontuário do paciente e, se a consulta estiver realizada, o registro do atendimento.
- [ ] **Dado** que o horário de uma consulta de hoje já começou, **quando** registro seu desfecho pela agenda do dia, **então** a situação é atualizada na própria visão, com as mesmas regras do registro de desfecho.
- [ ] **Dado** que tenho consultas de dias anteriores aguardando desfecho, **quando** abro a agenda do dia, **então** vejo um aviso com o total dessas pendências e acesso ao painel de pendências.
- [ ] **Dado** que não tenho consultas hoje, **quando** abro a agenda do dia, **então** vejo a indicação de que o dia está livre.
- [ ] **Dado** que sou profissional, **quando** abro a agenda do dia, **então** vejo somente as minhas consultas.

## Plano de execução
- **Dependência:** HU-016 (desfecho de consultas passadas) entregue.
- **Backend:** leitura das consultas do dia corrente do profissional, no fuso dele, com situação e paciente; total de pendências de dias anteriores.
- **Frontend:** agenda do dia como ponto de entrada da área do profissional, com destaque da consulta em andamento ou da próxima, ações de desfecho, acesso ao prontuário e ao registro do atendimento, aviso de pendências anteriores e estado de dia livre.
- **Testes:** ordem e situações das consultas do dia; destaque da consulta em andamento e da próxima; acesso ao prontuário e ao registro; desfecho registrado pela visão do dia; aviso de pendências anteriores; dia livre; isolamento entre profissionais; virada do dia no fuso do profissional.
- **Docs:** fluxo da agenda do dia.

## Fora de escopo
- Indicação de paciente confirmado, que passa a aparecer com a confirmação de presença (HU-023).
- Registro de chegada do paciente.
- Navegação por outros dias e visões semanais, que continuam na agenda (HU-009, HU-016).
- Registro de atendimento em seções e rascunho (HU-030).
- Marcar nova consulta a partir de uma consulta do dia (HU-022).

## Sugestões
- Quando a confirmação de presença (HU-023) for entregue, a agenda do dia é o lugar natural para exibir quem confirmou.
- A agenda do dia tende a ser aberta várias vezes ao longo do expediente. Atualizar a situação sem recarregar a página melhora a experiência, mas não é condição desta entrega.
- No celular, a agenda do dia é a tela com mais chance de uso durante o atendimento. Vale priorizar sua versão compacta.

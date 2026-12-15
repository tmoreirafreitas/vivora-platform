# [HU-035-exames-mais-solicitados]

> Backlog: [HU-035-exames-mais-solicitados](../backlog.md) · Requer: [HU-032-solicitacao-estruturada-de-exames](HU-032-solicitacao-estruturada-de-exames.md)

## História
Como administrador do VIVORA, quero acompanhar os exames mais solicitados por período e especialidade, sem identificar pacientes, para evoluir o catálogo e apoiar análises futuras.

## Critérios de aceitação
- [ ] **Dado** que sou administrador, **quando** escolho um período, **então** vejo os exames mais solicitados nele, do mais para o menos solicitado, com nome, código, categoria e quantidade, em lista paginada.
- [ ] **Dado** que escolhi um período, **quando** filtro por uma especialidade, **então** a contagem considera as solicitações dos profissionais que têm aquela especialidade, e uma solicitação pode ser contada em mais de uma especialidade.
- [ ] **Dado** que estou vendo o relatório, **quando** ele é exibido, **então** nenhuma informação de paciente aparece.
- [ ] **Dado** que não há solicitações no período e filtro escolhidos, **quando** consulto, **então** vejo a indicação de que não há dados.
- [ ] **Dado** que informo um período com fim antes do início, **quando** consulto, **então** a consulta não é feita e vejo a indicação do período válido.
- [ ] **Dado** que não sou administrador, **quando** tento acessar o relatório, **então** o acesso é negado.

## Plano de execução
- **Dependência:** HU-032 (solicitação estruturada de exames) entregue.
- **Backend:** contagem agregada dos exames solicitados por período e, opcionalmente, pela especialidade dos profissionais, feita na consulta ao banco e paginada, sem nenhum dado de paciente; restrita ao administrador.
- **Frontend:** relatório na área do administrador com escolha de período e especialidade, lista ordenada e estado sem dados.
- **Testes:** contagem e ordem por período; filtro por especialidade com profissional de várias especialidades; ausência de dados de paciente; período sem dados; período inválido; acesso negado a quem não é administrador.
- **Docs:** fluxo do relatório de exames mais solicitados.

## Fora de escopo
- Exportação do relatório.
- Gráficos de evolução ao longo do tempo.
- Visão por profissional (HU-047).
- Pedidos antigos em texto livre, que não têm exames do catálogo.

## Sugestões
- Definir se as solicitações revogadas entram na contagem.
- Em especialidades ou períodos com poucas solicitações, uma contagem muito baixa pode permitir deduzir quem foi o paciente; vale ocultar contagens abaixo de um mínimo.
- Um filtro por categoria de exame é simples e ajuda a revisar o catálogo por área.

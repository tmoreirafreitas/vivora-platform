# [HU-057-conflito-de-dependentes]

> Backlog: [HU-057-conflito-de-dependentes](../backlog.md) · Requer: [HU-037-dependentes](HU-037-dependentes.md)

## História
Como administrador do VIVORA, quero resolver cadastros de dependentes em conflito, mantendo ou transferindo o responsável com motivo registrado, para que cada menor tenha um único responsável sem perder seu prontuário.

## Critérios de aceitação
- [ ] **Dado** que sou administrador, **quando** busco um dependente pelo CPF, **então** vejo quem é o responsável atual e o histórico de transferências dele.
- [ ] **Dado** que a comprovação foi feita fora da plataforma, **quando** transfiro o dependente para outra conta de paciente informando o motivo, **então** o dependente, seu prontuário e suas consultas passam ao novo responsável, o anterior perde o acesso e os dois são avisados por e-mail e na central de notificações, sem conteúdo clínico.
- [ ] **Dado** que não informei o motivo, **quando** confirmo a transferência, **então** ela não é feita.
- [ ] **Dado** que a conta de destino não tem os dados complementares completos ou pertence a um menor de idade, **quando** confirmo a transferência, **então** ela não é feita, com a indicação do problema.
- [ ] **Dado** que o dependente tem consultas futuras, **quando** a transferência é concluída, **então** as consultas continuam marcadas e os avisos e lembretes passam a ir ao novo responsável.
- [ ] **Dado** que a transferência foi concluída, **quando** consulto o histórico do dependente, **então** vejo quem transferiu, quando, de qual responsável para qual e o motivo.
- [ ] **Dado** que não sou administrador, **quando** tento transferir um dependente, **então** a ação é negada.

## Plano de execução
- **Dependência:** HU-037 (dependentes) entregue.
- **Dados:** histórico de transferências de responsável, com autor, instante, responsável anterior, novo e motivo.
- **Backend:** busca de dependente pelo CPF; transferência de responsável pelo administrador com motivo obrigatório e conta de destino válida; prontuário, consultas e avisos acompanham o dependente; avisos aos dois responsáveis.
- **Frontend:** busca e tela de transferência de responsável na área do administrador, com o histórico.
- **Testes:** busca pelo CPF; transferência com e sem motivo; conta de destino inválida; prontuário e consultas transferidos; avisos redirecionados; histórico gravado; ação negada a quem não é administrador.
- **Docs:** fluxo de resolução de conflito de dependentes.

## Fora de escopo
- Pedido de suporte aberto pela plataforma (HU-045): o segundo responsável é orientado a procurar o suporte pelos canais existentes.
- Responsáveis compartilhados (HU-044).
- Validação documental da guarda dentro da plataforma.

## Sugestões
- O responsável anterior perde acesso a dados de saúde de uma criança; o aviso a ele precisa ser cuidadoso e indicar como contestar.
- Definir por quanto tempo a comprovação apresentada fora da plataforma deve ser guardada e por quem.
- Conflitos frequentes sobre o mesmo menor costumam envolver disputa de guarda; vale combinar com a área jurídica um procedimento padrão antes de transferir.

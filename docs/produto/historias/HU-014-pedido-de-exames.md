# [HU-014-pedido-de-exames]

> Backlog: [HU-014-pedido-de-exames](../backlog.md) · Requer: [HU-012-registro-de-atendimento](HU-012-registro-de-atendimento.md)

## História
Como profissional de saúde, quero cadastrar pedidos de exames para um paciente que atendo, para registrar e comunicar o que precisa ser investigado no acompanhamento.

## Critérios de aceitação
- [x] Dado que tenho vínculo com o paciente, quando cadastro um pedido de exames em texto livre — exame(s) e instruções —, então o pedido entra no prontuário do paciente identificado por autor e data.
- [x] Dado que um pedido foi salvo, quando outro profissional com vínculo abre o prontuário, então vê o pedido junto do histórico, podendo dar continuidade.
- [x] Dado que não tenho vínculo com o paciente, quando tento cadastrar ou ver pedidos dele, então o acesso é negado.
- [x] Dado que o paciente tem um pedido registrado, quando reviso o histórico, então o pedido aparece em ordem cronológica ao lado dos registros de atendimento.

## Plano de execução
- Dependência: HU-012 (registro no prontuário) entregue — reusa vínculo, prontuário e regras de acesso.
- Dados: pedido de exames com autor, paciente, data, texto livre de exames e instruções, vinculado ao prontuário.
- Backend: caso de uso de criação de pedido com autorização por vínculo; leitura integrada ao histórico do prontuário.
- Frontend: tela de novo pedido acessível a partir do prontuário/consulta, e exibição do pedido no histórico com autor e data.
- Testes: criação com vínculo, negação sem vínculo, integração ao histórico cronológico, visibilidade para outros profissionais vinculados.
- Docs: modelo do pedido no prontuário e regras de acesso.

## Fora de escopo
- Catálogo fixo de exames — descrição é em texto livre nesta entrega.
- Resultado de exame — nenhum fluxo recebe o resultado do exame realizado.
- Ação do paciente sobre o pedido (marcar que realizou, agendar exame).
- Impressão/exportação do pedido em PDF.

## Sugestões
- Confirmar se o pedido nasce sempre de uma consulta realizada (como o registro) ou se pode ser criado a qualquer momento para um paciente vinculado — afetam a navegação.
- Edição/cancelamento de um pedido emitido não definidos; texto editável pelo autor é o caminho simples, mas vale confirmar com o produto.
- "Resultado de exames" é uma capacidade natural de evolução; considerar entrada futura no backlog para fechar o ciclo clínico.

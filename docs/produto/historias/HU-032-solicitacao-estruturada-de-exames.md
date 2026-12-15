# [HU-032-solicitacao-estruturada-de-exames]

> Backlog: [HU-032-solicitacao-estruturada-de-exames](../backlog.md) · Requer: [HU-014-pedido-de-exames](HU-014-pedido-de-exames.md), [HU-031-catalogo-de-exames](HU-031-catalogo-de-exames.md)

## História
Como profissional de saúde, quero solicitar exames selecionando-os do catálogo, com indicação clínica, observações e preparo por exame, para emitir pedidos completos e padronizados.

## Critérios de aceitação
- [ ] **Dado** que tenho vínculo com o paciente, **quando** busco exames por nome ou código, **então** vejo só os exames ativos do catálogo e posso selecionar vários, sem repetir o mesmo exame.
- [ ] **Dado** que selecionei exames, **quando** preencho a solicitação, **então** informo uma indicação clínica para toda a solicitação e, por exame, uma observação opcional e o preparo, que já vem do catálogo e pode ser ajustado.
- [ ] **Dado** que não selecionei nenhum exame ou não informei a indicação clínica, **quando** emito a solicitação, **então** ela não é emitida, com a indicação do que falta.
- [ ] **Dado** que o exame que preciso não está no catálogo, **quando** o procuro, **então** não posso incluí-lo como texto livre e vejo a orientação de pedir a inclusão ao administrador.
- [ ] **Dado** que emiti a solicitação, **quando** ela é salva, **então** não pode mais ser editada e aparece no prontuário do paciente, para ele e para os profissionais com vínculo.
- [ ] **Dado** que sou o autor de uma solicitação emitida, **quando** a revogo informando o motivo, **então** ela continua no prontuário marcada como revogada e o paciente é avisado na central de notificações; sem motivo, a revogação não é aceita.
- [ ] **Dado** que não tenho vínculo com o paciente ou não sou o autor da solicitação, **quando** tento emiti-la ou revogá-la, **então** a ação é negada sem revelar que o paciente ou a solicitação existem.

## Plano de execução
- **Dependências:** HU-014 (pedido de exames) e HU-031 (catálogo de exames) entregues.
- **Dados:** solicitação com indicação clínica e itens ligados aos exames do catálogo, cada um com observação e preparo próprios; situação (emitida ou revogada) com motivo e instante da revogação; pedidos anteriores mantidos como texto livre.
- **Backend:** emissão restrita ao profissional com vínculo, só com exames ativos, sem itens repetidos e com indicação obrigatória; solicitação imutável depois de emitida; revogação pelo autor com motivo e aviso ao paciente; leitura no prontuário de solicitações estruturadas e antigas.
- **Frontend:** seleção de exames com busca no catálogo, indicação clínica, observação e preparo por exame; orientação quando o exame não existe; solicitação emitida somente leitura, com ação de revogar para o autor e marca de revogada no prontuário.
- **Testes:** busca só de ativos; exame repetido; emissão sem exame e sem indicação; preparo vindo do catálogo e ajustado; imutabilidade; revogação com e sem motivo e aviso; pedidos antigos visíveis; ação negada sem vínculo e para quem não é o autor.
- **Docs:** fluxo do pedido de exames atualizado com a solicitação estruturada e a revogação.

## Fora de escopo
- Grupos de exames favoritos (HU-033).
- Documento da solicitação e verificação de autenticidade (HU-034).
- Exame fora do catálogo.
- Conversão dos pedidos antigos em texto livre.

## Sugestões
- Os pedidos antigos em texto livre hoje podem ser editados pelo autor. Vale decidir se continuam editáveis ou se passam a seguir a mesma imutabilidade.
- O motivo da revogação aparece para o paciente; a tela deve orientar o profissional a escrever algo compreensível e sem jargão.
- Uma solicitação com muitos exames pode ser longa no celular; agrupar a seleção pela categoria ajuda a revisar antes de emitir.

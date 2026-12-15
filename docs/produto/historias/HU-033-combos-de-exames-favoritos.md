# [HU-033-combos-de-exames-favoritos]

> Backlog: [HU-033-combos-de-exames-favoritos](../backlog.md) · Requer: [HU-032-solicitacao-estruturada-de-exames](HU-032-solicitacao-estruturada-de-exames.md)

## História
Como profissional de saúde, quero salvar grupos de exames que costumo solicitar juntos e aplicá-los com um clique, para agilizar os pedidos recorrentes.

## Critérios de aceitação
- [ ] **Dado** que sou profissional, **quando** crio um grupo com um nome e exames do catálogo, **então** ele é salvo e fica disponível nas minhas solicitações.
- [ ] **Dado** que crio ou edito um grupo sem nome, sem exames ou com um nome que já uso em outro grupo, **quando** salvo, **então** o grupo não é salvo, com a indicação do que corrigir.
- [ ] **Dado** que estou preenchendo uma solicitação, **quando** aplico um grupo, **então** seus exames entram na solicitação com o preparo do catálogo, sem duplicar os que já estavam selecionados, e posso ajustar tudo antes de emitir.
- [ ] **Dado** que um exame do grupo foi desativado no catálogo, **quando** vejo ou aplico o grupo, **então** o exame aparece sinalizado como indisponível e não entra na solicitação.
- [ ] **Dado** que edito ou excluo um grupo, **quando** salvo, **então** as solicitações já emitidas com ele não mudam.
- [ ] **Dado** que outro profissional tenta ver, aplicar, editar ou excluir um grupo meu, **quando** age, **então** a ação é negada sem revelar que o grupo existe.

## Plano de execução
- **Dependência:** HU-032 (solicitação estruturada de exames) entregue.
- **Dados:** grupo de exames do profissional, com nome único para ele e a lista de exames do catálogo.
- **Backend:** criar, listar, editar e excluir os próprios grupos; leitura do grupo com a situação de cada exame no catálogo.
- **Frontend:** gestão dos grupos; aplicação de um grupo na solicitação com um clique, sem duplicar exames e com sinalização dos indisponíveis.
- **Testes:** criação válida e inválida (nome vazio, sem exames, nome repetido); aplicação sem duplicar; exame desativado não aplicado; edição e exclusão sem efeito nas emitidas; isolamento entre profissionais.
- **Docs:** fluxo do pedido de exames atualizado com os grupos.

## Fora de escopo
- Grupos compartilhados entre profissionais ou sugeridos pela plataforma.
- Indicação clínica e observações salvas no grupo.
- Indicadores dos grupos mais usados (HU-047).

## Sugestões
- Salvar também a observação de cada exame no grupo pode ser útil para quem sempre escreve a mesma orientação; vale ouvir os profissionais antes.
- Criar um grupo a partir de uma solicitação que acabou de ser emitida é o caminho mais natural de descoberta da funcionalidade.

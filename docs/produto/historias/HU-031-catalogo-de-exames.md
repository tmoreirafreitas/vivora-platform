# [HU-031-catalogo-de-exames]

> Backlog: [HU-031-catalogo-de-exames](../backlog.md) · Requer: [HU-005-validacao-de-cadastro-de-profissionais](HU-005-validacao-de-cadastro-de-profissionais.md)

## História
Como administrador do VIVORA, quero manter o catálogo de exames com código de referência, categoria e preparo, para que os profissionais solicitem exames de forma padronizada.

## Critérios de aceitação
- [ ] **Dado** que sou administrador, **quando** incluo um exame com nome, código TUSS, categoria e preparo opcional, **então** ele é salvo e fica disponível para seleção nas solicitações.
- [ ] **Dado** que incluo ou edito um exame sem nome, sem código ou com um código já usado por outro exame, **quando** salvo, **então** a operação não é aceita, com a indicação do que corrigir.
- [ ] **Dado** que estou incluindo ou editando um exame, **quando** escolho a categoria, **então** só posso usar uma das categorias fixas: laboratoriais, imagem, métodos gráficos ou outros.
- [ ] **Dado** que edito um exame, **quando** salvo, **então** a alteração vale para as novas solicitações e as solicitações já emitidas não mudam.
- [ ] **Dado** que desativo um exame, **quando** um profissional busca exames para solicitar, **então** ele não aparece, as solicitações já emitidas continuam intactas e posso reativá-lo depois; um exame que já consta em alguma solicitação só pode ser desativado, nunca excluído.
- [ ] **Dado** que abro o catálogo, **quando** busco por nome ou código e filtro por categoria e situação, **então** vejo os exames correspondentes em lista paginada.
- [ ] **Dado** que não sou administrador, **quando** tento incluir, editar ou desativar um exame, **então** a ação é negada.

## Plano de execução
- **Dependência:** HU-005 (área do administrador) entregue.
- **Dados:** exame com nome, código TUSS único, categoria fixa, preparo e situação (ativo ou inativo); carga inicial com os exames mais comuns.
- **Backend:** inclusão, edição, desativação, reativação e exclusão (só de exame nunca usado) restritas ao administrador; listagem paginada com busca e filtros; leitura dos exames ativos para os profissionais.
- **Frontend:** tela do catálogo de exames na área do administrador, com busca, filtros, formulário de inclusão e edição e ação de desativar e reativar.
- **Testes:** inclusão válida; nome e código ausentes; código duplicado; categoria fora da lista; edição sem efeito nas solicitações emitidas; desativação, reativação e exclusão bloqueada para exame usado; busca e filtros; ação negada a quem não é administrador.
- **Docs:** fluxo do catálogo de exames; glossário com as categorias de exame.

## Fora de escopo
- Importação em massa da tabela TUSS completa.
- Categorias mantidas pelo administrador.
- Preços e cobertura de planos de saúde.
- Sinônimos e nomes alternativos para a busca.

## Sugestões
- A carga inicial precisa ser revista por alguém da área de saúde antes da entrega; o conteúdo do preparo chega ao paciente.
- A tabela TUSS é atualizada periodicamente. Vale combinar quem acompanha essas atualizações e com que frequência.
- A exclusão só faz sentido para corrigir um cadastro errado recém-feito; se ela confundir os administradores, a desativação sozinha basta.

# [HU-006-busca-de-profissionais-por-especialidade]

> Backlog: [HU-006-busca-de-profissionais-por-especialidade](../backlog.md) · Requer: [HU-002-cadastro-e-acesso-do-paciente](HU-002-cadastro-e-acesso-do-paciente.md), [HU-004-perfil-profissional-publico](HU-004-perfil-profissional-publico.md)

## História
Como paciente, quero buscar profissionais por especialidade e refinar por cidade ou região, para encontrar quem atende exatamente o que preciso.

## Critérios de aceitação
- [x] Dado que quero encontrar um profissional, quando busco por uma especialidade do catálogo, então vejo os profissionais validados que a atendem, com especialidades e local de atendimento.
- [x] Dado que vejo resultados de uma especialidade, quando refino por cidade ou região, então permanecem apenas os profissionais com atendimento naquela localidade.
- [x] Dado que um profissional atende várias especialidades, quando busco por qualquer uma delas, então ele aparece nos resultados.
- [x] Dado que um profissional com a especialidade ainda não foi validado pelo administrador, quando busco, então ele não aparece nos resultados.
- [x] Dado que sou um visitante sem login, quando faço uma busca e abro o perfil de um profissional, então posso navegar livremente; o login será exigido apenas para agendar.
- [x] Dado que nenhum profissional atende aos critérios, quando busco, então vejo um estado vazio claro com orientação para ajustar especialidade ou local.

## Plano de execução
- Dependências: HU-002 (conta do paciente) e HU-004 (perfil profissional publicado) entregues.
- Dados: catálogo fixo de especialidades; consulta sobre perfis publicados e validados por especialidade e cidade/região.
- Backend: caso de uso de busca com filtros de especialidade e localidade, restrito a perfis publicados.
- Frontend: tela de busca com seletor de especialidade e filtro de cidade/região, cartões de resultado e página pública de perfil, com estado vazio — experiência fluida e responsiva, como exige o produto.
- Testes: filtro por especialidade, refinamento por localidade, exclusão de não validados, acesso de visitante, estado vazio.
- Docs: fluxo de busca e catálogo de especialidades.

## Fora de escopo
- Exibição de horários livres e agendamento (HU-007, HU-008).
- Outros filtros além de especialidade e cidade/região (nome, distância, preços).
- Ordenação sofisticada de resultados (avaliações, relevância).

## Sugestões
- Definir se o filtro de cidade/região usa lista de localidades ou texto livre — impacta a precisão do refinamento.
- Com muitos resultados, algum critério de ordenação (nome, novidade) precisa ser escolhido; sem definição, manter ordem estável simples.
- A busca aberta a visitantes é uma vitrine: a conversão para cadastro deve aparecer naturalmente nos perfis.

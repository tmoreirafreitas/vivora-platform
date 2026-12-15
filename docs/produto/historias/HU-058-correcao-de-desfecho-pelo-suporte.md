# [HU-058-correcao-de-desfecho-pelo-suporte]

> Backlog: [HU-058-correcao-de-desfecho-pelo-suporte](../backlog.md) · Requer: [HU-056-correcao-de-desfecho-com-historico](HU-056-correcao-de-desfecho-com-historico.md)

## História
Como administrador do VIVORA, quero corrigir o desfecho de uma consulta depois do prazo de correção do profissional, com motivo registrado no histórico, para atender pedidos de suporte sem comprometer a rastreabilidade.

## Critérios de aceitação
- [ ] **Dado** que sou administrador, **quando** busco as consultas de um profissional em uma data, **então** vejo cada consulta com seu desfecho atual e o histórico de alterações.
- [ ] **Dado** que o prazo de correção do profissional já passou, **quando** troco o desfecho de uma consulta informando o motivo, **então** o novo desfecho passa a valer e a alteração entra no histórico com a equipe de suporte como autora, o desfecho anterior e o novo e o motivo.
- [ ] **Dado** que não informei o motivo, **quando** salvo a correção, **então** ela não é aceita e o desfecho anterior permanece.
- [ ] **Dado** que corrigi um desfecho, **quando** o profissional e o paciente abrem os detalhes da consulta, **então** ambos são avisados na central de notificações; o profissional vê a alteração completa e o paciente vê o marco "desfecho corrigido", sem o motivo.
- [ ] **Dado** que não sou administrador, **quando** tento corrigir um desfecho por esta via, **então** a ação é negada.

## Plano de execução
- **Dependência:** HU-056 (correção de desfecho com histórico) entregue.
- **Backend:** busca das consultas de um profissional por data; correção de desfecho pelo administrador fora do prazo do profissional, com motivo obrigatório, gravando o evento no histórico da consulta com a equipe de suporte como autora; avisos na central ao profissional e ao paciente.
- **Frontend:** busca e tela de correção de desfecho na área do administrador, com o histórico da consulta.
- **Testes:** busca por profissional e data; correção fora do prazo com e sem motivo; histórico com autoria do suporte; marcos e avisos para profissional e paciente; ação negada a quem não é administrador.
- **Docs:** fluxo de correção de desfecho atualizado com a correção pelo suporte.

## Fora de escopo
- Correção dentro do prazo do profissional, que continua com ele (HU-056).
- Desfazer um desfecho para "pendente".
- Chamados de suporte dentro da plataforma (HU-045).

## Sugestões
- Definir se o bloqueio da HU-056 vale também aqui: trocar o desfecho de uma consulta realizada que já tem registro de atendimento.
- Corrigir uma consulta de "realizada" para outro desfecho invalida a declaração de comparecimento já emitida (HU-036); vale avisar o paciente disso de forma explícita.
- Muitas correções pelo suporte para o mesmo profissional podem indicar dificuldade de uso ou abuso; vale acompanhar.

# [HU-040-suporte-e-correcoes-administrativas]

> Backlog: [HU-040-suporte-e-correcoes-administrativas](../backlog.md) · Requer: [HU-024-dados-complementares-do-paciente](HU-024-dados-complementares-do-paciente.md), [HU-037-dependentes](HU-037-dependentes.md)

## História
Como administrador do VIVORA, quero corrigir o CPF e a data de nascimento que o usuário não pode alterar sozinho, com motivo registrado, para resolver os pedidos de suporte sem comprometer a integridade dos registros.

## Critérios de aceitação
- [ ] **Dado** que sou administrador, **quando** busco um paciente ou dependente por nome, CPF ou e-mail, **então** vejo seus dados de identificação e o histórico de correções já feitas.
- [ ] **Dado** que encontrei a pessoa, **quando** corrijo o CPF ou a data de nascimento informando o motivo, **então** a correção é salva, registrada no histórico com quem corrigiu, quando, o valor anterior, o novo e o motivo, e o titular — ou o responsável, no caso de dependente — é avisado por e-mail e na central de notificações.
- [ ] **Dado** que não informei o motivo, **quando** salvo a correção, **então** ela não é aceita e os dados anteriores permanecem.
- [ ] **Dado** que o novo CPF é inválido ou já pertence a outra pessoa, **quando** salvo, **então** a correção não é aceita, com a indicação do problema.
- [ ] **Dado** que a correção foi salva, **quando** documentos já emitidos são consultados, **então** eles continuam como foram emitidos, e os novos documentos usam os dados corrigidos.
- [ ] **Dado** que não sou administrador, **quando** tento corrigir a identificação de alguém, **então** a ação é negada.

## Plano de execução
- **Dependências:** HU-024 (CPF e data de nascimento do paciente) e HU-037 (dependentes) entregues.
- **Dados:** histórico de correções de identificação, com autor, instante, valor anterior, valor novo e motivo.
- **Backend:** busca de titulares e dependentes pelo administrador; correção de CPF e data de nascimento com motivo obrigatório e as mesmas validações do cadastro; aviso ao titular ou responsável sem conteúdo clínico.
- **Frontend:** busca e tela de correção de identificação na área do administrador, com o histórico de correções.
- **Testes:** busca por nome, CPF e e-mail; correção com e sem motivo; CPF inválido e já usado; histórico gravado; aviso enviado; documentos emitidos inalterados; ação negada a quem não é administrador.
- **Docs:** fluxo de correção de identificação pelo suporte.

## Fora de escopo
- Resolução de dependentes em conflito (HU-057).
- Correção de desfecho fora do prazo (HU-058).
- Chamados de suporte dentro da plataforma (HU-045).
- Correção de dados que o próprio usuário pode alterar.

## Sugestões
- Corrigir a data de nascimento pode mudar a maioridade: um dependente pode passar a ter 18 anos (entrando na transferência da HU-038) ou um titular pode passar a ser menor. Vale definir o tratamento desses dois casos antes da entrega.
- Quando a transparência de acesso (HU-039) existir, a abertura dos dados pelo suporte deve aparecer para o paciente com o motivo.
- O pedido chega hoje por canais externos; vale registrar na correção uma referência ao pedido de origem, para auditoria.

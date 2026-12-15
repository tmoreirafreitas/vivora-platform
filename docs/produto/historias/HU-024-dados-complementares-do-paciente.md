# [HU-024-dados-complementares-do-paciente]

> Backlog: [HU-024-dados-complementares-do-paciente](../backlog.md) · Requer: [HU-002-cadastro-e-acesso-do-paciente](HU-002-cadastro-e-acesso-do-paciente.md), [HU-008-agendar-consulta](HU-008-agendar-consulta.md)

## História
Como paciente, quero completar e manter atualizados meus dados cadastrais — CPF, RG, telefone, data de nascimento e endereço preenchido a partir do CEP —, para ser corretamente identificado no atendimento e nos documentos emitidos.

## Critérios de aceitação
- [ ] **Dado** que ainda não completei meus dados, **quando** vou confirmar um agendamento, **então** sou levado a informar CPF, telefone, data de nascimento e endereço — o RG é opcional — e, ao salvar, volto ao agendamento do horário escolhido.
- [ ] **Dado** que informo meu CEP, **quando** ele é encontrado, **então** logradouro, bairro, cidade e UF são preenchidos e eu completo número e complemento; se o CEP não for encontrado ou a consulta estiver indisponível, preencho o endereço à mão e salvo normalmente.
- [ ] **Dado** que informo um CPF inválido, um telefone inválido ou uma data de nascimento de quem tem menos de 18 anos, **quando** salvo, **então** os dados não são aceitos, com a indicação do que corrigir — no caso da idade, a orientação de que um menor é cadastrado pelo responsável como dependente.
- [ ] **Dado** que o CPF informado já pertence a outra conta, **quando** salvo, **então** os dados não são aceitos e sou orientado a procurar o suporte, sem revelar qual é a outra conta.
- [ ] **Dado** que meus dados estão completos, **quando** altero telefone, RG ou endereço em meu cadastro, **então** a alteração é salva e passa a valer.
- [ ] **Dado** que meu CPF e minha data de nascimento já foram salvos, **quando** tento alterá-los, **então** a alteração não é permitida e sou orientado a procurar o suporte.

## Plano de execução
- **Dependências:** HU-002 (conta do paciente) e HU-008 (agendamento) entregues.
- **Dados:** CPF (único entre as contas), RG, telefone, data de nascimento e endereço estruturado (CEP, logradouro, número, complemento, bairro, cidade, UF) do paciente.
- **Backend:** salvar e atualizar os dados do próprio paciente, com validação de CPF, telefone e idade mínima; CPF e data de nascimento fixos depois de salvos; agendamento recusado enquanto os dados obrigatórios estiverem incompletos; consulta de endereço pelo CEP.
- **Frontend:** seção de dados complementares em meu cadastro, com preenchimento a partir do CEP e entrada manual quando necessário; interrupção do agendamento para completar os dados e retorno ao horário escolhido.
- **Testes:** agendamento bloqueado sem dados e liberado depois; CEP encontrado, não encontrado e indisponível; CPF, telefone e idade inválidos; CPF já usado; alteração dos campos editáveis; CPF e data de nascimento inalteráveis.
- **Docs:** fluxo do cadastro do paciente e do agendamento atualizados; regra de dados exigidos no agendamento.

## Fora de escopo
- Correção de CPF e data de nascimento pelo suporte (HU-040).
- Dados dos dependentes (HU-037).
- Exibição dos dados ao profissional (HU-025).
- Validação do CPF junto a órgão oficial e confirmação do telefone por código.

## Sugestões
- Pacientes que já têm consultas marcadas não são afetados; os dados passam a ser exigidos no próximo agendamento. Vale confirmar se a remarcação também deve exigi-los ou só o agendamento novo.
- A consulta de CEP é um serviço externo: vale enviar apenas o CEP, nunca dados do paciente.
- Na tela, explicar por que cada dado é pedido (identificação no atendimento e nos documentos) reduz desistência e atende à transparência exigida pela proteção de dados.

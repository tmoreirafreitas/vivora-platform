# [HU-025-dados-cadastrais-do-paciente-para-o-profissional]

> Backlog: [HU-025-dados-cadastrais-do-paciente-para-o-profissional](../backlog.md) · Requer: [HU-024-dados-complementares-do-paciente](HU-024-dados-complementares-do-paciente.md)

## História
Como profissional de saúde, quero ver os dados cadastrais necessários ao atendimento dos pacientes com quem tenho vínculo, para identificá-los e contatá-los sem acessar informações além do necessário.

## Critérios de aceitação
- [ ] **Dado** que tenho vínculo de atendimento com um paciente, **quando** abro seus dados a partir de meus pacientes, do prontuário ou de uma consulta, **então** vejo nome, data de nascimento com a idade, CPF e telefone.
- [ ] **Dado** que estou vendo os dados de um paciente, **quando** a tela é exibida, **então** RG e endereço nunca aparecem.
- [ ] **Dado** que o paciente ainda não completou seus dados, **quando** os abro, **então** vejo os que existem e a indicação "não informado" nos demais.
- [ ] **Dado** que o paciente atualizou o telefone, **quando** abro seus dados, **então** vejo o telefone atual.
- [ ] **Dado** que não tenho vínculo de atendimento com o paciente, **quando** tento ver seus dados, **então** o acesso é negado sem revelar que o paciente existe.

## Plano de execução
- **Dependência:** HU-024 (dados complementares do paciente) entregue.
- **Backend:** leitura dos dados de identificação do paciente para o profissional com vínculo, limitada a nome, data de nascimento, CPF e telefone.
- **Frontend:** bloco de identificação do paciente em meus pacientes, no prontuário e nos detalhes da consulta, com idade calculada e "não informado" nos campos vazios.
- **Testes:** dados exibidos com vínculo; RG e endereço ausentes; campos não informados; telefone atualizado; acesso negado sem vínculo.
- **Docs:** fluxo do histórico clínico do paciente atualizado com os dados de identificação.

## Fora de escopo
- Edição dos dados do paciente pelo profissional.
- Endereço e RG do paciente.
- Contato com o paciente pela plataforma (mensagens).
- Registro dos acessos para o paciente consultar (HU-039).

## Sugestões
- No celular, oferecer o telefone como atalho de ligação poupa tempo na recepção do paciente.
- Quando a transparência de acesso (HU-039) for entregue, a abertura destes dados deve ser registrada como acesso, junto com o prontuário.
- Para dependentes (HU-037), o telefone exibido deve ser o do responsável.

# [HU-026-edicao-de-dados-do-profissional]

> Backlog: [HU-026-edicao-de-dados-do-profissional](../backlog.md) · Requer: [HU-004-perfil-profissional-publico](HU-004-perfil-profissional-publico.md), [HU-005-validacao-de-cadastro-de-profissionais](HU-005-validacao-de-cadastro-de-profissionais.md)

## História
Como profissional de saúde, quero editar meus dados pessoais, profissionais e do local de atendimento — com endereço a partir do CEP e nova validação quando o registro no conselho mudar —, para manter meu perfil correto sem deixar de ser encontrado.

## Critérios de aceitação
- [ ] **Dado** que sou profissional, **quando** altero o telefone do local, minhas especialidades ou o endereço do local de atendimento, **então** a alteração vale imediatamente, sem nova validação.
- [ ] **Dado** que informo o CEP do local, **quando** ele é encontrado, **então** logradouro, bairro, cidade e UF são preenchidos e eu completo número e complemento; se o CEP não for encontrado ou a consulta estiver indisponível, preencho o endereço à mão e salvo normalmente.
- [ ] **Dado** que meu perfil está publicado, **quando** altero meu nome ou meu registro no conselho, **então** a alteração vai para validação do administrador, meu perfil continua na busca com os dados já aprovados e vejo a indicação de alteração em validação.
- [ ] **Dado** que tenho uma alteração em validação, **quando** o administrador a aprova, **então** os novos dados passam a valer no perfil e nos documentos; **quando** a recusa, **então** os dados anteriores permanecem e sou avisado com o motivo.
- [ ] **Dado** que tenho consultas futuras marcadas, **quando** altero o endereço do local, **então** as consultas continuam marcadas e cada paciente afetado é avisado por e-mail e na central de notificações com o novo endereço.
- [ ] **Dado** que deixo vazio um dado obrigatório — nome, registro no conselho, especialidade ou endereço do local —, **quando** salvo, **então** a alteração não é aceita, com a indicação do que falta, e os dados anteriores permanecem.

## Plano de execução
- **Dependências:** HU-004 (perfil do profissional) e HU-005 (validação de cadastro) entregues.
- **Dados:** telefone do local; endereço estruturado do local (CEP, logradouro, número, complemento, bairro, cidade, UF); alteração de nome e registro no conselho pendente de validação, guardada separada dos dados aprovados.
- **Backend:** edição dos dados do próprio profissional; nome e registro no conselho seguem para validação sem tirar o perfil da busca; aprovação aplica e recusa descarta a alteração, com aviso ao profissional; aviso aos pacientes com consulta futura quando o endereço muda; consulta de endereço pelo CEP.
- **Frontend:** tela de edição com dados pessoais, profissionais e do local, preenchimento pelo CEP com entrada manual, indicação de alteração em validação; fila de validação do administrador mostrando o antes e o depois.
- **Testes:** edição imediata dos dados livres; CEP encontrado, não encontrado e indisponível; nome e registro em validação com perfil ainda publicado; aprovação e recusa; aviso aos pacientes com consulta futura; dados obrigatórios ausentes.
- **Docs:** fluxos do perfil público e da validação de profissionais atualizados.

## Fora de escopo
- Troca de e-mail (HU-029) e de senha.
- Mais de um local de atendimento.
- Encerramento da conta do profissional (HU-051).
- Mudança de fuso horário do profissional.

## Sugestões
- Definir se o telefone do local é obrigatório; ele aparece nos documentos emitidos (HU-034).
- Definir o que acontece quando o profissional faz uma nova alteração de nome ou registro enquanto outra ainda está em validação (substitui a pendente ou é bloqueada).
- Uma mudança de cidade tira o profissional das buscas da cidade antiga. Vale deixar isso claro antes de salvar.
- Os endereços já cadastrados em texto livre precisam ser revistos pelo profissional para ganhar o formato com CEP; um aviso na primeira entrada após a entrega ajuda.

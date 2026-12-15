# [HU-037-dependentes]

> Backlog: [HU-037-dependentes](../backlog.md) · Requer: [HU-024-dados-complementares-do-paciente](HU-024-dados-complementares-do-paciente.md)

## História
Como paciente, quero cadastrar meus filhos menores de idade como dependentes e agendar consultas em nome deles, cada um com seu próprio prontuário, para cuidar da saúde da família em uma única conta.

## Critérios de aceitação
- [ ] **Dado** que meus dados complementares estão completos, **quando** cadastro um dependente com nome, data de nascimento e CPF de quem tem menos de 18 anos, **então** ele fica vinculado a mim como único responsável.
- [ ] **Dado** que informo uma data de nascimento de quem já tem 18 anos ou mais, ou um CPF inválido, **quando** salvo, **então** o dependente não é cadastrado — no caso da idade, com a orientação de que ele crie a própria conta.
- [ ] **Dado** que o CPF informado já pertence a outra conta ou a outro dependente, **quando** salvo, **então** o dependente não é cadastrado e sou orientado a procurar o suporte, sem revelar a quem o CPF pertence.
- [ ] **Dado** que tenho dependentes, **quando** confirmo um agendamento, **então** escolho para quem é a consulta — eu ou um dependente — e ela é marcada em nome dele, com os avisos e lembretes chegando para mim.
- [ ] **Dado** que tenho consultas minhas e dos meus dependentes, **quando** abro minhas consultas, **então** vejo para quem é cada uma e posso cancelar ou remarcar as dos dependentes como as minhas.
- [ ] **Dado** que um dependente foi atendido, **quando** abro o prontuário, **então** os registros dele ficam no prontuário próprio dele, separados do meu, e o profissional o vê como paciente, com nome, idade, CPF e o meu telefone de contato.
- [ ] **Dado** que já cadastrei um dependente, **quando** edito seus dados, **então** posso corrigir o nome; CPF e data de nascimento só podem ser alterados pelo suporte.
- [ ] **Dado** que não sou o responsável pelo dependente, **quando** tento ver seus dados, consultas ou prontuário, **então** o acesso é negado sem revelar que o dependente existe.

## Plano de execução
- **Dependência:** HU-024 (dados complementares do paciente) entregue.
- **Dados:** dependente com nome, data de nascimento e CPF (único entre titulares e dependentes), ligado a um único responsável; consulta e prontuário passam a pertencer à pessoa atendida (titular ou dependente), com o responsável como destinatário dos avisos.
- **Backend:** cadastro e edição de dependentes pelo responsável, com validação de idade e de CPF; agendamento, cancelamento e remarcação em nome do dependente; conflito de horário verificado por pessoa atendida; avisos ao responsável; prontuário e dados do dependente acessíveis ao responsável e aos profissionais com vínculo com o dependente.
- **Frontend:** gestão de dependentes em minha conta; escolha de para quem é a consulta no agendamento; identificação da pessoa em minhas consultas e no prontuário; contato do responsável na visão do profissional.
- **Testes:** cadastro válido; idade e CPF inválidos; CPF já usado; agendamento, cancelamento e remarcação em nome do dependente; avisos ao responsável; prontuários separados; visão do profissional; edição só do nome; acesso negado a quem não é o responsável.
- **Docs:** fluxo de dependentes; regras de negócio e glossário com responsável e dependente.

## Fora de escopo
- Transferência da conta quando o dependente completa 18 anos (HU-038).
- Adulto sob cuidado (HU-043) e corresponsável (HU-044).
- Resolução de dependentes em conflito pelo suporte (HU-057).
- Exclusão de dependente.

## Sugestões
- Definir se o responsável pode ter uma consulta própria no mesmo horário da consulta do dependente; na prática, ele costuma acompanhar a criança.
- O cadastro do menor por quem não é seu responsável legal é um risco. Vale um aceite explícito de que o titular é responsável legal pela criança, guardado com data.
- Esta é uma história grande: ela muda a quem pertencem consultas e prontuários. Se a entrega ficar pesada, cadastro e agendamento em nome do dependente podem ser fatiados do prontuário separado, desde que nenhum registro clínico do dependente caia no prontuário do responsável.

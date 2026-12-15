# [HU-039-transparencia-de-acesso-ao-prontuario]

> Backlog: [HU-039-transparencia-de-acesso-ao-prontuario](../backlog.md) · Requer: [HU-015-historico-de-consultas-e-prontuario-do-paciente](HU-015-historico-de-consultas-e-prontuario-do-paciente.md)

## História
Como paciente, quero saber quais profissionais acessaram meu prontuário e meus dados, e quando, para confiar que minhas informações são vistas apenas por quem me atende.

## Critérios de aceitação
- [ ] **Dado** que um profissional abriu meu prontuário, um registro de atendimento, uma solicitação de exames ou meus dados cadastrais, **quando** abro os acessos ao meu prontuário, **então** vejo o nome do profissional, quando o acesso aconteceu e o que foi acessado, do mais recente para o mais antigo, em lista paginada.
- [ ] **Dado** que a equipe de suporte acessou meus dados, **quando** abro a lista, **então** o acesso aparece como "Equipe de suporte VIVORA", com a data, o que foi acessado e o motivo registrado.
- [ ] **Dado** que eu mesmo consultei meu prontuário, **quando** abro a lista, **então** meus próprios acessos não aparecem.
- [ ] **Dado** que ninguém acessou meu prontuário desde o início do registro de acessos, **quando** abro a lista, **então** vejo a indicação de que não há acessos.
- [ ] **Dado** que sou responsável por um dependente, **quando** abro os acessos ao prontuário dele, **então** vejo a lista dele, separada da minha.
- [ ] **Dado** que um acesso foi registrado, **quando** qualquer pessoa tenta alterá-lo ou excluí-lo, **então** isso não é possível.
- [ ] **Dado** que não sou o paciente nem o seu responsável, **quando** tento ver a lista de acessos dele, **então** o acesso é negado sem revelar que o paciente existe.

## Plano de execução
- **Dependência:** HU-015 (histórico e prontuário do paciente) entregue.
- **Dados:** registro de acesso, somente inclusão, com quem acessou (profissional ou equipe de suporte), o paciente, o que foi acessado, o instante e, para o suporte, o motivo.
- **Backend:** gravação do acesso a cada leitura de prontuário, registro de atendimento, solicitação de exames e dados cadastrais feita por profissional ou pelo suporte; listagem paginada só para o paciente e o responsável; sem alteração nem exclusão.
- **Frontend:** tela de acessos ao prontuário em minha conta, com lista, estado vazio e a lista de cada dependente.
- **Testes:** acesso gravado para cada tipo de leitura; acesso do suporte com motivo; acessos do próprio paciente fora da lista; estado vazio; lista do dependente para o responsável; imutabilidade; acesso negado a terceiros.
- **Docs:** fluxo da transparência de acesso; regra de registro de acesso a conteúdo clínico.

## Fora de escopo
- Aviso ao paciente a cada novo acesso.
- Contestação de um acesso pela plataforma.
- Acessos anteriores a esta entrega.
- Relatório de acessos para o administrador.

## Sugestões
- Um profissional abre o prontuário várias vezes durante uma consulta. Agrupar acessos repetidos do mesmo profissional em poucos minutos deixa a lista legível sem esconder nada.
- Definir por quanto tempo os registros de acesso são guardados; a guarda do prontuário segue prazo legal, e os acessos provavelmente devem acompanhar.
- Para o dependente que se tornar titular (HU-038), a lista dele passa a ser só dele, inclusive os acessos do período em que era dependente.

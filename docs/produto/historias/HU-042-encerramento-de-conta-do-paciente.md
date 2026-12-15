# [HU-042-encerramento-de-conta-do-paciente]

> Backlog: [HU-042-encerramento-de-conta-do-paciente](../backlog.md) · Requer: [HU-037-dependentes](HU-037-dependentes.md), [HU-041-exportacao-do-prontuario](HU-041-exportacao-do-prontuario.md)

## História
Como paciente, quero encerrar minha conta, com a retenção apenas do que a lei exige guardar, para exercer meu direito de deixar a plataforma.

## Critérios de aceitação
- [ ] **Dado** que quero encerrar minha conta, **quando** inicio o encerramento, **então** vejo o que será apagado, o que fica guardado por exigência legal e o acesso para baixar meu prontuário antes de prosseguir.
- [ ] **Dado** que tenho dependentes cadastrados, **quando** tento encerrar a conta, **então** o encerramento não é permitido e sou orientado a transferir os dependentes maiores de idade ou procurar o suporte.
- [ ] **Dado** que confirmo o encerramento com a senha errada, **quando** envio, **então** nada acontece com a conta.
- [ ] **Dado** que confirmo o encerramento com minha senha, **quando** ele é registrado, **então** minha conta é desativada na hora — todas as sessões são encerradas, não consigo mais agendar e minhas consultas futuras são canceladas com aviso aos profissionais — e recebo por e-mail a confirmação com o prazo de 7 dias para desistir.
- [ ] **Dado** que pedi o encerramento há menos de 7 dias, **quando** entro de novo na plataforma, **então** o pedido é desfeito e minha conta volta a funcionar, sem que as consultas canceladas voltem.
- [ ] **Dado** que se passaram 7 dias sem desistência, **quando** o prazo termina, **então** meus dados cadastrais e de contato são apagados, o prontuário fica retido pelo prazo legal sem acesso de profissionais nem meu, e recebo um último e-mail confirmando o encerramento.
- [ ] **Dado** que um profissional me atendeu, **quando** tenta abrir meu prontuário ou meus dados depois da desativação, **então** o acesso não é possível.

## Plano de execução
- **Dependências:** HU-037 (dependentes) e HU-041 (exportação do prontuário) entregues.
- **Dados:** situação da conta (ativa, encerramento pendente, encerrada) com o instante do pedido; prontuário retido separado dos dados apagados.
- **Backend:** pedido de encerramento com conferência da senha e bloqueio com dependentes; desativação imediata, cancelamento das consultas futuras com aviso aos profissionais e encerramento das sessões; desistência pela entrada dentro de 7 dias; encerramento definitivo ao fim do prazo, apagando dados cadastrais e de contato e retendo o prontuário sem acesso; e-mails de confirmação e de encerramento.
- **Frontend:** encerramento em minha conta com a explicação do que é apagado e retido, acesso ao download do prontuário, confirmação com senha e mensagem de desistência ao entrar dentro do prazo.
- **Testes:** bloqueio com dependentes; senha errada; desativação com sessões encerradas e consultas canceladas; desistência dentro do prazo sem restaurar consultas; encerramento definitivo após 7 dias; prontuário inacessível para profissionais e para o paciente; e-mails enviados.
- **Docs:** fluxo do encerramento de conta; regras de retenção e apagamento.

## Fora de escopo
- Encerramento da conta do profissional (HU-051).
- Apagamento do prontuário antes do prazo legal.
- Reativação depois de 7 dias.
- Atendimento a pedidos formais de acesso ao prontuário retido.

## Sugestões
- A área jurídica precisa confirmar o prazo legal de guarda do prontuário e quais outros dados (por exemplo, registros de acesso e documentos emitidos) também devem ser retidos.
- Definir se o e-mail fica livre para um novo cadastro após o encerramento definitivo e como evitar que o novo cadastro se ligue ao prontuário retido.
- Documentos já emitidos (solicitações e declarações) continuam circulando; a verificação pública deve seguir respondendo, mas sem revelar que a conta foi encerrada.
- O pedido formal de acesso ao prontuário retido (por exemplo, por ordem judicial) precisará de um procedimento do suporte.

# [HU-029-troca-de-email]

> Backlog: [HU-029-troca-de-email](../backlog.md) · Requer: [HU-028-dispositivos-conectados](HU-028-dispositivos-conectados.md)

## História
Como paciente ou profissional de saúde, quero trocar o e-mail da minha conta com confirmação no novo endereço e aviso no antigo, para manter meu acesso e minhas comunicações sob meu controle.

## Critérios de aceitação
- [ ] **Dado** que estou conectado, **quando** peço a troca informando o novo e-mail e minha senha atual, **então** um link de confirmação válido por 24 horas é enviado ao novo endereço e, até a confirmação, continuo entrando e recebendo comunicações no e-mail atual.
- [ ] **Dado** que informo a senha errada, o mesmo e-mail atual ou um e-mail já usado por outra conta, **quando** peço a troca, **então** o pedido não é aceito, com a orientação do que corrigir.
- [ ] **Dado** que recebi o link no novo e-mail, **quando** o confirmo dentro do prazo, **então** o novo e-mail passa a valer para entrar e para as comunicações, minhas outras sessões são encerradas e o e-mail antigo recebe um aviso da troca com um link para desfazê-la, válido por 7 dias.
- [ ] **Dado** que o link de confirmação venceu ou já foi usado, **quando** o abro, **então** a troca não acontece e sou orientado a pedir de novo.
- [ ] **Dado** que recebi o aviso no e-mail antigo, **quando** uso o link para desfazer dentro de 7 dias, **então** o e-mail antigo volta a valer, todas as sessões da conta são encerradas e sou orientado a redefinir a senha.
- [ ] **Dado** que tenho um pedido de troca pendente, **quando** faço um novo pedido, **então** o link anterior deixa de valer.

## Plano de execução
- **Dependência:** HU-028 (dispositivos conectados, com encerramento das demais sessões) entregue.
- **Dados:** pedido de troca de e-mail com novo endereço, validade e uso; registro da troca concluída com o e-mail anterior e a validade do desfazer.
- **Backend:** pedido de troca com conferência da senha atual e unicidade do e-mail; confirmação pelo novo endereço com encerramento das demais sessões; aviso ao endereço antigo com desfazer por 7 dias, encerrando todas as sessões; links de uso único.
- **Frontend:** troca de e-mail em minha conta para paciente e profissional; telas de confirmação, de desfazer e de link vencido.
- **Testes:** pedido válido e inválido (senha, mesmo e-mail, e-mail em uso); confirmação dentro e fora do prazo; link reutilizado; desfazer dentro e fora dos 7 dias; novo pedido invalida o anterior; sessões encerradas na confirmação e no desfazer.
- **Docs:** fluxo de troca de e-mail e regra de confirmação e desfazer.

## Fora de escopo
- Troca de senha a partir da conta.
- Troca de e-mail pelo suporte.
- Confirmação por código numérico.

## Sugestões
- O aviso ao e-mail antigo não deve conter o novo endereço completo, só uma versão mascarada, para não expor o dado de quem tomou a conta.
- Vale limitar a quantidade de pedidos de troca por período, para evitar envio abusivo de e-mails a endereços de terceiros.
- Recusar um e-mail "já usado por outra conta" confirma que ele está cadastrado. O cadastro já se comporta assim hoje, mas vale reavaliar os dois pontos juntos.

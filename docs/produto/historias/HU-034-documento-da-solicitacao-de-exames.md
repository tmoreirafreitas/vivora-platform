# [HU-034-documento-da-solicitacao-de-exames]

> Backlog: [HU-034-documento-da-solicitacao-de-exames](../backlog.md) · Requer: [HU-024-dados-complementares-do-paciente](HU-024-dados-complementares-do-paciente.md), [HU-026-edicao-de-dados-do-profissional](HU-026-edicao-de-dados-do-profissional.md), [HU-032-solicitacao-estruturada-de-exames](HU-032-solicitacao-estruturada-de-exames.md)

## História
Como paciente, quero baixar a solicitação de exames em um documento de layout profissional, separado por tipo de exame e com autenticidade verificável por quem o recebe, para realizar os exames sem precisar voltar ao consultório.

## Critérios de aceitação
- [ ] **Dado** que tenho uma solicitação de exames emitida para mim, **quando** a baixo, **então** recebo um documento com a identidade do VIVORA contendo meu nome, CPF e data de nascimento; o nome do profissional, conselho e registro, endereço e telefone do local; a data de emissão; a indicação clínica; e cada exame com código, observação e preparo.
- [ ] **Dado** que a solicitação tem exames de categorias diferentes, **quando** baixo o documento, **então** cada categoria fica em uma página própria, completa, para que eu entregue a cada serviço só o que lhe cabe.
- [ ] **Dado** que baixei o documento, **quando** alguém lê o código ou o QR impresso nele na página pública de verificação, sem entrar na plataforma, **então** vê se a solicitação é válida ou revogada, a data de emissão, o profissional com o registro no conselho, as iniciais do paciente e a lista de exames — sem a indicação clínica nem os dados completos do paciente.
- [ ] **Dado** que o código consultado não existe, **quando** a verificação é feita, **então** vejo apenas que o documento não foi encontrado.
- [ ] **Dado** que baixo de novo a mesma solicitação, **quando** o documento é gerado, **então** ele tem o mesmo conteúdo e o mesmo código de verificação.
- [ ] **Dado** que sou o profissional autor, **quando** baixo a solicitação que emiti, **então** recebo o mesmo documento que o paciente.
- [ ] **Dado** que não sou o paciente nem o autor da solicitação, **quando** tento baixá-la, **então** o acesso é negado sem revelar que a solicitação existe.

## Plano de execução
- **Dependências:** HU-024 (dados do paciente), HU-026 (dados do profissional e do local) e HU-032 (solicitação estruturada) entregues.
- **Dados:** código de verificação único e não adivinhável por solicitação, criado na emissão.
- **Backend:** geração do documento a partir da solicitação emitida, com uma página por categoria e o código e QR em cada página, restrita ao paciente e ao autor; página pública de verificação que revela só o conjunto mínimo definido e a situação de válida ou revogada.
- **Frontend:** ação de baixar o documento nas solicitações do paciente e do profissional; página pública de verificação com a identidade do VIVORA.
- **Testes:** conteúdo do documento; separação por categoria; verificação de solicitação válida, revogada e inexistente, sem dados além do mínimo; mesmo documento em downloads repetidos; acesso do autor; acesso negado a terceiros.
- **Docs:** fluxo do documento e da verificação de autenticidade.

## Fora de escopo
- Assinatura digital com certificado (HU-048).
- Envio do documento por e-mail: conteúdo clínico não trafega no e-mail.
- Atestado e receituário (HU-049, HU-050).
- Documento para pedidos antigos em texto livre, anteriores ao catálogo.

## Sugestões
- Definir se uma solicitação revogada ainda pode ser baixada pelo paciente (com a marca de revogada) ou se o download deixa de ser oferecido.
- Definir se outros profissionais com vínculo também podem baixar o documento, já que veem a solicitação no prontuário.
- A página pública de verificação precisa de proteção contra varredura de códigos, já que revela a lista de exames.
- O documento será impresso e lido por terceiros: vale validá-lo com um laboratório real antes da entrega.

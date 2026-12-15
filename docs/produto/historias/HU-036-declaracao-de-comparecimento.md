# [HU-036-declaracao-de-comparecimento]

> Backlog: [HU-036-declaracao-de-comparecimento](../backlog.md) · Requer: [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md), [HU-034-documento-da-solicitacao-de-exames](HU-034-documento-da-solicitacao-de-exames.md)

## História
Como paciente, quero emitir uma declaração de comparecimento de uma consulta realizada, para comprovar minha presença no trabalho ou na escola.

## Critérios de aceitação
- [ ] **Dado** que tenho uma consulta com desfecho "realizada", **quando** emito a declaração, **então** recebo um documento com a identidade do VIVORA contendo meu nome e CPF, a data e o horário de início e fim da consulta, o nome do profissional com o registro no conselho, o endereço do local e a data de emissão — sem nenhuma informação clínica.
- [ ] **Dado** que a consulta está agendada, pendente de desfecho, cancelada ou com falta do paciente, **quando** a abro, **então** a emissão da declaração não está disponível.
- [ ] **Dado** que emiti a declaração, **quando** alguém lê o código ou o QR impresso nela na página pública de verificação, **então** vê se ela é válida, a data e o horário da consulta, o profissional e as iniciais do paciente.
- [ ] **Dado** que o desfecho da consulta foi corrigido depois para outro que não "realizada", **quando** a declaração é verificada, **então** ela aparece como inválida.
- [ ] **Dado** que emito de novo a declaração da mesma consulta, **quando** o documento é gerado, **então** ele tem o mesmo conteúdo e o mesmo código de verificação.
- [ ] **Dado** que não sou o paciente da consulta, **quando** tento emitir a declaração, **então** o acesso é negado sem revelar que a consulta existe.

## Plano de execução
- **Dependências:** HU-016 (desfecho "realizada") e HU-034 (documento com verificação pública de autenticidade) entregues.
- **Dados:** código de verificação da declaração por consulta, criado na primeira emissão.
- **Backend:** geração da declaração só para consulta realizada e só para o próprio paciente; verificação pública que considera o desfecho atual da consulta.
- **Frontend:** ação de emitir a declaração nas consultas realizadas do histórico do paciente; declaração na página pública de verificação.
- **Testes:** conteúdo sem informação clínica; emissão indisponível para cada desfecho que não seja realizada; verificação válida e inválida após correção de desfecho; mesmo documento em emissões repetidas; acesso negado a terceiros.
- **Docs:** fluxo da declaração de comparecimento.

## Fora de escopo
- Declaração para acompanhante.
- Atestado de afastamento (HU-049).
- Declaração emitida pelo profissional.

## Sugestões
- O registro no conselho pode revelar a área do atendimento (por exemplo, psicologia). Vale confirmar se isso é aceitável ou se a declaração deve trazer só o nome do profissional e do local.
- O horário de fim é o previsto na agenda, não o real. Vale deixar isso claro no texto da declaração.
- Quando os dependentes existirem (HU-037), o responsável deve poder emitir a declaração da consulta do dependente — inclusive como acompanhante.

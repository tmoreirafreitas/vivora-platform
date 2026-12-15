# [HU-056-correcao-de-desfecho-com-historico]

> Backlog: [HU-056-correcao-de-desfecho-com-historico](../backlog.md) · Requer: [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md)

## História
Como profissional de saúde, quero corrigir um desfecho registrado por engano dentro do prazo, com o motivo e o histórico das alterações preservados, para manter a agenda correta sem perder a rastreabilidade.

## Critérios de aceitação
- [ ] **Dado** que registrei o desfecho de uma consulta cujo horário foi há no máximo 7 dias, **quando** o troco por outro desfecho informando o motivo, **então** o novo desfecho passa a valer e a alteração fica no histórico da consulta, com quem alterou, quando, de qual desfecho para qual e o motivo.
- [ ] **Dado** que estou corrigindo um desfecho, **quando** não informo o motivo, **então** a correção não é aceita e o desfecho anterior permanece.
- [ ] **Dado** que já se passaram mais de 7 dias do horário da consulta, **quando** tento corrigir seu desfecho, **então** a correção não é permitida e sou orientado a procurar o suporte.
- [ ] **Dado** que a consulta foi marcada como realizada e já tem registro de atendimento salvo, **quando** tento trocar o desfecho, **então** a correção não é permitida.
- [ ] **Dado** que sou o profissional responsável, **quando** abro os detalhes da consulta, **então** vejo o histórico completo, com os motivos de cada alteração.
- [ ] **Dado** que sou o paciente, **quando** abro os detalhes da consulta, **então** vejo os marcos — agendada, remarcada, desfecho registrado e corrigido —, sem os motivos internos, e sou avisado na central de notificações quando o desfecho é corrigido.
- [ ] **Dado** que não sou o profissional responsável pela consulta, **quando** tento corrigir seu desfecho, **então** a ação é negada sem revelar que a consulta existe.

## Plano de execução
- **Dependência:** HU-016 (registro de desfecho de consultas passadas) entregue.
- **Dados:** histórico de eventos da consulta (agendamento, remarcação, desfecho e correção), com autor, instante, estado anterior e novo e motivo; consultas anteriores a esta entrega mostram os marcos que já é possível reconstituir.
- **Backend:** correção de desfecho autorizada pelo profissional responsável, restrita a 7 dias do horário da consulta, com motivo obrigatório e bloqueada quando há registro de atendimento; gravação do evento a cada agendamento, remarcação, desfecho e correção; leitura do histórico completo para o profissional e dos marcos para o paciente; aviso de correção na central.
- **Frontend:** ação de corrigir desfecho com motivo nos detalhes da consulta, indisponível fora do prazo ou com registro de atendimento; histórico completo para o profissional; marcos para o paciente.
- **Testes:** correção dentro e fora do prazo; correção sem motivo; bloqueio com registro de atendimento; histórico completo para o profissional e marcos sem motivo para o paciente; aviso de correção; ação negada para quem não é o responsável.
- **Docs:** fluxo de correção de desfecho e regra da janela de 7 dias.

## Fora de escopo
- Correção depois de 7 dias, que fica com o administrador (HU-058).
- Desfazer um desfecho para "pendente".
- Exclusão ou edição de eventos do histórico.
- Aviso por e-mail da correção (somente central de notificações).

## Sugestões
- Um desfecho registrado com atraso, depois dos 7 dias, já nasce sem possibilidade de correção pelo profissional. Vale deixar isso explícito no momento do registro tardio, para evitar surpresa.
- Corrigir de "cancelada" para "realizada" ou "falta" não volta a ocupar o horário nem reenvia o aviso de cancelamento. Vale confirmar se o paciente precisa de uma mensagem específica nesse caso.
- Muitas correções seguidas sobre a mesma consulta podem indicar uso indevido. Uma visão agregada para o administrador pode ser útil no futuro.

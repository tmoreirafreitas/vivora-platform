# [HU-023-confirmacao-de-presenca]

> Backlog: [HU-023-confirmacao-de-presenca](../backlog.md) · Requer: [HU-011-comunicacoes-de-agendamento](HU-011-comunicacoes-de-agendamento.md), [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md)

## História
Como paciente, quero confirmar minha presença ou avisar que não poderei comparecer a partir do lembrete da consulta, para liberar o horário a tempo e dar previsibilidade ao profissional.

## Critérios de aceitação
- [ ] **Dado** que recebi o lembrete de uma consulta agendada, **quando** o abro por e-mail ou pela central de notificações, **então** ele oferece "confirmar presença" e "não poderei comparecer"; pelo e-mail, o acesso me leva à consulta na plataforma, pedindo que eu entre antes se não estiver conectado.
- [ ] **Dado** que o lembrete da consulta já foi enviado, **quando** abro a consulta em minhas consultas, **então** as mesmas duas ações estão disponíveis ali.
- [ ] **Dado** que confirmo presença, **quando** a confirmação é registrada, **então** a consulta aparece como confirmada para mim e para o profissional, na agenda e na agenda do dia, sem mudar o horário.
- [ ] **Dado** que aviso que não poderei comparecer, mesmo depois de ter confirmado, **quando** confirmo o aviso, **então** a consulta é cancelada por mim, o horário volta a ficar livre e o profissional é avisado por e-mail e na central, como em qualquer cancelamento pelo paciente.
- [ ] **Dado** que o horário da consulta já começou ou ela não está mais agendada, **quando** tento confirmar presença ou avisar ausência, **então** a ação não é permitida e vejo a situação atual da consulta.
- [ ] **Dado** que não respondi ao lembrete, **quando** chega o horário da consulta, **então** ela segue agendada normalmente, sem cancelamento automático.
- [ ] **Dado** que sou o profissional, **quando** vejo uma consulta na agenda, **então** sei se o paciente confirmou presença e quantas faltas ele já teve comigo.
- [ ] **Dado** que não sou o paciente da consulta, **quando** tento confirmá-la ou avisar ausência, **então** a ação é negada sem revelar que a consulta existe.

## Plano de execução
- **Dependências:** HU-011 (lembretes por e-mail e na central) e HU-016 (desfecho "falta do paciente") entregues.
- **Dados:** confirmação de presença da consulta, com o instante da confirmação.
- **Backend:** confirmação de presença pelo paciente, permitida a partir do envio do lembrete e até o início da consulta; aviso de ausência reaproveitando o cancelamento pelo paciente; situação de confirmação e total de faltas do paciente com aquele profissional na leitura da agenda e da agenda do dia.
- **Frontend:** ações no lembrete da central e em minhas consultas; acesso do e-mail levando à consulta após a entrada; indicação de "confirmada" e do total de faltas na agenda e na agenda do dia.
- **Testes:** confirmação dentro e fora do período permitido; ausência cancelando e liberando o horário; ausência depois de confirmar; consulta sem resposta segue agendada; situação e faltas visíveis ao profissional, contando só as faltas com ele; acesso pelo e-mail exigindo entrada; ação negada para quem não é o paciente.
- **Docs:** fluxo das comunicações de agendamento e da agenda do profissional atualizados.

## Fora de escopo
- Confirmação com um clique, sem entrar na plataforma.
- Cancelamento automático de consulta sem confirmação.
- Lembretes adicionais ou por outros canais (SMS, aplicativos de mensagem).
- Faltas do paciente com outros profissionais.
- Restrição de agendamento por faltas reincidentes (HU-052).

## Sugestões
- Consultas marcadas a menos de 24 horas recebem o lembrete logo após o agendamento; nesses casos a confirmação fica disponível desde o início. Vale confirmar se isso faz sentido para o paciente que acabou de agendar.
- Avaliar se o paciente pode confirmar antes do lembrete, a qualquer momento, em minhas consultas.
- Um motivo opcional no aviso de ausência ajudaria o profissional, mas não é necessário para liberar o horário.
- Quando os dependentes existirem (HU-037), o lembrete e a confirmação ficam com o responsável.

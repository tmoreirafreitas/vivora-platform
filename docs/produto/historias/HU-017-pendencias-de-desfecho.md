# [HU-017-pendencias-de-desfecho]

> Backlog: [HU-017-pendencias-de-desfecho](../backlog.md) · Requer: [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md)

## História
Como profissional de saúde, quero ser lembrado e ver em um painel as consultas que ainda aguardam desfecho, para não deixar nenhum atendimento sem registro.

## Critérios de aceitação
- [ ] **Dado** que tenho consultas aguardando desfecho e hoje tenho expediente na minha grade, **quando** se passam 30 minutos do fim do último bloco de atendimento do dia, **então** recebo um lembrete na central de notificações e por e-mail com o total de pendências, destacando as de hoje, e o acesso ao painel — sem nome de paciente nem conteúdo clínico.
- [ ] **Dado** que não tenho nenhuma consulta aguardando desfecho, **quando** chega o momento do lembrete, **então** nenhum lembrete é enviado.
- [ ] **Dado** que hoje não tenho expediente — sem grade no dia ou com o dia inteiro bloqueado —, **quando** o dia termina, **então** nenhum lembrete é enviado e as pendências continuam no painel.
- [ ] **Dado** que tenho consultas aguardando desfecho, **quando** abro o painel de pendências, **então** vejo cada uma com paciente, data e horário e há quantos dias aguarda, ordenadas por data, com acesso direto ao registro do desfecho.
- [ ] **Dado** que registrei o desfecho de uma consulta pendente, **quando** volto ao painel, **então** ela não aparece mais e o total de pendências diminui.
- [ ] **Dado** que não tenho pendências, **quando** abro o painel, **então** vejo a indicação de que não há consultas aguardando desfecho.
- [ ] **Dado** que sou profissional, **quando** recebo o lembrete ou abro o painel, **então** vejo somente as minhas consultas, nunca as de outro profissional.

## Plano de execução
- **Dependência:** HU-016 (desfecho de consultas passadas, com a situação "pendente de desfecho") entregue.
- **Dados:** controle do último lembrete enviado por profissional e dia, para que nenhum seja enviado em duplicidade.
- **Backend:** leitura paginada das pendências do profissional; cálculo do fim do expediente do dia a partir da grade e das exceções, no fuso do profissional; rotina que envia o lembrete 30 minutos depois do último bloco, na central e por e-mail, apenas quando há pendências.
- **Frontend:** painel de pendências no painel inicial do profissional, com contagem, lista paginada, estado vazio e acesso ao registro do desfecho.
- **Testes:** lembrete com pendências, sem pendências e em dia sem expediente; momento do envio relativo ao último bloco, inclusive com exceção no dia; envio único por dia; painel com lista, estado vazio e saída do item após o desfecho; isolamento entre profissionais.
- **Docs:** fluxo do lembrete e do painel de pendências; nova comunicação na relação de avisos.

## Fora de escopo
- Escolha do horário do lembrete pelo profissional.
- Lembrete em dias sem expediente.
- Registro do desfecho em lote, várias consultas de uma vez.
- Visão do dia corrente (HU-018).

## Sugestões
- Quando uma exceção encurta o dia (por exemplo, bloqueio da tarde), o lembrete deve seguir o expediente efetivo, e não a grade padrão. Vale confirmar esse comportamento ao validar a entrega.
- Um profissional que passa semanas sem expediente (férias) não recebe lembrete nesse período. Se isso incomodar, um lembrete semanal de pendências antigas pode entrar depois.
- Registrar desfechos em lote a partir do painel pode acelerar bastante o fim do expediente. Vale observar o uso antes de propor.

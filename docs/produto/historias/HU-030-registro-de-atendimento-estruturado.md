# [HU-030-registro-de-atendimento-estruturado]

> Backlog: [HU-030-registro-de-atendimento-estruturado](../backlog.md) · Requer: [HU-012-registro-de-atendimento](HU-012-registro-de-atendimento.md), [HU-016-desfecho-de-consultas-passadas](HU-016-desfecho-de-consultas-passadas.md)

## História
Como profissional de saúde, quero registrar o atendimento em seções de subjetivo, objetivo, avaliação e plano, com o rascunho preservado enquanto escrevo, para documentar com clareza e sem perder conteúdo em uma interrupção.

## Critérios de aceitação
- [ ] **Dado** que tenho uma consulta realizada sem registro de atendimento, **quando** abro o registro, **então** escrevo em quatro seções: subjetivo, objetivo, avaliação e plano.
- [ ] **Dado** que estou escrevendo, **quando** paro de digitar, **então** o rascunho é salvo automaticamente na plataforma e vejo a indicação de quando foi salvo pela última vez.
- [ ] **Dado** que fui interrompido, **quando** reabro o registro daquela consulta, em qualquer dispositivo, **então** retomo o rascunho exatamente como estava.
- [ ] **Dado** que existe um rascunho, **quando** outro profissional com vínculo ou o paciente consultam o prontuário, **então** o rascunho não aparece para eles.
- [ ] **Dado** que nenhuma seção está preenchida, **quando** tento salvar o registro, **então** ele não é salvo e o rascunho permanece; com ao menos uma seção preenchida, o registro é salvo, aparece no prontuário organizado pelas seções e o rascunho deixa de existir.
- [ ] **Dado** que edito um registro meu já salvo, **quando** altero as seções, **então** a edição também é preservada como rascunho e o registro visível no prontuário só muda quando salvo.
- [ ] **Dado** que existem registros feitos antes desta entrega, **quando** o prontuário é consultado, **então** eles continuam exibidos como texto livre, sem conversão.

## Plano de execução
- **Dependências:** HU-012 (registro de atendimento) e HU-016 (desfecho de consultas passadas) entregues.
- **Dados:** registro de atendimento em quatro seções; rascunho por consulta e autor, separado do registro salvo; registros anteriores mantidos como texto livre.
- **Backend:** salvar e ler o rascunho, sempre do próprio autor; salvar o registro com ao menos uma seção preenchida, descartando o rascunho; leitura do prontuário com registros em seções e em texto livre, nunca expondo rascunhos.
- **Frontend:** editor com as quatro seções, salvamento automático do rascunho com indicação do último salvamento, retomada ao reabrir; exibição por seções no prontuário do profissional e do paciente.
- **Testes:** escrita nas quatro seções; salvamento automático e retomada em outra sessão; rascunho invisível a terceiros e ao paciente; salvar vazio e com uma seção; edição preservada como rascunho; registros antigos em texto livre.
- **Docs:** fluxo do registro de atendimento atualizado.

## Fora de escopo
- Sinais vitais e diagnóstico codificado (HU-046).
- Modelos de texto e preenchimento por voz.
- Histórico de versões do registro.
- Uso pelo celular durante a consulta (HU-055).

## Sugestões
- Definir se o profissional pode descartar um rascunho e o que acontece com rascunhos abandonados por muito tempo — eles são conteúdo clínico guardado.
- Com dois dispositivos abertos no mesmo registro, o último a salvar sobrescreve o rascunho. Vale avisar quando o rascunho foi alterado em outro lugar.
- Rótulos das seções em linguagem simples para o paciente ("o que você relatou", "o que foi examinado", "avaliação", "plano") tornam o prontuário compreensível para quem não é da área.

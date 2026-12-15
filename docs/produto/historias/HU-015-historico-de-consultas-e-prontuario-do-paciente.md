# [HU-015-historico-de-consultas-e-prontuario-do-paciente]

> Backlog: [HU-015-historico-de-consultas-e-prontuario-do-paciente](../backlog.md) · Requer: [HU-012-registro-de-atendimento](HU-012-registro-de-atendimento.md)

## História
Como paciente, quero consultar meu histórico de consultas e as informações registradas no meu prontuário, para acompanhar meu cuidado e saber exatamente o que foi registrado sobre mim.

## Critérios de aceitação
- [x] Dado que estou autenticado como paciente, quando abro meu histórico, então vejo minhas consultas em ordem cronológica — agendadas, realizadas e canceladas — com data, horário e profissional.
- [x] Dado que há registros de atendimento feitos sobre mim, quando abro meu prontuário, então vejo tudo o que foi registrado: registros clínicos e pedidos de exames, com autor e data.
- [x] Dado que sou terceiro sem vínculo — outro paciente ou profissional sem atendimento comigo —, quando tento acessar meu histórico ou prontuário, então o acesso é negado.
- [x] Dado que abro uma consulta realizada no meu histórico, quando vejo os detalhes, então vejo os registros daquele atendimento e os pedidos a ele relacionados.

## Plano de execução
- Dependência: HU-012 (registro de atendimento) entregue; pedidos entram quando existir a HU-014.
- Backend: casos de uso de leitura do histórico de consultas e do prontuário completo pelo próprio paciente, com autorização restrita ao titular.
- Frontend: tela de histórico de consultas com status e filtros simples, e tela do prontuário com registros e pedidos em ordem cronológica — experiência fluida e legível para quem não é profissional de saúde.
- Testes: titular vê histórico e prontuário completo; terceiros bloqueados; detalhes da consulta exibem registros relacionados.
- Docs: fluxo de acesso do titular aos próprios dados (LGPD).

## Fora de escopo
- Edição ou contestação do conteúdo do prontuário pelo paciente.
- Solicitação de correção ou exclusão de dados (direito LGPD) — sem HU ainda.
- Exportação/download do prontuário.
- Gestão de consultas (cancelar/remarcar — HU-010).

## Sugestões
- Direito LGPD de correção/exclusão de dados não tem HU; vale criar uma de "privacidade e direitos do titular" no backlog.
- Exportar o prontuário (PDF) é evolução natural e barata para o titular; considerar depois.
- Linguagem clínica nos registros pode confundir o paciente; avaliar apresentação amigável (título do profissional, data) sem alterar o conteúdo registrado.

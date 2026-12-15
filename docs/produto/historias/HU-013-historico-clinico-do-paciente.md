# [HU-013-historico-clinico-do-paciente]

> Backlog: [HU-013-historico-clinico-do-paciente](../backlog.md) · Requer: [HU-012-registro-de-atendimento](HU-012-registro-de-atendimento.md)

## História
Como profissional de saúde, quero consultar o histórico clínico dos pacientes que atendo, incluindo o que outros profissionais registraram, para dar continuidade ao cuidado com o contexto completo.

## Critérios de aceitação
- [x] Dado que tenho vínculo de atendimento com um paciente, quando abro o prontuário dele, então vejo o histórico completo em ordem cronológica, incluindo registros feitos por outros profissionais, cada um identificado pelo autor.
- [x] Dado que uma consulta foi cancelada, quando verifico o acesso ao prontuário do paciente, então meu vínculo permanece e mantenho o acesso — quem já atendeu não perde o contexto.
- [x] Dado que não tenho vínculo com o paciente, quando tento abrir o prontuário dele, então o acesso é negado.
- [x] Dado que abro a lista de pacientes do meu prontuário, então vejo apenas os pacientes com os quais tenho vínculo de atendimento.

## Plano de execução
- Dependência: HU-012 (registro no prontuário) entregue.
- Dados: vínculo paciente-profissional (nascido no agendamento da HU-008, permanente após cancelamento) como regra de acesso; leitura agregada do prontuário.
- Backend: caso de uso de listagem dos pacientes do profissional e de leitura do prontuário completo, com autorização por vínculo.
- Frontend: lista de pacientes atendidos e tela de prontuário com registros em ordem cronológica, autor e consulta de origem.
- Testes: acesso garantido por vínculo, acesso negado sem vínculo, vínculo sobrevive ao cancelamento, ordem cronológica com múltiplos autores.
- Docs: regras de acesso ao prontuário por papel e vínculo (LGPD).

## Fora de escopo
- Criação e edição de registros (HU-012).
- Visão do próprio paciente (HU-015).
- Pedidos de exames no histórico (HU-014) — entram no prontuário quando essa HU existir.
- Busca de pacientes sem vínculo — profissional só encontra quem atende.

## Sugestões
- Registrar log de acesso ao prontuário (quem viu o quê, quando) — dado sensível, forte candidato a exigência LGPD; considerar HU de auditoria.
- Se o paciente encerrar a conta, definir o destino do vínculo e do prontuário (retenção/anonimização) — caso de borda LGPD ainda sem regra.
- Paginação do histórico para pacientes com muitos registros evita tela pesada.

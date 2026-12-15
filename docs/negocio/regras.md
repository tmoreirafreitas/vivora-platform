# Regras de negócio — VIVORA

**Atualizado:** 2026-12-08 · **Território:** `ape-docs` (consolidação) · **Fontes:** `AGENTS.md` (decisões de produto) e as histórias [`HU-001`…`HU-015`](../produto/backlog.md) — nada aqui é invenção: cada regra aponta sua origem

> São as regras que valem **em qualquer tela e em qualquer história**. Se uma entrega futura contradisser alguma delas, a entrega está errada — ou o produto mudou de ideia explicitamente, e esta página muda junto.

---

## R01 · Agendamento imediato

**A regra:** quando o paciente escolhe um horário livre, a consulta é **confirmada e garantido naquele momento** — sem esperar aprovação do profissional. O profissional é avisado e pode reagir depois (cancelar), mas não precisa aprovar antes.

**Como se manifesta:** o paciente recebe confirmação na hora; o profissional vê a consulta nova na agenda dele e recebe o aviso.
**Origem:** decisões de produto (`AGENTS.md`); HU-008.

## R02 · Conflito de horário é impossível

**A regra:** o sistema **impede** que um mesmo horário seja ocupado duas vezes — vale para o profissional (duas consultas no mesmo horário dele) e para o paciente (duas consultas sobrepostas dele). Se duas pessoas disputam o mesmo horário, **exatamente uma** consegue; a outra recebe a mensagem de que o horário não está mais disponível e **nenhuma consulta extra é criada**.

**Como se manifesta:** na escolha do horário, no cancelamento e — principalmente — na remarcação: se o novo horário foi ocupado durante o fluxo, a consulta original **permanece no horário antigo**, intacta.
**Origem:** decisão de produto explícita; HU-008 (AC1, AC2, AC3), HU-010.

## R03 · O vínculo de atendimento nasce no agendamento — e não morre

**A regra:** no momento em que uma consulta é agendada, nasce o **vínculo de atendimento** entre paciente e profissional. O vínculo é **permanente**: sobrevive ao cancelamento da consulta.

**Como se manifesta:** um profissional que já atendeu (ou apenas agendou com) um paciente continua podendo vê-lo na sua lista de pacientes; cancelar a consulta não desfaz o vínculo.
**Origem:** decisão de produto; HU-008 (AC6), HU-013 (AC2).

## R04 · Vínculo é o que autoriza o prontuário

**A regra:** conteúdo clínico — registro de atendimento, pedido de exames, histórico — **só é visível para quem tem vínculo de atendimento** com aquele paciente. Sem vínculo, todo acesso clínico é negado, independentemente de quem seja.

**Como se manifesta:** a lista de pacientes de um profissional é a lista de vínculos; outro profissional sem vínculo não encontra o prontuário do paciente — nem por busca, nem por adivinhação de endereço.
**Origem:** HU-012 (AC4), HU-013 (AC1, AC3), HU-014 (AC1, AC3); LGPD.

## R05 · Um único local de atendimento por profissional

**A regra:** cada profissional tem **exatamente um** local presencial de atendimento. A busca refina por especialidade **e** cidade/região a partir desse local.

**Como se manifesta:** sem local cadastrado, o perfil não aparece na busca; não existe "segunda sala" ou "consultório alternativo".
**Origem:** decisão de produto; HU-004 (AC3), HU-006 (AC2).

## R06 · O catálogo de especialidades é fixo

**A regra:** as especialidades vêm do **catálogo definido pelo produto**. Profissional nenhum cria especialidade nova; a escolha sempre cai dentro do catálogo.

**Como se manifesta:** no cadastro, no perfil e na busca, os nomes de especialidade são sempre os do catálogo — escritos iguais em todos os lugares.
**Origem:** decisão de produto; HU-003 (AC2), HU-006.

## R07 · Remarcação é um único movimento

**A regra:** o paciente remarca **em um único fluxo**: o horário antigo é liberado e o novo é garantido **juntos**, como um só ato. Não existe o estado "descancelado e sem novo horário": se o novo horário falhou, o antigo continua ocupado pela consulta.

**Como se manifesta:** a tela mostra "escolher novo horário" a partir da consulta existente; se der erro, a consulta original aparece no horário antigo, sem rastros.
**Origem:** decisão de produto ("remarcação em um único fluxo pelo paciente"); HU-010 (AC1, AC2).

## R08 · Cancelamento pelos dois lados; cancelar devolve o horário

**A regra:** paciente **e** profissional podem cancelar uma consulta futura. Cancelar **libera o horário** para novas marcações, mas **não apaga** o histórico nem desfaz o vínculo (R03). Consulta **passada** não se cancela nem se remarca.

**Como se manifesta:** horário cancelado volta a aparecer como livre; o outro lado recebe aviso de cancelamento; a consulta cancelada continua visível no histórico com quem cancelou e quando.
**Origem:** decisão de produto; HU-009 (AC2), HU-010 (AC4), HU-011.

## R09 · Perfil publicado = aprovado + completo

**A regra:** um profissional só aparece na busca quando o cadastro está **aprovado pelo administrador**, **com o local cadastrado** e **com pelo menos uma especialidade**. Aprovação sozinha não basta; cadastro completo sem aprovação também não.

**Como se manifesta:** cadastro novo fica "pendente de validação" e invisível na busca; rejeição chega ao profissional com o motivo; reenvio volta para a fila; edição de dados já publicados (ex.: especialidades) é imediata e não pede nova validação.
**Origem:** HU-003, HU-004 (AC1, AC3, AC4), HU-005 (AC2), HU-006.

## R10 · Mudanças de agenda só afetam o futuro

**A regra:** editar a grade semanal, bloquear um dia ou mudar a duração **não altera nenhuma consulta já marcada**. Uma exceção (folga, feriado, bloqueio) que colida com consulta já marcada **não é aplicada em silêncio**: o sistema avisa sobre o conflito e a decisão é do profissional — o VIVORA nunca cancela consulta sozinho por mudança de agenda.

**Como se manifesta:** "editei a grade e as consultas de hoje continuam"; "tentei bloquear sábado e apareceu: você tem 2 consultas nesse dia"; remover o bloqueio reabre os horários; consultas futuras passam a seguir a nova grade.
**Origem:** HU-007 (AC3, AC4, AC5), HU-009.

---

## Como manter

Essas regras nascem das decisões de produto em `AGENTS.md` e das histórias de usuário. Se uma história nova contradisser uma regra desta página, **nenhuma das duas entra em execução antes de o produto decidir** — e a decisão reescrita aqui.

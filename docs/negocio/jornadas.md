# Jornadas — VIVORA

**Atualizado:** 2026-12-08 · **Território:** `ape-docs` (consolidação) · **Fontes:** HU-001…HU-015 em [`docs/produto/historias/`](../produto/backlog.md) e as regras de [`regras.md`](regras.md) — as jornadas costuram as histórias, não criam comportamento novo

> Uma jornada por ator, do começo ao fim, na ordem em que acontece de verdade. Cada passo cita a história que o governa; quando um passo pode dar errado, o desfecho errado também está descrito — é parte da jornada.

---

## Jornada 1 · Paciente — de "preciso de um médico" a "já fui atendido"

**1. Chega e entende o VIVORA.** Conhece a plataforma pela página inicial: o que é, como funciona, quais especialidades existem — sem precisar de conta. *(HU-001)*

**2. Busca.** Escolhe a especialidade que precisa e a cidade/região; vê profissionais publicados com nome, especialidades e local. Se não houver resultado, a tela diz isso com clareza e sugere refinar — nunca uma tela morta. *(HU-006)*

**3. Conhece o profissional.** Abre o perfil público: especialidades, local de atendimento, e o que ele costuma atender. *(HU-004)*

**4. Cria conta e entra.** Nome, e-mail e senha; se já tem conta, entra; se esqueceu a senha, recupera por e-mail com link de uso único. *(HU-002)*

**5. Escolhe o horário e confirma.** Vê os horários livres do profissional na janela de dias à frente e escolhe um. A consulta é **confirmada na hora** — o horário é garantido, sem aprovação do profissional. *(HU-007 mostra a agenda; HU-008 fecha)*
*Dá errado?* O horário foi tomado por outra pessoa enquanto ele decidia: recebe "o horário não está mais disponível" e pode escolher outro — nada foi criado por engano. Se ele já tiver outra consulta no mesmo horário, é avisado do motivo. *(HU-008)*

**6. Recebe a confirmação.** E-mail e aviso na central de notificações, com data e hora certas. No dia anterior, um lembrete. *(HU-011)*

**7. É atendido.** Compara local e horário com o que marcou; consulta realizada entra no histórico. *(HU-009, pelo profissional)*

**8. Acompanha e cuida.** Vê suas consultas e o prontuário com a linguagem legível para leigo: o que foi registrado, o que foi pedido de exame — com quem registrou. *(HU-015)*

**9. Se precisar mudar.** Cancela ou **remarca em um único movimento**: libera o horário antigo e garante o novo ao mesmo tempo; se o novo não deu, a consulta continua no horário antigo. Recebe os avisos do que mudou. *(HU-010, HU-011)*

---

## Jornada 2 · Profissional — do cadastro ao registro clínico

**1. Se cadastra.** Dados pessoais + dados profissionais (conselho, registro, especialidades do catálogo); a conta fica **pendente de validação** e ainda invisível na busca. Recuperação de acesso igual à do paciente. *(HU-003)*

**2. Aguarda e é avisado.** O administrador analisa; a decisão chega ao profissional — aprovado, ou rejeitado **com o motivo**. Rejeição permite reenvio, que volta para a fila. *(HU-005)*

**3. Completa o perfil publicado.** Cadastra o **único** local de atendimento e confirma as especialidades; com aprovação + local + especialidade, o perfil **aparece na busca**. Editar o perfil publicado é imediato. *(HU-004)*

**4. Publica a agenda.** Define a **grade semanal** (dias e faixas — manhã e tarde contam separadas) e a **duração** de cada atendimento; os horários livres passam a existir para os pacientes. *(HU-007)*

**5. Trata exceções.** Bloqueia um dia ou horário pontual (folga, feriado); se o bloqueio colidir com consultas já marcadas, é **avisado antes** — e a decisão é dele; remover o bloqueio reabre os horários. *(HU-007)*

**6. Acompanha a agenda do dia e da semana.** Vê as consultas — inclusive as recém-agendadas, que chegaram sem pedir aprovação dele. Pode cancelar uma consulta futura (com aviso ao paciente) e **marcar como realizada** quando aconteceu. *(HU-009)*

**7. Registra o cuidado.** Para consulta realizada, escreve o **registro de atendimento** — o que avaliou, combinou e conduziu — identificado por autor e consulta; pode editá-lo. Só profissionais com vínculo com aquele paciente têm acesso. *(HU-012)*

**8. Pede exames e consulta o histórico.** Emite **pedido de exames** para paciente que atende; vê o histórico clínico dos seus pacientes atendidos, em ordem cronológica, com autor em cada registro. *(HU-014, HU-013)*

---

## Jornada 3 · Administrador — a curadoria que sustenta a confiança

**1. Entra na fila de validação.** Vê os cadastros de profissionais pendentes. *(HU-005)*

**2. Analisa o envio.** Confere os dados declarados — conselho, registro, especialidades — e o histórico de envios daquele profissional. *(HU-005)*

**3. Decide.** **Aprova**, e o profissional fica apto a aparecer na busca quando completar o perfil; ou **rejeita com motivo**, e o profissional é comunicado e pode reenviar. A decisão fica registrada com autor e data, e cada análise alimenta o histórico do profissional. *(HU-005)*

---

## O que atravessa todas as jornadas

- **Comunicações:** toda consulta gerada, cancelada ou remarcada produz aviso por e-mail e na central de notificações, na hora certa e no fuso certo. *(HU-011; R01, R08)*
- **Privacidade clínica:** o prontuário segue o vínculo — nasce no agendamento (R03) e autoriza o acesso (R04); nada clínico é exposto a quem não atende.
- **Promessa de horário:** conflito é impossível em qualquer jornada (R02), e mudança de agenda nunca desfaz o que já foi marcado (R10).
- **Primeira entrega:** a jornada do paciente está completa até o passo 5 (HU-001 a HU-008); o resto chega nas entregas seguintes.

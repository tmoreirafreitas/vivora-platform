# Visão do produto — VIVORA

**Atualizado:** 2026-12-08 · **Território:** `ape-docs` (consolidação) · **Fontes:** `AGENTS.md`, [`backlog`](../produto/backlog.md), HU-001…HU-015 — este documento não decide nada novo

---

## O que é o VIVORA

O VIVORA é uma plataforma web de agendamento de consultas médicas que **conecta pacientes e profissionais de saúde**: encontrar o profissional certo por especialidade, confirmar um horário disponível e acompanhar o cuidado depois disso.

A experiência é parte do produto, não acabamento: navegação **moderna, minimalista, elegante e fluida**, com identidade visual consistente e layout que se adapta a celular, tablet e computador. Quem usa o VIVORA deve sentir, em cada tela, que confia num serviço sério de saúde.

## O problema que resolve

- Para o **paciente**: encontrar um profissional adequado para o que precisa não deveria exigir telefonemas, espera e sorte; fechar um horário bom deveria acontecer em minutos, com a certeza de que aquele horário é seu.
- Para o **profissional**: manter agenda, receber pacientes e registrar o atendimento não deveria exigir planilhas, caderno ou aplicativos soltos — e nada deveria permitir que dois pacientes fossem marcados para o mesmo horário.
- Para o **VIVORA**: só entra na busca pública quem é quem diz ser — o cadastro do profissional é validado antes de aparecer para os pacientes.

## Atores

| Ator | Quem é | O que quer |
|---|---|---|
| **Paciente** | Pessoa que procura atendimento | encontrar por especialidade e cidade, agendar com garantia, cancelar ou remarcar sem burocracia, acompanhar seu histórico de saúde |
| **Profissional de saúde** | Profissional credenciado e validado | controle simples da própria agenda, pacientes no horário certo, registro clínico do que fez em cada consulta |
| **Administrador do VIVORA** | Equipe do produto | validar cadastros de profissionais antes que apareçam na busca, mantendo a confiança na plataforma |

## Objetivos

1. **Reduzir o esforço** para encontrar um profissional adequado e fechar um horário sem conflito.
2. **Dar ao profissional controle simples** sobre agenda e registro clínico.
3. **Transmitir confiança e profissionalismo** — da busca ao prontuário.

## Escopo

**Dentro do escopo inicial:**

- Atendimento **presencial**, com um único local de atendimento por profissional; a busca refina por especialidade e cidade/região.
- Agenda em **grade semanal recorrente** (dias, faixas de horário e duração do atendimento), com folgas, feriados e bloqueios pontuais.
- **Agendamento imediato**: ao escolher o horário, ele é confirmado e garantido na hora — sem esperar aprovação do profissional, que é avisado e pode reagir depois.
- O sistema **impede conflito de horário**: um horário não pode ser ocupado duas vezes, nem pelo mesmo paciente em consultas sobrepostas.
- **Prontuário único por paciente**, compartilhado apenas com os profissionais que o atendem; o vínculo de atendimento nasce quando uma consulta é agendada.
- **Cancelamento pelos dois lados** e **remarcação em um único movimento** pelo paciente.
- **Comunicações por e-mail e central de notificações**: confirmação, lembrete de véspera e aviso de cancelamento.
- **Recuperação de acesso** para paciente e profissional.
- **Catálogo de especialidades** definido pelo produto, fixo.

**Fora do escopo inicial** (cada item é evolução futura, não esquecimento):

- **Pagamento de consultas** — explicitamente fora do escopo inicial; tratado apenas como evolução futura.
- Atendimento online ou por vídeo — o produto é presencial.
- SMS, notificações push e preferências por canal — só e-mail e central na plataforma.
- Conversa livre (chat) entre paciente e profissional — só os avisos de agendamento.
- Upload de documentos comprobatórios, catálogo de exames e registro de resultado de exames.
- Histórico de versões de registro clínico.
- Mais de um local de atendimento por profissional.

## Métricas de sucesso (proposta — a validar pelo produto)

Sugestões para o produto confirmar antes de virarem compromisso:

| Objetivo | Métrica sugerida | Sinal de saúde |
|---|---|---|
| Reduzir esforço de agendamento | tempo entre a busca e o horário confirmado | minutos, tendendo a cair |
| Confiabilidade da promessa | consultas em conflito de horário | **zero**, sempre — é garantia do sistema |
| Valor da busca | buscas que terminam em consulta agendada | crescente |
| Compromisso com o horário | comparecimento às consultas com lembrete | maior que sem lembrete |
| Estabilidade da agenda | cancelamentos e remarcações por período | acompanhados, sem disparar |
| Confiança na curadoria | tempo entre o envio do cadastro do profissional e a decisão do administrador | horas, não dias |

## Como o produto se organiza

As capacidades do produto estão escritas como histórias de usuário em [`docs/produto/backlog.md`](../produto/backlog.md) (HU-001 a HU-015). A primeira entrega reúne HU-001 a HU-008 — da landing page ao agendamento com garantia de horário. As regras de negócio que atravessam as histórias estão em [`regras.md`](regras.md); o caminho de cada ator, em [`jornadas.md`](jornadas.md); o vocabulário comum, em [`glossario.md`](glossario.md).

# ADR-0006: Disponibilidade — template semanal recorrente + exceções pontuais, horários livres calculados na leitura

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D9; horizonte como parâmetro, produto confirma depois)
**Data:** 08/12/2026
**Relacionados:** ADR-0004 (PostgreSQL), ADR-0005 (não-conflito), ADR-0009 (lembrete de 24h), ADR-0012 (ambiente)

## Contexto

A decisão de produto é explícita: disponibilidade em **grade semanal recorrente** (padrão + duração do atendimento) com **exceções pontuais** para folga, feriado ou bloqueio (AGENTS.md, backlog). HU-007 é a história que a materializa: publicar grade com dias e faixas, definir duração, bloquear dia ou horário pontual, remover o bloqueio e reabrir horários, editar a grade e ter os agendamentos futuros seguindo a nova grade, e ser avisado quando um bloqueio pretendido colide com consultas já marcadas. A sugestão da própria HU-007 pede definição de fuso e de horizonte ("grade infinita vs. janela visível"), e a HU-011 precisa do horário da consulta em fuso correto para o lembrete de 24h.

## Problema

Como representar recorrência semanal + duração + exceções sem criar, para sempre, uma linha por horário futuro de cada profissional — o que explode com o tempo, exige *backfill* a cada edição de grade e criaria uma **segunda** representação de "ocupado" competindo com a garantia do ADR-0005 — e, ao mesmo tempo, responder a "quais horários estão livres?" com leitura limitada, paginável e barata (Premissa V)? Somam-se duas ambiguidades que travam a implementação: em qual fuso a grade é definida, e por quantos dias à frente ela é visível.

## Alternativas consideradas

| Alternativa | Como funcionaria | Por que foi rejeitada |
|---|---|---|
| **Tabela de slots materializados** (uma linha por horário futuro de cada profissional) | Geração antecipada de todos os horários; agendamento atualiza `slot.ocupado` | Combinação explosiva (profissionais × dias × horários) e *backfill* reescrito a cada edição de grade ou mudança de duração; cria um segundo lugar onde mora "livre/ocupado", duplicando a regra que o ADR-0005 garante; remarcação precisaria mover duas linhas de slot |
| **Recorrência infinita, sem horizonte** | Grade vale para sempre, sem janela | A leitura "quais horários livres" fica sem limite explícito, o que a Premissa V [B] proíbe, e a tela do paciente perde sentido prático |
| **Disponibilidade como eventos (event sourcing)** | Cada mudança de grade é um evento, estado reconstruído | Cerimônia sem caso de uso no VIVORA (Premissa II); nenhum requisito de auditoria de mudança de grade existe no backlog |
| **Grade definida em horário local "wall clock", sem fuso** | Salvar "10:00–12:00" sem zona | Ambíguo para o cálculo do intervalo `tstzrange` do ADR-0005, para o lembrete de 24h da HU-011 e para qualquer profissional fora do fuso padrão; quebra com mudança de regra de horário de verão |
| **Grade por consulta agendada** (sem disponibilidade publicada; paciente propõe horário) | Elimina a disponibilidade | Contraria a decisão de produto "agendamento imediato com slot garantido" |
| **Template semanal + exceções, livres calculados na leitura** — **adotada** | Persistem apenas o padrão, a duração e as exceções; a lista de horários livres é derivada na consulta, sobre uma janela limitada | — |

## Decisão

A disponibilidade de cada profissional é modelada como **template semanal + exceções**, e os horários livres são **calculados na leitura**, sem tabela de slots materializada.

Elementos fixados:

1. **Template semanal**: para cada dia da semana, zero ou mais faixas de atendimento (início e fim, no horário local do profissional). Múltiplas faixas no mesmo dia são permitidas (manhã e tarde).
2. **Duração do atendimento**: duração padrão dos atendimentos do profissional, em minutos, usada para recortar as faixas em horários livres e para definir o fim do intervalo `tstzrange` da consulta (ADR-0005). Pertence à disponibilidade do profissional; a duração vigente no momento do agendamento é congelada na consulta.
3. **Exceções pontuais**: linhas de intervalo com tipo (folga, feriado, bloqueio) sobre datas concretas. Feriado **não** é automático por região — o profissional bloqueia manualmente (fora de escopo declarado da HU-007).
4. **Horários livres = template expandido sobre a janela de horizonte − exceções − consultas de pé.** O cálculo é feito na leitura, limitado pela janela, com paginação e ordenação determinística (Premissa V). Nenhum trabalho de escrita é necessário para "gerar" horários.
5. **Editar a grade vale para o futuro e preserva consultas existentes.** Salvar uma nova grade não altera, cancela ou move nenhuma consulta já marcada — inclusive se ela ficou fora da nova grade; a nova grade passa a valer para os horários ainda livres a partir da data de vigência definida pelo caso de uso. Critério 5 de HU-007 e sugestão da própria história.
6. **Fuso**: o profissional tem uma **timezone IANA** própria (padrão `America/Sao_Paulo`, decisão D9). Toda data absoluta é persistida em UTC (`timestamptz`); a grade é interpretada no fuso do profissional e convertida ao ser expandida para a janela. Uma mudança de fuso do profissional afeta apenas a interpretação futura, nunca consultas já marcadas.
7. **Horizonte visível é parâmetro de configuração**, com valor inicial **60 dias à frente** (a confirmar pelo produto). Ele limita leitura de horários livres, a agenda (HU-009) e a remarcação (HU-010), e garante o limite explícito exigido pela Premissa V.
8. **Regras de consistência da disponibilidade são de domínio** e devolvem `Result` (ADR-0008): faixas do mesmo dia não podem se sobrepor, duração deve caber na menor faixa, exceção não pode ter intervalo vazio. Exceção que colide com consulta existente → recusado com aviso e orientação de cancelar as consultas afetadas antes (critério 3 de HU-007), obtendo as consultas do período pelo contrato de leitura de Scheduling (ADR-0001/R2).

## Justificativa

O template semanal é a forma do próprio produto ("grade semanal recorrente, com exceções pontuais"), e é a única alternativa que mantém a disponibilidade pequena e estável: um profissional tem dezenas de linhas, não dezenas de milhares, independentemente do tempo. Manter "livre" como derivação de leitura remove a oportunidade de divergir entre "slots materializados" e "consultas reais" — que é exatamente o risco que o ADR-0005 elimina ao colocar a não-sobreposição no banco. Fixar fuso IANA + UTC era pré-condição para o `tstzrange` e para o lembrete de HU-011 fazerem sentido. O horizonte paramétrico resolve a Premissa V sem congelar uma decisão que o produto ainda não confirmou.

## Consequências

### Positivas

- Custo de armazenamento e de escrita proporcional ao padrão, não ao tempo: editar a grade é atualizar poucas linhas.
- Uma única representação de "ocupado": consultas, garantidas pelo banco (ADR-0005).
- Edição de grade nunca destrói dado de negócio: consultas existentes sobrevivem (critério explícito de HU-007).
- O cálculo de horários livres é testável em unidade com datas fixas (fuso, horizonte, exceção, duração) e em integração com Testcontainers (ADR-0011).
- Horizonte como parâmetro permite ao produto mudar a janela sem migração.
- Fuso por profissional prepara o produto para atendimento em outra região sem redecorar o modelo.

### Negativas

- A lista de horários livres é recalculada a cada leitura; com horizonte grande ou muitas faixas, a leitura pode ficar cara — mitigada pelo horizonte limitado, por índices e por testes de consultas lentas (ADR-0010). Sem cache por ora (Premissa II); se necessário, novo ADR.
- O profissional pode ver consultas que ficaram fora da nova grade após editá-la — comportamento escolhido deliberadamente para preservar dado, mas que exige explicação na tela (ADR-0003).
- Exceção não cancela consulta: se o profissional bloqueia um dia com consultas, ele precisa cancelar uma a uma (critério 3 de HU-007). Consequência aceita da preservação de dado.
- A janela de 60 dias é um número do blueprint, não do produto: se o produto confirmar outro valor, muda-se a configuração; se pedir "todo o futuro", este ADR é revisitado (Premissa V).
- Duração única por profissional é uma simplificação aceita nesta entrega: atendimento de 30 min e de 60 min na mesma agenda não são suportados sem nova decisão.
- Feriado manual é esforço do profissional; a alternativa automática por região fica fora de escopo e pode reaparecer como evolução.

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-006 | A busca não expõe horários; mas o cartão do resultado e o perfil público dependem de o profissional ter disponibilidade para que o próximo passo faça sentido |
| HU-007 | **Coberta central.** Publicar/editar grade e duração (critério 1), criar e remover exceção (critérios 2 e 4), recusa informada quando o bloqueio colide com consultas existentes (critério 3), e edição valendo para o futuro preservando agendamentos (critério 5) |
| HU-008 | O calendário de horários livres vem do cálculo de leitura dentro da janela; a consulta congela o intervalo `tstzrange` com a duração vigente, que é o que a restrição do ADR-0005 vai proteger |
| HU-009 | A agenda do profissional é limitada pela mesma janela de horizonte; cancelamento e "marcar realizada" operam sobre a consulta, não sobre slots |
| HU-010 | A remarcação oferece horários livres calculados pela mesma regra; o novo horário é validado contra grade, exceção e restrição de não-conflito (ADR-0005) |
| HU-011 | O lembrete de 24h é calculado a partir do instante UTC da consulta (fuso correto do profissional), respondendo à sugestão da HU-011 sobre "fuso da grade" |
| HU-015 | O histórico do paciente exibe data e hora no fuso de exibição do usuário, derivadas do instante UTC armazenado |

## Referências

- `AGENTS.md` e `docs/produto/backlog.md` — disponibilidade em grade semanal recorrente com exceções pontuais
- `docs/produto/historias/HU-007-...md` — critérios e sugestões (fuso, horizonte, preservação de agendamentos)
- `docs/engenharia/constitution.md` — Premissas II, III, V, X
- `.ape/config.yaml` — `disponibilidade: template-semanal-com-excecoes`, `fuso: utc-com-timezone-iana-por-profissional`
- ADR-0005 (não-conflito), ADR-0009 (lembrete), ADR-0010 (consulta lenta)

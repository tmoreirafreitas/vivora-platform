# ADR-0005: Concorrência de agendamento garantida por constraints `EXCLUDE USING gist` no PostgreSQL

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D4)
**Data:** 08/12/2026
**Relacionados:** ADR-0004 (PostgreSQL), ADR-0006 (disponibilidade), ADR-0008 (Result canônico), ADR-0011 (teste de integração com Testcontainers), ADR-0012 (`btree_gist`)

## Contexto

O produto define **agendamento imediato**: o horário é confirmado e o slot garantido no momento da escolha, sem aprovação do profissional (AGENTS.md). As consequências aparecem como critérios de aceitação literais: em HU-008, dois pacientes que disputam o mesmo horário — "apenas um confirma" e o outro recebe "o horário não está mais disponível" e **nenhuma consulta é criada**; ainda em HU-008, o paciente que já tem consulta sobreposta é bloqueado com explicação; em HU-010, a remarcação precisa liberar o horário antigo e garantir o novo **na mesma operação**, e se o novo horário foi ocupado no meio do fluxo, "a consulta original permanece inalterada no horário antigo"; em HU-009 e HU-010, cancelar devolve o horário à agenda. A regra de produto é explícita: **conflito de horário é impedido pelo sistema — um slot não pode ser ocupado duas vezes**.

## Problema

Como impedir que duas transações concorrentes ocupem o mesmo intervalo de tempo — do profissional **e** do paciente — quando os atendimentos têm duração variável e os intervalos podem se sobrepor parcialmente, sem cair na corrida clássica de "consultar se está livre e depois inserir"? E, feito isso no banco, como transformar a violação em **resultado de negócio estruturado** ("horário indisponível"), respeitando a Premissa X que proíbe exceção como controle de fluxo, sem que a regra de não-conflito fique escrita em dois lugares que podem divergir (Premissa II)?

## Alternativas consideradas

| Alternativa | Como funcionaria | Por que foi rejeitada |
|---|---|---|
| **Índice único por slot exato + checagem transacional** | Grade de slots discretos e `unique (profissional, início)`; antes de inserir, a aplicação verifica se a faixa está livre dentro de uma transação | A regra fica **fora do banco**: o `unique` só detecta início idêntico, não sobreposição parcial (10:00–10:30 contra 09:45–10:15 passa). A checagem é corrida a menos que se suba o isolamento, e a grade exata entra em conflito com duração variável e com remarcação |
| **Otimistic concurrency com versão de linha + retry** | Um agregado "agenda do dia" com coluna de concorrência; em conflito, repete a operação | A regra fica **fora do banco** e passa a depender de um agregado sintético (agenda) que não é conceito do domínio; retry exige política e limites, e duas consultas em agregados diferentes (dias distintos, ou do paciente via outro profissional) continuam sem proteção mútua |
| **Isolamento `SERIALIZABLE` + retry** | O banco detecta anomalia de serialização e aborta uma transação | Custa abortos e retry em toda a escrita da agenda, não torna a invariante **declarada** (continua implícita na consulta), e não protege leituras-escritas de fluxo mais longo |
| **Lock distribuído / `pg_advisory_lock` / cache externo** | Serializar por profissional ou por slot | Mecanismo externo ou lock implícito que não sobrevive a queda de processo; viola a Premissa II (abstração sem justificativa concreta) e ADR-0009 (sem broker/serviço extra); cria uma segunda fonte de verdade sobre "ocupado" |
| **Restrição de exclusão por intervalo no banco** — **adotada** | O intervalo do atendimento é um `tstzrange` indexado por gist e o banco recusa qualquer linha cujo intervalo se sobreponha a outra do mesmo profissional (ou do mesmo paciente) | — |

## Decisão

A não-sobreposição de atendimentos é garantida **no PostgreSQL**, por restrição de exclusão sobre intervalo temporal, com a extensão **`btree_gist`** habilitada (ADR-0012 habilita em ambiente de desenvolvimento; a criação é por migration do aplicativo — ADR-0004).

Regra declarativa, com duas restrições sobre a tabela de consultas:

- **Por profissional**: duas consultas do **mesmo profissional** não podem ter intervalos que se sobreponham.
- **Por paciente**: duas consultas do **mesmo paciente** não podem ter intervalos que se sobreponham — o que bloqueia tanto a sobreposição com o mesmo profissional quanto com profissionais diferentes.

Elementos fixados por este ADR (o DDL exato, nomes de índice e o mecanismo de coluna usada pela restrição são da `ape-database` em `docs/banco/der.md`):

1. **Intervalo temporal**: cada consulta guarda um intervalo com fuso (`tstzrange` de início e fim, com início incluído e fim excluído), em UTC (ADR-0006). A duração vem da disponibilidade do profissional no momento do agendamento.
2. **Consultas que não estão de pé não participam da garantia.** Uma consulta cancelada (HU-009, HU-010) deve liberar o horário. Como a restrição de exclusão precisa deixar de considerar a linha, o intervalo usado pela restrição torna-se ausente/vazio quando o status deixa de ser "agendada" — o Postgres não trata valor ausente como conflito. **Proibido** implementar "livre" apenas filtrando status na consulta da aplicação: a garantia é a restrição.
3. **Escrita única.** Só o módulo **Scheduling** escreve a tabela de consultas (regra R7 do ADR-0001). Nenhuma outra via de escrita existe, então a restrição é a única porta de entrada.
4. **Remarcação atômica (HU-010).** Liberar o horário antigo e garantir o novo acontecem **dentro da mesma transação** do banco, sem commit intermediário e sem liberar primeiro em uma transação e agendar em outra. Se a inserção do novo intervalo violar a restrição — porque outro paciente ocupou o horário — a transação inteira falha e a consulta **permanece no horário original**, sem efeito visível parcial. O resultado devolvido ao paciente é o mesmo de HU-008: horário indisponível.
5. **Conversão em negócio, nunca em exceção de domínio.** A violação da restrição chega como falha de persistência na borda da `Infrastructure`; o adaptador a **converte** para o `Result` de negócio tipado ("horário indisponível", "você já tem consulta nesse horário"), conforme o ADR-0008 e a Premissa X. A exceção de persistência não escapa para Application nem para a `Api`, o domínio não lança exceção por isso, e o frontend recebe o contrato tipado para exibir o estado de erro (HU-008, HU-010).
6. **Camada de regra de negócio continua existindo, com outro papel.** A restrição não sabe se o horário pertence à grade publicada nem se está numa exceção de folga: isso o caso de uso consulta em Availability (ADR-0001/R2, ADR-0006). As duas defesas não se duplicam: a regra de disponibilidade é do domínio, a não-sobreposição é do banco.
7. **Teste obrigatório contra o Postgres real.** O ADR-0011 exige testes de integração com Testcontainers cobrindo: inserção concorrente do mesmo intervalo pelo mesmo profissional (um vence), dois pacientes disputando o mesmo horário, sobreposição do próprio paciente com outro profissional, remarcação que falha preservando a consulta original e cancelamento que libera o horário.

## Justificativa

A invariante "um slot não pode ser ocupado duas vezes" é uma propriedade sobre o **conjunto** de linhas, não sobre a linha isolada: só o banco, no instante da escrita e sob concorrência, consegue garanti-la. A restrição de exclusão com gist é o mecanismo declarativo nativo do PostgreSQL (ADR-0004) para exatamente esse padrão, cobre sobreposição parcial com duração variável e vale para os dois sujeitos que importam no domínio — profissional e paciente. A checagem transacional e o retry otimista deixariam a regra espalhada em código de aplicação, exatamente onde a Premissa II proíbe duplicação e onde a Premissa IX não consegue bloquear um esquecimento. Manter a atomicidade da remarcação em uma única transação é possível porque o ADR-0001 escolheu monolito com banco único.

## Consequências

### Positivas

- O critério "apenas um confirma" de HU-008 deixa de depender de timing: o perdedor recebe erro de negócio e nada é criado.
- Remarcação (HU-010) é atômica por construção — sem estado intermediário em que o paciente fica sem consulta.
- Bloqueio da auto-sobreposição do paciente atravessa profissionais diferentes sem código adicional.
- A regra é uma só e está no schema; a aplicação só a traduz para linguagem de negócio (Premissa II).
- O teste de integração com Testcontainers (ADR-0011) valida a regra real, não um mock de repositório.
- Cancelar libera o horário sem job de limpeza e sem "reconciliação" periódica.

### Negativas

- **Acoplamento ao Postgres**: a garantia usa `EXCLUDE USING gist` + `btree_gist`, que não têm equivalente direto em SQL Server/Oracle (motivo registrado no ADR-0004). Trocar de engine reabre este ADR, e a produção precisa permitir `CREATE EXTENSION btree_gist`.
- A regra existe em dois planos que precisam concordar: a constraint do banco e o vocabulário de erros do ADR-0008. Uma mudança na constraint exige atualização do mapeamento de erros e dos testes de contrato.
- A limitação do Postgres (restrição de exclusão não aceita predicado `WHERE`) obriga o artifício de esvaziar o intervalo quando a consulta deixa de estar de pé — detalhe que precisa estar documentado no DER para não ser "corrigido" por engano.
- **Não cobre corrida contra exceção de disponibilidade**: se o profissional bloqueia um período exatamente enquanto um paciente confirma nesse período, a checagem de HU-007 é de negócio e pode ser superada. Risco aceito: a consulta existente vale, o bloqueio é recusado ou o profissional cancela a consulta. Se o produto tratar isso como inaceitável, uma nova decisão é necessária.
- Não há reserva temporária de horário durante o fluxo de escolha (sugestão da própria HU-008): o paciente pode chegar ao fim do fluxo e descobrir que o horário foi tomado. A UX precisa tratar isso como caminho esperado (ADR-0003).
- Migration que adiciona a restrição em banco já populado falha se houver linhas conflitantes; o tratamento é da `ape-database`.
- Erros de concorrência não são "exceções raras": são fluxo normal, e precisam de teste, de mensagem e de estado de tela — custo de UX e de teste que não existiria num modelo de aprovação manual.

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-007 | O bloqueio pontual que colide com consulta existente é recusado com aviso e orientação de cancelar antes (critério 3). A detecção é feita por consulta de leitura no período (contrato de Scheduling, ADR-0001/R2); a barreira dura continua sendo a restrição, que impede criar consulta em período já ocupado |
| HU-008 | **Coberta central.** Critério 1 (horário deixa de estar livre), critério 2 (outro paciente ocupou → mensagem e nenhuma consulta criada) e critério 3 (paciente já tem consulta sobreposta → impedido com explicação) são garantidos pelas duas restrições, inclusive sob concorrência real |
| HU-009 | Cancelar pela agenda libera o horário: a linha deixa de participar da restrição e o slot volta a ser agendável (critério 2) |
| HU-010 | **Remarcação atômica**: uma transação, dois movimentos; critério 2 (nunca fica sem horário) e critério 3 (disputa no novo horário mantém a consulta original intacta) decorrem diretamente do rollback |
| HU-011 | Notificações de confirmação, cancelamento e remarcação só devem ser emitidas para o resultado efetivamente confirmado; a notificação do paciente que perdeu a disputa não existe |
| HU-015 | O histórico mostra a consulta no horário efetivo após remarcação; nenhuma linha fantasma de tentativa falha |
| demais HUs | Nenhum impacto direto; a garantia é de Scheduling e não é reimplementada por nenhum outro módulo |

## Referências

- `AGENTS.md` — "Conflito de horário é impedido pelo sistema — um slot não pode ser ocupado duas vezes"
- `docs/engenharia/constitution.md` — Premissas II, IV, X (e I/IX para o teste bloqueante)
- ADR-0004 (Postgres como engine), ADR-0006 (duração, fuso e grade), ADR-0008 (mapeamento de violação em `Result`), ADR-0011 (Testcontainers), ADR-0012 (`btree_gist`)

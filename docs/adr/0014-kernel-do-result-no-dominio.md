# ADR-0014: Kernel do `Result` no Domínio (`Vivora.Domain.Kernel`)

**Status:** Aceita — aprovada pelo usuário em 2026-12-10 (substitui parcialmente o ADR-0008 quanto à localização do kernel; todas as demais regras do ADR-0008 seguem vigentes)
**Data:** 10/12/2026
**Relacionados:** ADR-0001 (R4 — Domínio não depende de outra camada), ADR-0002 (dependências entre projetos), ADR-0008 (`Result<T>` canônico e política de exceções), ADR-0011 (testes de arquitetura)

## Contexto

A refatoração para domínio rico (Premissa III da constituição) esbarrou numa contradição latente do desenho: o ADR-0008 fixa que *"Domínio devolve `Result` para regra de negócio"* (regra 2) e que o mecanismo único vive *"no kernel compartilhado da Application"*, mas o ADR-0001 (R4) e o ADR-0002 vedam qualquer dependência do projeto Domain sobre a Application. Na prática, as entidades nasceram POCOs sem comportamento e as invariantes ficaram nos casos de uso — o Domínio nunca pôde usar o `Result` que a própria decisão lhe destinava, nem lançar a exceção de defesa de invariante, porque ambas moravam um projeto acima.

## Problema

Onde deve residir o kernel compartilhado (`Result`/`Result<T>`, `AppError`/`ErrorClass` e a exceção de invariante) para que o Domínio o utilize sem violar a direção de dependências, sem criar um segundo mecanismo de resultado e sem rebaixar a regra 2 do ADR-0008 a interpretação frouxa?

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Mover só a exceção de invariante para o Domínio e manter o `Result` na Application** | Diff menor, sem tocar em decisão anterior quanto ao `Result`; porém as condições previsíveis de negócio continuariam decididas no caso de uso, e os métodos do Domínio lançariam exceção onde a regra 2 manda devolver `Result` — a fronteira "previsível × erro de programação" ficaria decidida caso a caso, por convenção, não por desenho | Rejeitada |
| **Um `Result` próprio no Domínio, paralelo ao da Application** | Cada camada usaria o que está à mão; violaria diretamente a Premissa X [B] (um único mecanismo canônico, proibidos mecanismos paralelos) e multiplicaria superfícies de teste e de conversão | Rejeitada |
| **Mover o kernel inteiro para `Vivora.Domain.Kernel`** — **adotada** | O Domínio devolve `Result` e lança a base (b) como as regras 2 e 7 sempre pretenderam; a Application já depende do Domain (ADR-0002), então nenhum alvo novo de dependência nasce. Custo: emenda pontual ao ADR-0008 (este ADR) e atualização mecânica de namespaces e dos testes de arquitetura que fixam o prefixo canônico | **Adotada** |

## Decisão

O kernel compartilhado do mecanismo canônico de resultado passa a residir em **`Vivora.Domain.Kernel`** (pasta `Domain/Kernel/`), compreendendo: `Result`, `Result<T>`, `AppError`, `ErrorClass` (com seu mapeamento para status HTTP) e `InvariantViolationException` (base b — violação de invariante por erro de programação).

Em compensação, permanecem onde estão, sem mudança de papel:

- **`TechnicalFailureException`** (base a — falha técnica) segue em `Vivora.Application.Kernel`: nasce na Infrastructure e é tratada no limite pela Api; Domínio e Application continuam proibidos de lançá-la ou capturá-la (ADR-0008 regra 7, inalterada).
- **`IUnitOfWork` e `PagedList<T>`** seguem em `Vivora.Application.Kernel`: são contratos transversais de aplicação/persistência, não tipos de regra de negócio do Domínio.

Esta localização não viola a Premissa IV ("tipo transversal reside no núcleo transversal, nunca no namespace de um único módulo"): `Vivora.Domain.Kernel` é o núcleo transversal do projeto mais interno, não o namespace de nenhum módulo — `Catalog`, `Identity`, `Profiles` e demais módulos apenas consomem o kernel, nenhum o possui.

As regras vinculantes do ADR-0008 permanecem integralmente em vigor, com a única substituição de redação do seu parágrafo de decisão: onde se lia *"no kernel compartilhado da Application"*, lê-se *"no kernel compartilhado do Domínio (`Vivora.Domain.Kernel`)"*. A verificação por teste de arquitetura (ADR-0011) passa a exigir o tipo de resultado sob o prefixo `Vivora.Domain.Kernel` e a base (b) sob o mesmo prefixo.

## Justificativa

Um tipo só pode ser "usado uniformemente por Domínio, Application e Api" se morar no projeto de que todos os demais dependem — e esse projeto é o Domain. A localização original era uma contradição silenciosa: declarava o uso pelo Domínio e simultaneamente o impedia pela direção de dependências, empurrando as regras para a Application e produzindo o modelo anêmico que a Premissa III proíbe. Mover o kernel não muda nenhum comportamento, contrato HTTP ou schema; muda apenas quem pode, legitimamente, expressar a regra.

## Consequências

### Positivas

- A regra 2 do ADR-0008 torna-se cumprível como escrita: entidades e agregados devolvem `Result` para condições previsíveis (transições de status, consumo de token, validade de credenciamento) e lançam a base (b) apenas diante de estado que não deveria existir.
- A fronteira de responsabilidades fica verificável: invariante de agregado no Domínio, orquestração e regras entre agregados/módulos na Application, formato e transporte na borda.
- Nenhuma dependência nova de projeto nasce: Application e Infrastructure já referenciam o Domain; a Api já referencia Application e Domain (ADR-0002).

### Negativas

- A mudança de namespace é ampla ainda que mecânica: todo arquivo que consumia o kernel passa a referenciar `Vivora.Domain.Kernel`, e dois testes de arquitetura fixam o novo prefixo.
- O Domain passa a abrigar, junto das entidades, o vocabulário de erros (`AppError`/`ErrorClass`): quem lê o projeto precisa distinguir o kernel transversal dos tipos de cada módulo — mitigado pela pasta `Kernel/` dedicada, sem subdivisão por módulo.

## Impactos nas Histórias de Usuário

Nenhum comportamento observável muda: contratos HTTP, códigos de erro, `ProblemDetails`, schema e fluxos de HU-002 e HU-003 permanecem idênticos. O impacto é interno e habilitador: as transições de estados que HU-005 (análise de credenciamento) e as histórias seguintes introduzem nascem como comportamento do Domínio devolvendo `Result`, em vez de regras escritas nos casos de uso.

## Referências

- `docs/engenharia/constitution.md` — Premissas III, IV e X
- ADR-0001 (R4), ADR-0002 (dependências entre projetos), ADR-0008 (mecanismo canônico — substituído parcialmente por este ADR), ADR-0011 (verificação por teste de arquitetura)

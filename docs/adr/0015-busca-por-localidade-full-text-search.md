# ADR-0015: Busca por localidade com full-text search por token (português + unaccent)

**Status:** Aceita — aprovada pelo usuário em 2026-12-11, durante a implementação da HU-006 (substitui, antes do primeiro commit da história, a semântica "contém substring" aprovada no painel inicial da mesma HU)
**Data:** 11/12/2026
**Relacionados:** ADR-0001 (a busca é caso de uso de Profiles), ADR-0002 (EF Core/Npgsql), ADR-0004 (índices declarados junto da migration), ADR-0011 (integração contra o Postgres real)

## Contexto

A busca de profissionais (HU-006) refina por um único termo de localidade — "cidade ou região" — sobre o texto livre de `professional_locations` (cidade obrigatória, região opcional; DER §1.6). A pendência P1 do modelo de dados registra a decisão em aberto: texto livre é impreciso (acento e grafia dividem resultados), enquanto uma lista de referência (IBGE) custa schema, catálogo e experiência de seleção que a primeira entrega não pede.

O primeiro desenho do refinamento foi substring case-insensitive (`ILIKE '%termo%'` sobre cidade e região). Antes de qualquer commit da história, o comportamento foi verificado contra o PostgreSQL 17 real e a pergunta reaberta: como casar o que o paciente digita — sem acento, no singular, com palavras em outra ordem — com o nome cadastrado, de forma assertiva e com índice que sustente a leitura paginada na origem (Premissa V)?

## Problema

Qual mecanismo de casamento do termo de localidade sobre texto livre em português brasileiro: substring, trigramas ou full-text search por token — e com qual tratamento de acento e de variação morfológica?

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **`ILIKE '%termo%'` (substring)** | Tolera qualquer pedaço do texto, inclusive atravessando fronteira de palavra; acento distingue ("sao" não encontra "São"); o padrão com `%` inicial não usa índice btree — varredura a cada busca | Rejeitada: imprecisa justamente nos casos que o refinamento precisa acertar (acento, palavra inteira) e sem suporte de índice |
| **`pg_trgm` (trigramas + GIN)** | Mantém a tolerância a substring com índice GIN e operação de similaridade; não conhece palavra nem variação morfológica — "dourado" casa por coincidência de trigramas, não por regra; acento continua distinguindo sem `unaccent` combinado | Rejeitada: resolve o desempenho da substring, não a assertividade do casamento |
| **Lista de localidades (IBGE)** — pendência P1 completa | Casamento exato por código, sem ambiguidade de grafia; exige tabela de referência, FK em `professional_locations` e seleção fechada na interface — schema e produto além desta entrega | Adiada: segue como evolução possível da P1; o texto livre tokenizado atende a HU-006 sem fechar essa porta |
| **Configuração padrão `portuguese` (stemming, acento sensível)** | Raiz morfológica em português ("dourado" encontra "Dourados") com índice GIN; mas "sao" não encontra "São Paulo" — verificado no PostgreSQL 17 | Insuficiente sozinha: adotada como base, combinada ao `unaccent` na decisão |
| **Full-text search com configuração própria `vivora_busca_pt`: `COPY` do português remapeada com `unaccent` + `portuguese_stem`, consulta `plainto_tsquery`, índice GIN** | Token inteiro com raiz morfológica e acento dobrado dos dois lados; `plainto_tsquery` trata o texto do usuário sempre como texto plano (operadores da sintaxe de tsquery nunca executam); exige objetos SQL na migration (extensão, configuração, índice) fora do modelo do ORM | **Adotada** |

## Decisão

O refinamento por localidade da busca pública usa **full-text search por token** sobre a concatenação cidade + região do local único de atendimento:

1. **Configuração de texto `vivora_busca_pt`** (PostgreSQL): cópia da configuração `portuguese` com os tipos `asciiword`, `word`, `hword` e `hword_part` remapeados para `WITH unaccent, portuguese_stem`. Acento é dobrado (`São` → `sao`) e a raiz morfológica em português é aplicada (`Dourados` → `dour`, `dourado` → `dour`) — nos dois lados, vetor e consulta, portanto sem falso positivo de um lado só.
2. **Consulta sempre `plainto_tsquery('vivora_busca_pt', termo)`**: todos os lexemas do termo são exigidos (AND); texto sem lexemas (ex.: só símbolos) produz consulta vazia, que não casa nada — página vazia válida, nunca erro. O texto digitado jamais é interpretado como sintaxe de tsquery.
3. **Semântica por token, assumida**: casa token (pela raiz) inteiro. Trecho interno de token ("ampo" em "Campo") não casa; pedaço que o stemming reduz à mesma raiz pode casar — comportamento da raiz morfológica, registrado e travado por teste, não acidente. Full-text search é casamento **lexical/morfológico**, não semântica de significado: sinônimos e embeddings estão fora desta decisão.
4. **Índice GIN `ix_professional_locations_city_fts`** sobre a expressão `to_tsvector('vivora_busca_pt', city || ' ' || coalesce(region, ''))`, declarado na mesma migration dos demais índices da busca (ADR-0004: índice é parte da história). Extensão `unaccent`, configuração e índice entram por SQL explícito na migration — o ORM não expõe configuração de texto de busca, mesmo precedente dos CHECKs nomeados; a consulta em si continua traduzida pelo provedor EF Core/Npgsql, sem SQL cru no repositório.
5. **A pendência P1 fica parcialmente respondida**: o texto livre permanece, mas o refinamento deixa de ser substring cega e passa a token com acento dobrado e raiz morfológica. A lista de localidades (IBGE) segue evolução possível, sem mudança de contrato quando chegar.

## Justificativa

Nomes de cidade e região em português concentram exatamente os casos que substring erra ou não alcança: acento omitido na digitação ("sao paulo"), singular no lugar do plural ("dourado" × "Dourados") e palavra certa em texto maior ("zona" em "Zona Norte"). O casamento por token com raiz morfológica acerta esses casos por regra, casa só onde há palavra correspondente (sem o falso positivo da substring que atravessa fronteiras) e é sustentado por índice GIN — leitura paginada na origem sem varredura a cada consulta. Nenhuma dependência nova entra: `unaccent` e o stemming português são extensão e dicionários do próprio PostgreSQL 17.

## Consequências

### Positivas

- Refinamento assertivo para a digitação real em pt-BR: sem acento, singular/plural e ordem das palavras deixam de dividir resultados.
- Desempenho declarado no schema: o índice GIN sobre a expressão exata da consulta torna o refinamento uma busca indexada, não uma varredura.
- Superfície de entrada fechada: `plainto_tsquery` não interpreta operadores do usuário; termo sem lexemas é página vazia, não erro nem consulta aberta.

### Negativas

- **Token, não substring**: tolerância a pedaço arbitrário de palavra é perdida por desenho — quem digita meio nome no meio da palavra não encontra. É o preço da assertividade; a interface deve deixar o campo como "cidade ou região" e o vazio orienta ajustar o termo.
- Stemming é aproximação morfológica: pode aproximar palavras distintas de mesma raiz e pode não aproximar grafias irregulares. O comportamento é do dicionário português do banco e muda só com a configuração — daí os testes de integração contra o PostgreSQL real travarem acento, raiz, trecho interno e AND de termos (ADR-0011).
- Objetos fora do modelo do ORM (extensão, configuração de texto, índice de expressão) vivem na migration como SQL explícito: `has-pending-model-changes` não os enxerga, e removê-los exige migration nova com o `DROP` correspondente — mesma disciplina dos CHECKs nomeados.

## Impactos nas Histórias de Usuário

| HU | Impacto da decisão |
|---|---|
| HU-006 | O refinamento por localidade é esta consulta: um termo, tokenizado, sobre cidade OU região do profissional publicado — com a semântica do item 3 travada por testes de integração |
| HU-004 | Nenhuma mudança no cadastro do local: cidade/região seguem texto livre obrigatório/opcional como no DER §1.6; muda só como a busca os lê |
| HU-008 | Indireto: resultado da busca continua sendo só o perfil publicado; horários e agendamento não leem esta consulta |

## Referências

- `docs/banco/der.md` — §1.6 `professional_locations`, pendência P1 (cidade/região: texto livre ou lista) e §Vistas (leitura de publicados da busca)
- `docs/produto/historias/HU-006-busca-de-profissionais-por-especialidade.md` — critérios 1, 2 e 6 (busca, refinamento e estado vazio)
- ADR-0004 — índices de busca declarados junto da migration
- ADR-0011 — integração contra banco real para semântica dependente do engine

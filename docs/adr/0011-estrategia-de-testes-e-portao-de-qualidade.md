# ADR-0011: Estratégia de testes — xUnit + Testcontainers-Postgres + teste de arquitetura; Vitest no cliente; cobertura ≥ 85% como portão

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2/D8; portão de CI confirmado)
**Data:** 08/12/2026
**Relacionados:** ADR-0001 (regras R1–R8 a verificar), ADR-0002 (projetos de teste), ADR-0003 (Vitest no Angular), ADR-0004/0005 (Testcontainers e as constraints reais), ADR-0007 (testes de segurança), ADR-0010 (varredura), ADR-0012 (ambiente), ADR-0013 (PR por fatia vertical)

## Contexto

A constituição do VIVORA torna teste obrigatório em **todo** código novo ou alterado, cobrindo comportamento de negócio e estados de erro, com **cobertura mínima de 85% da suíte executada** — e declara que a verificação acontece **no portão de integração contínua** (Premissa I). A Premissa VIII fixa a nomenclatura `Deve_[Comportamento]_[Condicao]` em **qualquer camada, idioma ou framework**, verificada pelo analisador/linter do projeto. A Premissa IX exige um pipeline mínimo — build, testes unitários e de integração, análise estática — que **bloqueia** a entrega, e a Premissa II exige que o teste cubra "o suficiente para validar a regra e seus casos-limite, sem cerimônia que não agregue valor".

As decisões anteriores criaram garantias que só existem se testadas contra o mecanismo real: a não-sobreposição de agenda mora no PostgreSQL com `EXCLUDE USING gist` (ADR-0005), o cálculo de horários livres depende de fuso IANA e horizonte (ADR-0006), a autorização por vínculo e titular protege prontuário (ADR-0007), o `Result` canônico e o `ProblemDetails` são um contrato (ADR-0008), o lembrete de 24h e a retentativa de e-mail são estado no banco (ADR-0009) e as fronteiras entre os sete módulos e as quatro camadas foram declaradas em regras R1–R8 que a compilação **não** impõe (ADR-0001, ADR-0002).

## Problema

Como montar uma estratégia que prove, em minutos e dentro do PR, coisas que nenhuma suíte de unidade mockada prova — que duas transações concorrentes não ocupam o mesmo horário, que a remarcação que falha preserva a consulta original, que a migration que cria `btree_gist` e as restrições realmente aplica, que um módulo não acessa a tabela de outro? E como tornar a nomenclatura, a cobertura e as fronteiras de arquitetura **bloqueios de máquina** (Premissas VIII e IX), e não combinados de revisão, sem transformar cada entrega em cerimônia de teste?

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Só testes de unidade com repositório mockado** | Rápidos, sem dependência externa | Rejeitada: deixaria as regras mais importantes do produto (ADR-0005) sem teste nenhum — mock de repositório não implementa `EXCLUDE USING gist`. Provar "apenas um confirma" exige dois `INSERT` concorrentes num Postgres real |
| **Banco em memória / `UseInMemoryDatabase` do EF** | Sobe instantaneamente | Rejeitada e proibida: não executa SQL, constraints, `gist` nem `tstzrange`; os testes mentiriam exatamente sobre a invariante central. Rejeitada também SQLite em teste pelo mesmo motivo (ADR-0004) |
| **Postgres compartilhado de ambiente de teste** | Um container só para toda a suíte | Rejeitada: testes se sujam entre si, falham de forma não determinística e a migration de um branch quebra o colega. Testcontainers dá uma instância isolada e descartável por suíte |
| **Sem teste de arquitetura** (confiar em revisão) | Zero manutenção de regra | Rejeitada: as regras R1–R8 do ADR-0001 e a Premissa IV não são impostas pela compilação — módulos são namespaces na mesma assembly. Sem teste de arquitetura, a fronteira degenera em silêncio |
| **Cobertura ignorada / medida só "para relatório"** | Entrega mais rápida | Rejeitada: a Premissa I [B] fixa 85% e o portão. Além disso, o valor real do número aqui é impedir que a fatia vertical de ADR-0013 entre sem teste de erro |
| **Testes E2E no navegador (Playwright/Cypress) como base** | Cobre o fluxo do usuário de ponta a ponta | **Adiada** como base: lenta e frágil para ser portão de cada PR por fatia. Mantida como evolução legítima depois da primeira entrega, cobrindo os percursos HU-006 → HU-008 e HU-010. Revisitar por novo ADR |
| **xUnit + Testcontainers + teste de arquitetura + Vitest, com Sonar no portão** — **adotada** | Exige Docker no ambiente de dev de quem roda a suíte de integração | **Adotada** |

## Decisão

### Ferramentas fixadas

| Papel | Ferramenta |
|---|---|
| Runner backend (unidade, integração, arquitetura) | **xUnit** (ADR-0002) |
| Banco nos testes de integração | **Testcontainers for .NET — módulo Postgres**, com a **mesma imagem da desenvolvimento** (`postgres:17-alpine`, ADR-0012), migrations aplicadas de verdade |
| Teste de arquitetura | **biblioteca de teste de arquitetura para .NET** no projeto `tests/ArchitectureTests` — a biblioteca de referência do ecossistema é o **ArchUnitNET** (hoje mantido como `LukasNiessen/ArchUnitNET`, parte do ArchUnitEverything, com implementação/namespace em transição de nomenclatura; **fixamos a capacidade, não o pacote** — a escolha do pacote e da versão entra no primeiro PR que escrever o teste, e o teste de arquitetura é o artefato, não a lib) |
| Cliente | **Vitest** (runner padrão do Angular) + **Angular Testing Library**; **MSW** para simular o contrato HTTP nos testes de service/feature |
| Análise estática e cobertura no portão | **SonarQube** com regras da constituição (complexidade cognitiva, duplicação) + relatório de cobertura do conjunto (cobertura por projeto, consolidada ≥ **85%**) |
| Portão | **GitHub Actions** (ADR-0013): `build → análise → unitários → integração (Testcontainers) → arquitetura → cobertura`, tudo no PR |

### Pirâmide e o que cada nível é obrigado a provar

**Unidade (sem I/O, sem banco, sem rede)** — Domain e casos de uso da Application: invariantes de agregado, máquina de estados da consulta, cálculo de horários livres com datas fixas (fuso, horizonte, exceção, duração), autorização por vínculo/titular/dono, composição de `Result` (ADR-0008). Regra de escrita: asserção sobre o `Result` e seus códigos, **nunca** capturar exceção para validar regra (Premissa X [B]).

**Integração (Testcontainers-Postgres)** — o que só o banco prova, obrigatoriamente:
- migration completa aplica sobre banco vazio **e** cria `btree_gist` + as restrições de exclusão do ADR-0005;
- duas escritas concorrentes do mesmo intervalo do mesmo profissional → uma falha com o erro de negócio esperado;
- dois pacientes disputando o mesmo horário → só um cria consulta (HU-008, critério 2);
- paciente com consulta marcada é bloqueado em horário sobreposto, inclusive com outro profissional (HU-008, critério 3);
- remarcação que colide no novo horário → transação desfaz e a consulta permanece no horário original (HU-010, critério 3);
- cancelar libera o horário, que volta a ser agendável (HU-009, critério 2);
- bloqueio de disponibilidade colidindo com consulta existente é recusado com aviso (HU-007, critério 3);
- índices de busca (HU-006) e paginação/contagem executadas no banco (Premissa V);
- violação de restrição chega como o `ProblemDetails`/`Result` esperado na borda HTTP, **nunca** como 500 com pilha (ADR-0008).

**Arquitetura (`tests/ArchitectureTests`)** — tradução literal das regras declaradas, bloqueando o PR:
- R3/Premissa IV: `Domain` e `Application` não referenciam EF Core, Npgsql nem ASP.NET;
- R4/Premissa III: entidade de `Domain` sem atributo/atributo de framework;
- R5/Premissa III: `Api` não contém regra de negócio (convenção: endpoint chama um caso de uso; tipos de regra não podem residir no namespace `Api`);
- R1/R7: módulo nenhum acessa `DbSet`/entidade interna de outro módulo; um agregado tem um único escriba;
- R2/R8: comunicação entre módulos só por contrato da Application, e grafo de contratos entre módulos sem ciclo — exceto o par declarado Availability ↔ Scheduling (ADR-0001);
- Premissa X: existe **um único** tipo de resultado no sistema; `Domain`/`Application` não lançam nem capturam exceção de base técnica;
- Premissa VIII: nomenclatura `Deve_[Comportamento]_[Condicao]` respeitada em toda a suíte backend (analisador do projeto de teste).

**Cliente (Vitest + Testing Library + MSW)** — regra de tela e contrato: formulários reativos validando e enviando, estado de erro vindo do `ProblemDetails` tipado (HU-002 duplicado, HU-008 indisponível, HU-012 sem vínculo), estados carregando/vazio/erro, guard de rota por papel (HU-005), nomenclatura da Premissa VIII também aqui verificada pelo linter.

### Regras de qualidade verificadas no portão

- **Cobertura ≥ 85%** medida pela suíte executada, consolidada entre backend e cliente (Premissa I [B]). Código sem teste não entra; exceções à regra não existem na constituição.
- **Teste de integração é obrigatório** sempre que a mudança tocar schema, constraint, consulta paginada, autorização por recurso, worker de notificação ou migration — não é opcional "quando der tempo" (as garantias do ADR-0005/0009 não têm outra prova).
- **Teste de arquitetura bloqueante**; uma regra nova entre módulos nasce com a regra do teste correspondente.
- **Análise estática (Sonar)**: complexidade cognitiva acima do limiar da constituição, duplicação e *code smell* bloqueiam (Premissas II e IX).
- **Segurança**: os casos do ADR-0007 (senha nunca em log, refresh rotativo e reaproveitado revogando a cadeia, token de recuperação de uso único, autorização de papel e de recurso, resposta de recuperação que não enumera contas) são testes dedicados; a conformidade com `docs/arquitetura/estrategia-de-seguranca.md` é verificada nessa suíte.
- **Dados de teste** são construídos por *builders/objects* explícitos por caso, sem banco de dados compartilhado entre testes e sem *sleep* em teste de worker — o relógio entra por abstração (o lembrete de 24h da ADR-0009 é testado com relógio controlado).
- **Cada fatia vertical de ADR-0013 entra com o ciclo completo**: teste que falha → mínimo → verde (Premissa I, TDD do `ape-pair`).

## Justificativa

As três garantias mais caras do VIVORA — não-sobreposição de agenda, atomicidade da remarcação e autorização de prontuário — são propriedades do banco e da transação, não de uma função isolada; logo a única estratégia honesta roda as mesmas constraints do ambiente real via Testcontainers (ADR-0004 escolheu o Postgres justamente por esse mecanismo). As fronteiras de módulo e camada do ADR-0001/0002 são invisíveis ao compilador, então o teste de arquitetura é o que transforma uma decisão de arquitetura em bloqueio de PR (Premissa IX) — sem ele, o monolito modular vira monolito em camadas em três meses. Cobertura 85% no portão existe porque a entrega por fatia vertical (ADR-0013) só é segura se o caminho de erro de cada HU estiver coberto, e são justamente os caminhos de erro (HU-008, HU-010, HU-012) que o produto vende como confiabilidade.

## Consequências

### Positivas

- As constraints do ADR-0005 têm prova executável: concorrência deixa de ser "acredite no código".
- Migration quebra no PR, não na subida do ambiente (inclusive a criação de extensão).
- As regras R1–R8 e a Premissa IV viram falha de build legível, com a regra escrita como frase.
- Número de cobertura e nomenclatura fora da discussão de revisão: o portão decide (Premissas I e VIII).
- Testes de cliente cobrem o contrato real (MSW + tipos do ADR-0008), pegando divergência de fronteira antes da integração.
- Mesma imagem de banco em dev, teste e produção: a classe de bug "aqui funciona some" desaparece (ADR-0004).

### Negativas

- **Docker passa a ser pré-requisito de desenvolvimento** para rodar a suíte completa; sem ele, só os unitários rodam — e o dev pode passar sem ver a falha de integração. O ADR-0012 e a skill de docker endereçam isso, mas a fricção é real.
- Suíte de integração mais lenta que unidade pura; exige manter Testcontainers em cache e a suíte de integração enxuta para não estourar o tempo do PR.
- Teste de arquitetura é **custoso de manter**: toda mudança de convenção de namespace exige atualizar as regras, e regras mal escritas geram falso positivo que a tentação é desativar — desativar regra do portão é decisão de revisão, não do autor.
- A biblioteca de teste de arquitetura está em transição de nomenclatura no ecossistema (ArchUnitNET/ArchUnitSharp): pode haver mudança de pacote/namespace entre versões — por isso a decisão fixa a capacidade e o projeto `ArchitectureTests`, não a versão.
- Cobertura 85% não garante qualidade de teste; é possível cumprir o número com teste raso. O Sonar e a revisão (com a constituição) são o contrapeso.
- Sem E2E no navegador nesta entrega, o percurso completo HU-006 → HU-008 → HU-010 não é provado de ponta a ponta; fica como evolução registrada.
- Relógio e concorrência precisam de abstração/disciplina para serem testáveis; o worker do ADR-0009 é a parte mais difícil de testar bem.

## Impactos nas Histórias de Usuário

| HU | O que a estratégia de testes exige para ela ser entregue |
|---|---|
| HU-001 | Testes de cliente da landing: conteúdo das seções, layout responsivo em *breakpoint* (critério 3), ausência de links de fases futuras |
| HU-002 | Unidade: invariante de conta e política de senha; integração: e-mail único no banco e token de recuperação de uso único/expirado; cliente: tela de erro de e-mail duplicado e fluxo de recuperação (critérios 2 e 4) |
| HU-003 | Unidade: credenciamento incompleto e status pendente; integração: FK do catálogo e conta com papel `profissional` funcionando sem estar aprovada (critério 5) |
| HU-004 | Unidade: publicação exige credenciamento aprovado; integração: perfil incompleto fora do índice de busca; cliente: edição e publicação |
| HU-005 | Unidade: rejeição exige motivo; integração/HTTP: não-admin recebe 403; cliente: fila do admin e reenvio após rejeição (critérios 4 e 6) |
| HU-006 | Integração: índice composto (especialidade, cidade/região), paginação e contagem no banco; unidade: perfil incompleto/não aprovado não aparece; cliente: estado vazio (critério 4) |
| HU-007 | Unidade: faixas sobrepostas, duração fora da faixa, exceção inválida, **cálculo de livres com fuso e horizonte**; integração: bloqueio colidindo com consulta (critério 3) e edição preservando consultas (critério 5) |
| HU-008 | **Prova central da estratégia**: concorrência do mesmo horário, disputa entre dois pacientes, auto-sobreposição do paciente e a ausência de consulta criada na falha (critérios 1, 2, 3) — só com Testcontainers |
| HU-009 | Unidade: máquina de estados (agendada/cancelada/realizada) e dono da consulta; integração: cancelar libera o intervalo; cliente: ações visíveis só ao dono |
| HU-010 | Integração: **transação da remarcação** — sucesso move o intervalo, fracasso mantém a consulta original (critérios 2 e 3), consulta passada recusada (critério 4) |
| HU-011 | Integração com relógio controlado: notificação criada junto do agendamento, lembrete disparado em 24h, vencimento reescrito na remarcação e não disparado no cancelamento, retentativa de SMTP com falha simulada (critérios 1, 2, 3 e sugestão da própria HU) |
| HU-012 | Unidade: vínculo e consulta realizada como pré-condição; HTTP: sem vínculo → 403 (critério 4); cliente: registro vinculado à consulta |
| HU-013 | Integração: leitura agregada cronológica paginada e ordenação determinística; unidade: vínculo sobrevive ao cancelamento (critério 3) e sem vínculo → negado (critério 4) |
| HU-014 | Unidade: pedido exige vínculo; HTTP: 403 para sem vínculo (critério 3); integração: pedido aparece no histórico do paciente |
| HU-015 | Unidade/HTTP: titular tem acesso e terceiro é negado (critério 3); integração: sem cópia de dado clínico por perfil; cliente: linguagem legível e filtro do histórico |

## Referências

- `docs/engenharia/constitution.md` — Premissas I, II, VIII, IX, X (e VI para a varredura)
- `.ape/config.yaml` — `testes: xunit`, `cobertura_minima: 85`, `ci_portao: github-actions`
- ADR-0001 (R1–R8 traduzidas em regras), ADR-0002 (projetos de teste), ADR-0003 (Vitest/MSW), ADR-0004/0005 (o que precisa do Postgres real), ADR-0007 (casos de segurança), ADR-0009 (worker com relógio controlado), ADR-0012 (imagem usada pelo Testcontainers), ADR-0013 (o portão onde isso roda)

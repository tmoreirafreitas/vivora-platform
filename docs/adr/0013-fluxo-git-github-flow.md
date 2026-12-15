# ADR-0013: Fluxo de trabalho de Git — GitHub Flow com *conventional commits* e PR por fatia vertical

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D6)
**Data:** 08/12/2026
**Relacionados:** ADR-0011 (portão que bloqueia o PR), ADR-0001/0002/0003 (entrega por fatia atravessa as três bases), ADR-0004/0005 (migrations no fluxo), ADR-0009 (deploy único)

## Contexto

O VIVORA é um monolito modular com uma SPA (ADR-0001): um único artefato de backend implantável e um único cliente. A unidade de entrega definida pelo processo é a **fatia vertical** — uma história (ou um pedaço dela) atravessando banco, backend e frontend, com TDD (Red-Green-Refactor) — e as quinze histórias da primeira entrega têm exatamente esse formato (HU-007 toca `availability`, endpoints e a grade semanal; HU-008 toca constraint, caso de uso e calendário). O ADR-0011 definiu um portão de CI que bloqueia: build, análise estática, unitários, integração com Testcontainers, teste de arquitetura e cobertura ≥ 85%. Não existe repositório Git iniciado ainda — o repositório e a proteção de ramo serão criados pelo setup de Git (`ape-git`) — e não há requisitos de versões planejadas, janelas de lançamento ou sustentação de múltiplas linhas de produto no backlog; o produto será entregue continuamente, HU por HU.

## Problema

Como organizar ramos, revisão e integração de modo que: (a) o portão de qualidade do ADR-0011 seja obrigatório e não contornável; (b) uma fatia vertical que toca três bases (Postgres/EF, .NET, Angular) entre num único PR revisável, e não em três PRs dessincronizados que deixam o ramo principal quebrado no meio; (c) migrations (ADR-0004/0005) não gerem conflito silencioso entre trabalho paralelo; (d) o histórico responda, meses depois, "por que isto mudou e qual história pediu"? E, com uma equipe pequena e um único deployável, como evitar o custo de coordenação de um modelo de branches pesado?

## Alternativas consideradas

| Alternativa | Quando serve | Por que foi rejeitada para o VIVORA |
|---|---|---|
| **Git Flow** (`develop`, `release/*`, `hotfix/*`, `feature/*`) | Lançamentos versionados com janelas planejadas e múltiplas linhas de sustentação | Pesado para um único deployável com uma equipe: `develop` + `release` cria branches de longa duração, *merge* frequente para `main` e retrabalho de sincronização. Não há plano de release nem versão sustentada no produto; o ADR-0011 já coloca qualidade no PR, não na release branch |
| **Trunk-Based Development puro** (commits diretos no tronco, *feature flags*) | Equipe grande e madura, integração várias vezes ao dia, infraestrutura de *flags* | Exige *feature flags* para esconder trabalho incompleto — infraestrutura que o VIVORA não tem e não justifica (Premissa II) — e revisão por PR não é nativa do modelo, o que enfraquece o portão humano exigido pelo ADR-0011 e pela revisão de segurança (ADR-0007) |
| **Branch por camada** (`feature/HU-008-db`, `feature/HU-008-api`, `feature/HU-008-ui`) | Equipes distintas por camada | Rejeitada: contradiz a fatia vertical; deixaria a migration esperando a API e o contrato de erro (ADR-0008) mudando em dois ramos ao mesmo tempo |
| **Long-running branch por história inteira** | Isolamento total | Rejeitada: história grande vira branch de semanas, conflito de migration garantido e o portão do ADR-0011 só é exercitado no fim |
| **GitHub Flow** (tronco sempre verde + branch curto + PR com portão) — **adotada** | Entrega contínua, um só deployável, equipe pequena | **Adotada** (D6), com *conventional commits* e regra de fatia vertical |

## Decisão

O VIVORA usa **GitHub Flow**: um ramo principal sempre verde (`main`), ramos de trabalho curtos a partir dele, e **todo** código entra por **pull request** com o portão do ADR-0011 obrigatório e revisão aprovada. Não existem `develop`, `release/*` nem `hotfix/*`.

Regras vinculantes:

1. **Ramo curto e nomeado**: `tipo/escopo-assunto` em inglês — `feat/hu-008-scheduling-conflict-guard`, `fix/hu-010-remark-atomicity`, `chore/add-btree-gist-migration`. Vida útil medida em dias; branch de semanas é sinal de que a fatia deve ser quebrada.
2. **Um PR = uma fatia vertical completa** (ou um incremento entregável dela). Migration + backend + frontend da mesma capacidade entram no mesmo PR, porque a migration do ADR-0005 e o vocabulário de erro do ADR-0008 perdem o sentido separados. PR que só faz "o lado do banco" é rejeitado por este ADR.
3. **Tamanho de PR**: revisável de uma vez. Passou do tamanho de uma fatia de HU, divide-se em incrementos que mantenham o tronco verde.
4. **O portão é o gate, não o revisor**: build + análise estática + unitários + integração (Testcontainers) + teste de arquitetura + cobertura ≥ 85% (Premissas I e IX) precisam estar verdes, e o merge é proibido com falha. Proteção de ramo é do setup de Git (`ape-git`).
5. **Commits seguem *conventional commits***: `feat`, `fix`, `refactor`, `test`, `docs`, `perf`, `build`, `ci`, `chore`, com escopo do módulo quando aplicável — `feat(scheduling): impede sobreposição de agenda do paciente`. Quebra de contrato de API usa `!` e nota `BREAKING CHANGE` (o contrato publicado no Scalar, ADR-0002, é afetado). A nomenclatura é **em inglês** e o corpo do commit explica o *porquê*, não o *o quê*.
6. **Referência à história** no corpo do commit ou na descrição do PR (`HU-008`), para que o histórico ligue código a backlog.
7. **Migrations no fluxo**: migration aplicada nunca é editada — cria-se a seguinte (ADR-0004). PR que adiciona migration precisa dizer como reaplicar em banco existente e o que fazer se houver linhas conflitantes (o caso do `EXCLUDE` do ADR-0005). Migration e código que a consome no mesmo PR.
8. **Revisão de código é obrigatória** e usa a régua da constituição (`docs/engenharia/constitution.md`) mais as regras de módulo R1–R8 (ADR-0001); PR que toca autenticação, autorização, prontuário ou e-mail passa também pela checagem de segurança (ADR-0007 e `docs/arquitetura/estrategia-de-seguranca.md`).
9. **Rebase em vez de merge bagunçado**: manter o histórico linear sobre `main` para leitura fácil; proibido force-push em ramo compartilhado.
10. **Release/tag**: sem janelas de release no fluxo. Marca-se versão por *tag* semântica quando houver implantação (v0.x na primeira entrega), e CHANGELOG nasce dos commits convencionais. Se o produto passar a exigir janelas de lançamento sustentadas, este ADR é revisitado.

## Justificativa

Com um único deployável e uma equipe pequena, o custo do Git Flow é pago em coordenação (dois ramos longos, *merges* de release) e o benefício — planos de lançamento e linhas de suporte — não existe no VIVORA. O trunk-based puro resolveria a frequência, mas exigiria *feature flags* para esconder HU incompleta, uma infraestrutura sem caso de uso (Premissa II), e enfraqueceria o ponto de revisão humana que protege justamente as partes sensíveis (prontuário e credencial). O GitHub Flow mantém o tronco sempre verde porque o portão do ADR-0011 já faz o trabalho que o `develop` faria manualmente, e a exigência de PR por fatia vertical é o que faz a migration do ADR-0005, o `Result` do ADR-0008 e a tela do ADR-0003 chegarem juntos — que é a única forma de o tronco permanecer funcional. *Conventional commits* dão histórico legível e permitem gerar CHANGELOG e detectar quebra de contrato sem esforço extra.

## Consequências

### Positivas

- Tronco sempre verde com verificação automática: o merge é uma decisão de máquina + uma decisão de revisão, não de confiança.
- A fatia vertical vira a unidade do fluxo, alinhando Git com TDD e com o processo de entrega.
- Migration e código que a usa no mesmo PR: impossível subir o backend apontando para um schema que ainda não existe.
- Histórico pesquisável: `git log --grep HU-008` responde o que foi feito para a história; `feat(scheduling)!` marca quebra de contrato.
- `main` é sempre implantável, o que combina com o deploy único do monolito (ADR-0001/0009).
- Sem branches de release para sincronizar: menos conflito e menos *merge* de retorno.

### Negativas

- **Sem ambiente de staging natural** no modelo: sem `release/*`, a validação pré-produção precisa de ambiente separado por fora do Git, ainda não definido (aberto).
- Sem *feature flags*, trabalho incompleto não pode ficar no tronco sem ficar visível — isso força fatias pequenas e obriga a quebrar HU grande em incrementos, o que exige disciplina de quem planeja.
- `main` sempre verde depende do portão ser rápido; se a suíte de integração (Testcontainers, ADR-0011) ficar lenta, a tentação de afrouxar o portão aparece.
- PR grande por acidente é o modo de falha típico desse fluxo: uma fatia de HU-007 (grade + calendário) pode virar PR enorme, difícil de revisar.
- Migration em ramo longo que ficou para trás conflita com migration de outro ramo (numeração do EF); a regra de ramo curto é a mitigação, não um mecanismo.
- Sem janelas de release, um defeito em produção atinge a versão inteira; a resposta é *revert* do PR, que funciona bem para fatia vertical mas é ruidoso quando o PR tocou migration (revert não desfaz dado).
- Depende de proteção de ramo ser configurada corretamente; sem ela, o ADR-0011 vira sugestão.

## Impactos nas Histórias de Usuário

| HU | Como o fluxo organiza a entrega |
|---|---|
| HU-001 | PR de cliente (`feat(client): landing page`) — sem migration; primeiro PR do projeto, estabelecendo o formato de PR e o portão |
| HU-002 | PR com migration de conta + Identity (senha, recuperação) + rotas de `auth` + tela; inclui `chore` de seed de admin (ADR-0007). Convenção: `feat(identity): ...` referenciando HU-002 |
| HU-003 | PR único: migration de credenciamento + Profiles + formulário em duas partes; o contrato de Identity consumido (ADR-0001/R2) entra junto, para o tronco nunca ficar com cadastro incompleto |
| HU-004 | PR de perfil público com migration de local único e especialidades |
| HU-005 | PR de validação do administrador: política de papel no endpoint (403) + fila + notificação de rejeição, no mesmo PR (ADR-0009) |
| HU-006 | PR de busca com migration de índice composto + endpoint paginado + tela com estado vazio — exemplo canônico de fatia vertical |
| HU-007 | Provavelmente **o PR mais arriscado de estourar o tamanho** (grade + duração + exceções + calendário de exceções): este ADR exige quebrá-lo em incrementos verdes (1) grade e duração, 2) exceções, 3) conflito com consultas, 4) tela |
| HU-008 | PR com migration das `EXCLUDE`/`btree_gist` (ADR-0005) **+** o mapeamento de violação em `Result` (ADR-0008) **+** a tela de "horário indisponível" — separar os três deixaria o tronco com a garantia sem a mensagem |
| HU-009 | PR de agenda do profissional, cancelamento e "marcar realizada" |
| HU-010 | PR de remarcação atômica, incluindo o teste de integração de transação (ADR-0011) — `fix`/`feat` com escopo `scheduling` |
| HU-011 | PR de notificações + worker + templates de e-mail; o ajuste de `localhost:1025` (ADR-0012) já existe, então o PR não toca infra |
| HU-012 | PR de registro de atendimento com autorização por vínculo — PR de área sensível: passa pela checagem de segurança |
| HU-013 | PR de lista de pacientes e leitura agregada do prontuário; quebra de contrato de API aqui exigiria `!` + `BREAKING CHANGE` |
| HU-014 | PR de pedido de exames reusando vínculo e prontuário |
| HU-015 | PR de acesso do titular ao histórico — autorização de titular + telas do paciente, com teste de negação a terceiro |

## Referências

- `docs/engenharia/constitution.md` — Premissas I, VII, VIII (nomenclatura em inglês no commit é coerente com código em inglês), IX
- `.ape/config.yaml` — `fluxo_git: github-flow`, `commits: conventional`
- `.ape/memory.md` — decisão D6 (Git Flow e trunk-based avaliados e rejeitados)
- ADR-0011 (o portão que torna o tronco verde possível), ADR-0001/0002/0003 (o que uma fatia atravessa), ADR-0004/0005 (regras de migration no fluxo)

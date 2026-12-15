# Identidade visual — VIVORA

**Atualizado:** 2026-12-11 (repaginação "Hora marcada") · **Território:** `ape-docs` · **Fontes:** paleta e tipografia definidas pelo usuário e fixadas no [ADR-0003](../adr/0003-stack-frontend-angular22.md) §Contexto · kit **Optimus UI** ([ADR-0003](../adr/0003-stack-frontend-angular22.md)) · acessibilidade exigida pela [constituição](../engenharia/constitution.md) (Premissa II) e pelo kit (WCAG 2.1 AA)

> A identidade visual do VIVORA — **moderna, minimalista, elegante e fluida, consistente e responsiva** — é **característica central do produto, não acabamento** (AGENTS.md). Este documento é a referência única de como ela é aplicada em qualquer tela; nenhuma tela define cor, fonte ou espaçamento por conta própria.

---

## 1. Princípio único: tudo entra por token

> **Mudar cor, fonte ou espaçamento é editar token, não percorrer templates.**

Esse é o protetor da característica central do produto, escolhido no [ADR-0003](../adr/0003-stack-frontend-angular22.md):

- **Proibido** estilo inline, cor literal (`#...`) ou `px` de marca dentro de componente.
- Todo componente consome **apenas o nível semântico** dos tokens; o nível de marca (paleta/tipografia) aparece uma única vez, na definição.
- O kit de UI é usado por **wrappers finos em `shared/`** — a camada visual do kit que aparece na tela é a nossa, aplicada por tokens; trocar de kit no futuro toca `shared/`, não as features.
- Grade semanal (HU-007), calendário de horários (HU-008) e agenda (HU-009) são montados com componentes básicos do kit: **a fluidez dessas telas é feita por tokens e layout, não por componente comprado**.

## 2. Paleta "Hora marcada" e papéis semânticos

**Repaginação de 2026-12-11.** O horário é a matéria do produto, e a identidade passa a falar a língua do relógio: numerais grandes, uma régua do dia e **um único acento quente (âmbar) reservado ao "agora"**. O verde-petróleo `#0F766E` foi **preservado** como âncora da marca. É a justificativa [I] da Premissa XI: a identidade aprovada continua como referência, e a evolução troca o entorno, não o rosto. A cor só aparece na tela pelo papel que ocupa:

| Cor | Token de marca | Papel semântico | Onde aparece | Onde **não** pode aparecer |
|---|---|---|---|---|
| `#102A27` tinta | `--marca-cor-tinta` | **Texto e superfície escura** | texto principal, títulos, trilho do profissional, bilhete da próxima consulta, rodapé, painel do portal de acesso | — |
| `#0F766E` petróleo | `--marca-cor-primaria` | **Ação e identidade** | botão primário, link de ação, item ativo, horário selecionado | — (AA como texto em todas as superfícies claras, §3) |
| `#F3F6F4` porcelana | `--marca-cor-porcelana` | **Fundo da aplicação** | fundo de página e texto sobre tinta | bloco de destaque |
| `#FFFFFF` branco | `--marca-cor-branco` | **Superfície** | painel, cartão, campo, lista | fundo global |
| `#DCEFE9` menta / `#B9E3D8` menta-forte | `--cor-superficie-suave` / `--cor-superficie-marcada` | **Superfície suave / ocupado** | chips, selos, mensagem não lida; bloco de atendimento na régua | texto |
| `#E8A33D` âmbar-agora | `--cor-agora` | **O instante presente** | agulha da régua, ponto da data de hoje, ponto do logotipo, marcador do item ativo no trilho | **texto sobre fundo claro** (2,2:1); como texto, só sobre tinta |
| `#14B8A6` turquesa | `--cor-destaque` | **Foco** | anel de foco de teclado | texto sobre claro |

Feedback (erro, sucesso, aviso) tem cor de texto e **fundo suave** próprios (`--cor-erro-suave`, `--cor-sucesso-suave`, `--cor-aviso-suave`), definidos uma vez. Avisos e alertas usam fundo suave em vez da antiga borda lateral colorida.

Regra de composição: fundo porcelana, objeto branco, texto e peças de peso em tinta, ação em petróleo, âmbar só para o "agora". A ousadia fica em um lugar só (numerais e régua); o resto é quieto.

### 2.1 Superfícies escuras

A tinta substitui o antigo azul-noite como superfície escura (`--cor-superficie-escura`). Aparece no trilho da estação de trabalho, no bilhete "Próxima consulta" do paciente, no painel do portal de acesso, no bloco de funcionalidades da landing e no rodapé. Texto sobre ela: `--cor-texto-sobre-escura` (porcelana) e `--cor-texto-suave-sobre-escura` (neblina `#A8BCB6`). O cabeçalho público e a barra do paciente usam vidro **claro** (`--cor-vidro-cabecalho`), desenhado num pseudo-elemento `::before`. Um `backdrop-filter` no próprio cabeçalho viraria o bloco de contenção da barra de abas fixa do celular e a puxaria para o topo.

## 3. Contraste verificado (WCAG 2.1 AA)

Razões calculadas pela fórmula de luminância relativa da WCAG (limiares AA: 4,5:1 texto normal; 3:1 texto grande e limite de controle):

| Par | Razão | Veredito |
|---|---|---|
| tinta `#102A27` sobre branco | 15,2:1 | ✅ AAA |
| tinta sobre porcelana `#F3F6F4` | 14,0:1 | ✅ AAA |
| tinta sobre menta `#DCEFE9` / menta-forte `#B9E3D8` | 12,7:1 / 10,9:1 | ✅ AAA |
| branco sobre petróleo `#0F766E` (botão) | 5,5:1 | ✅ AA |
| petróleo como texto sobre branco / porcelana / menta | 5,5 / 5,0 / 4,6:1 | ✅ AA |
| texto suave `#4A5D59` sobre branco / porcelana | 7,0 / 6,4:1 | ✅ AAA / AA |
| petróleo-ativo `#134E4A` sobre menta (selos) | 7,9:1 | ✅ AAA |
| porcelana sobre tinta | 14,0:1 | ✅ AAA |
| neblina `#A8BCB6` sobre tinta | 7,6:1 | ✅ AAA |
| âmbar `#E8A33D` sobre tinta | 7,0:1 | ✅ AA (texto permitido só aqui) |
| âmbar sobre branco | 2,2:1 | ❌ só gráfico |
| erro `#B42318` sobre branco / erro-suave | 6,6 / 5,7:1 | ✅ AA |
| tinta sobre aviso-suave / sucesso-suave | 13,6 / 13,4:1 | ✅ AAA |
| borda de controle `#7F928C` sobre branco / porcelana | 3,3 / 3,0:1 | ✅ 1.4.11 (limite de campo) |

A borda de controle foi escurecida de `#A9BAB4` (2,0:1) para `#7F928C` durante a verificação, para que o limite dos campos atenda à WCAG 1.4.11. A borda de cartão (`--cor-borda`) é decorativa: o cartão é identificado pelo conteúdo, não pela linha.

## 4. Tipografia

| Uso | Fonte | Nota |
|---|---|---|
| Títulos e numerais | **Bricolage Grotesque** (variável) | grotesca com eixo óptico; em tamanho grande tem a presença de um mostrador. Numerais de horário: classe `.numeral-hora` (tabulares, peso 600, `letter-spacing -0.04em`) |
| Texto e interface | **Instrument Sans** (variável) | neutra e legível em tamanho pequeno; numerais tabulares em agenda, horários e datas |

Escala: `h1` 1,875rem; títulos de página clamp(1,75–2,25rem); `h2` 1,375rem; hero clamp(2,5–4,5rem); numeral de horário clamp(3–5,5rem); apoio 13px, nunca menos. Carregamento self-hosted por `@fontsource-variable/bricolage-grotesque` e `@fontsource-variable/instrument-sans` (array `styles` do `angular.json`). Os pacotes de Manrope e Inter foram removidos.

## 4.1 Três ambientes de navegação (Premissa XI)

| Ambiente | Casca | Composição | Celular |
|---|---|---|---|
| **Vitrine pública** (anônimo) | `site-header` + `site-footer` | cabeçalho claro fixo ao rolar; âncoras de seção **só na landing** (`[secoes]="true"`); busca e perfil público abertos | a busca fica como ícone com rótulo acessível |
| **Paciente** | `CascaPaciente` | barra superior clara com navegação em pílulas (Início, Buscar, Consultas, Notificações, Cadastro), coluna de conteúdo de 62rem | o **mesmo** `nav` desce para abas inferiores |
| **Profissional e administração** | `CascaTrabalho` | trilho lateral em tinta com navegação agrupada (Atendimento × Consultório; Operação para admin), barra de contexto com a data de hoje, área larga de até 88rem | trilho vira barra superior; o mesmo `nav` vira abas inferiores em tinta |

`AppShell` apenas despacha: sessão de paciente → `CascaPaciente`; qualquer outro papel autenticado → `CascaTrabalho` (papel desconhecido: casca sem navegação, mas com usuário e saída); anônimo → vitrine. Rótulos curtos no celular mantêm o nome acessível completo (`aria-label`, WCAG 2.5.3). O portal de acesso (entrar, cadastro, recuperar) tem composição própria: painel de tinta com o numeral "14:30" decorativo e o formulário ao lado.

## 4.2 Padrões reutilizáveis

- **Régua do dia** (`shared/regua-do-dia`), a assinatura: horas de 08h a 18h, estendidas para caber qualquer atendimento; atendimentos como blocos na posição real; agulha âmbar do "agora" só no dia de hoje. Tem rolagem horizontal focável e resumo acessível ("Régua de …: N atendimentos entre Xh e Yh"). Usada na home do profissional e na vista diária da agenda.
- **Bilhete**: consulta como canhoto (dia e mês) separado por picote tracejado do conteúdo. A próxima consulta do paciente é um bilhete em tinta com o numeral do horário. Consulta cancelada usa contorno tracejado e texto suave, nunca só cor.
- **Trilho segmentado**: filtros e vistas como uma peça só, com o item ativo em tinta (agenda, minhas consultas).
- **Lista em painel**: itens de lista num único painel branco separados por fio (agenda, notificações, bloqueios, prévia), em vez de cartões repetidos com sombra.
- **Ícones** (`shared/icone`): SVG de linha inline, sempre `aria-hidden`; o texto ou o `aria-label` do controle carrega o nome.

## 5. Tokens: três níveis, mapeados ao Optimus UI

O [ADR-0003](../adr/0003-stack-frontend-angular22.md) define tokens SCSS em **três níveis** (`tokens de marca` → `tokens semânticos` → `tokens de componente`) e o Optimus UI é escolhido também porque traz **design tokens em três níveis** e modo *unstyled*. O mapeamento entre os dois sistemas é a disciplina que o risco registrado do ADR pede: **um único lugar alimenta os dois**.

```text
VIVORA_CLIENT/src/styles/
  tokens/
    _brand.scss        # nível 1 — marca: paleta VIVORA, escala tipográfica, escala de espaço, raios, sombras
    _semantic.scss     # nível 2 — semântica: --cor-acao, --cor-fundo, --cor-superficie, --cor-superficie-suave,
                       #            --cor-texto, --cor-destaque-foco, --cor-erro, --cor-sucesso, --cor-aviso +
                       #            camadas escuras (§2.1): --cor-superficie-escura(-profunda), --cor-vidro-cabecalho,
                       #            --cor-texto(-suave)-sobre-escura, --cor-destaque-sobre-escuro,
                       #            --cor-borda-sobre-escura, --cor-brilho-destaque(-fraco)
    _components.scss   # nível 3 — componente: --altura-controle, --raio-card, --sombra-card, --gap-grade,
                       #            --sombra-elevado, --sombra-vitrina, --altura-cabecalho, --largura-conteudo...
  base/
    _reset.scss        # reset mínimo
    _typography.scss   # aplicação de Bricolage Grotesque/Instrument Sans pela escala, .numeral-hora
    _a11y.scss         # :focus-visible com anel --cor-destaque-foco, utilitário visualmente-oculto, utilitários de teclado
  theme/
    _optimus.scss      # ÚNICO ponto de contato: tokens VIVORA → tokens de design do Optimus UI
                       # (primary, surface, foco e estado do kit recebem os valores do nível 1/2)
  styles.scss          # ordem: brand → semantic → components → theme/optimus → base
```

Regras de consumo (verificáveis em revisão — risco registrado no ADR-0003 é exatamente essa divergência):

1. Componente de feature usa **nível 2** (semântico) ou **nível 3** (componente). Nunca nível 1, nunca hex.
2. O **único** arquivo que conhece o kit é `theme/_optimus.scss`: é ele que traduz `--cor-acao` no `primary` do Optimus, `--cor-fundo`/`--cor-superficie` no sistema de *surface*, o anel de foco no estado de foco do kit. Wrappers em `shared/` (ADR-0003) ficam finos porque a aparência vem do tema.
3. Se a camada visual do kit se tornar insustentável, o **modo *unstyled*** é a saída prevista: os mesmos tokens alimentam componentes sem tema do kit — a identidade não muda.

## 6. Mobile-first, responsivo e fluido

Responsividade é **critério de aceitação** em várias HU (HU-001, HU-006, HU-007, HU-008, HU-010) e decisão de produto (AGENTS.md):

- **Mobile-first:** o CSS base é o layout de tela pequena; ajustes com `min-width` — nunca o contrário.
- Pontos de quebra funcionais, não por aparelho: uma coluna no celular → lista/cartões lado a lado na busca (HU-006) → grade semanal com rolagem horizontal controlada no desktop (HU-007/HU-009).
- Alvos de toque ≥ 44×44px em agenda e calendário (dedo no celular é o caso real de HU-008).
- Estados **carregando / erro / vazio** explícitos em toda tela ([ADR-0003](../adr/0003-stack-frontend-angular22.md)); estado vazio **claro e desenhado** na busca é critério literal de HU-006.
- Transições curtas (150–200ms) de hover/foco/seleção para a fluidez pedida pelo produto; entrada de composição é mais longa e suave (`--duracao-entrada` 550ms) e a navegação por âncoras é fluida (`scroll-behavior: smooth`). `prefers-reduced-motion` zera duração **e atraso** (`animation-delay: -1ms`): a entrada escalonada chega ao estado final sem nenhum atraso visível.

## 7. Acessibilidade (WCAG 2.1 AA)

Requisito de escrita, não revisão final ([ADR-0003](../adr/0003-stack-frontend-angular22.md), constituição Premissa II, kit que declara AA):

- Elemento **semântico** correto (`header`/`nav`/`main`/`section`/`table`), **rótulo em todo campo** de formulário (HU-002, HU-003, HU-007), heading hierárquico único `h1` por tela.
- **Landmarks com rótulos distintos** — dois `nav` com o mesmo nome acessível (ex.: seções do cabeçalho e do rodapé) viram âncoras idênticas para quem navega por leitor de tela; nomeie cada um pelo seu lugar ("Seções da página" no cabeçalho, "Seções no rodapé" no rodapé).
- **Navegação por teclado** completa: grade de horários e calendário de exceções são operáveis por teclado com foco visível — é o ponto mais sensível das telas de agenda, montadas com componentes básicos.
- Erro de formulário anunciado e associado ao campo (`aria-describedby`), mensagens vindas do contrato de erro ([ADR-0008](../adr/0008-result-canonico-e-politica-de-excecoes.md)), nunca em try/catch de interface.
- Contraste conforme §3; foco com anel `--cor-destaque-foco` (turquesa) sobre qualquer superfície; conteúdo nunca comunicado **só** por cor (status do cadastro usa texto + ícone; mensagem não lida tem fundo, ponto **e** o selo "Não lida").
- Imagens decorativas sem texto alternativo redundante; ícones funcionais com rótulo acessível.

## 8. Como manter

- Qualquer mudança de marca (cor, fonte, escala) acontece **em `src/styles/tokens/`** e só entra em produção por PR com o tema atualizado; nenhum componente registra cor literal.
- Tela nova usa os tokens e os wrappers de `shared/`; se faltar um token semântico, **cria-se o token**, não o hex.
- Revisão de código (portão da `ape-code-review`) confere: sem hex em componente, sem estilo inline de marca, foco visível, rótulo em campo.

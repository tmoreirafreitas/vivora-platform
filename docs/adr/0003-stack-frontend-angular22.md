# ADR-0003: Stack de frontend — Angular 22 + Signals, SCSS com tokens, Optimus UI

**Status:** Aceita — aprovada pelo usuário em 2026-12-08 (painel D2, proposta original do usuário)
**Data:** 08/12/2026
**Relacionados:** ADR-0001 (SPA separada e módulos espelhados), ADR-0002 (contrato OpenAPI/Scalar), ADR-0008 (consumo do `Result` tipado), ADR-0010 (geração de `traceparent`), ADR-0011 (Vitest), ADR-0013 (PR por fatia vertical)

## Contexto

A experiência visual e de navegação — moderna, minimalista, elegante, fluida, com identidade visual consistente e layout responsivo — é característica central do produto, não acabamento (AGENTS.md). Todas as quinze histórias têm critério ou plano de execução de tela; HU-001 é inteiramente frontend, e HU-006, HU-007, HU-008 e HU-010 têm critérios de usabilidade (estado vazio claro, grade semanal editável, calendário de horários livres, remarcação em um único fluxo). A paleta e a tipografia já foram definidas pelo usuário: verde petróleo `#0F766E`, turquesa `#14B8A6`, verde suave `#CCFBF1`, fundo `#F8FAFC`, branco, texto `#0F172A`; Manrope em títulos e Inter em texto. A constituição exige teste no frontend com cobertura ≥ 85% (Premissa I), nomenclatura `Deve_[Comportamento]_[Condição]` também no frontend (Premissa VIII), consumo de resultado estruturado sem capturar exceção de requisição (Premissa X) e correlação iniciada no cliente (Premissa VI).

## Problema

Fixar a stack e a organização do cliente de forma que: (a) a identidade visual seja aplicada por token e não por estilo solto em componente; (b) o conjunto de componentes necessário a telas ricas (busca, grade semanal, calendário de horários, agenda, prontuário) venha de um kit acessível e sustentável, num cenário em que o kit antes óbvio deixou de ser aberto; (c) o cliente espelhe as fronteiras dos sete módulos do backend sem acoplá-las fisicamente; (d) responsividade *mobile-first* e acessibilidade WCAG 2.1 AA sejam requisitos de escrita, e não revisão final.

## Alternativas consideradas

| Alternativa | Trade-offs | Desfecho |
|---|---|---|
| **Angular 22 + Signals + componentes standalone + SCSS** | Framework único e opinativo (rotas, forms, HTTP, teste), signals para estado local, LTS por major com janela longa | **Adotada** (proposta do usuário confirmada em D2) |
| **React + Vite** | Ecossistema amplo e flexível; exige decidir roteamento, forms e estado separadamente, com mais convenção a manter | Rejeitada: o usuário escolheu Angular; a flexibilidade vira custo de decisão contínua sem ganho para o produto |
| **PrimeNG (linha atual, v22 em diante)** | Mesmo modelo de componentes já conhecido | Rejeitada por licenciamento: em 29/06/2026 a PrimeTek arquivou o repositório do PrimeNG e moveu os majors futuros (PrimeNG 22, PrimeReact 11, PrimeVue 5) para a licença **PrimeUI** — Community gratuita só para organização com receita < US$ 1M, < 5 desenvolvedores, < 10 funcionários e < US$ 3M de capital, com reconfirmação anual de elegibilidade, e Commercial Suite a US$ 599 por desenvolvedor (US$ 799 a partir de 2027). Um produto que pretende crescer não deve depender de elegibilidade a reconfirmar todo ano nem de verificação de chave de licença |
| **Optimus UI — `@openng/optimus-ui`** | **Adotada.** Fork comunitário **MIT** do PrimeNG v21 (a última versão publicada sob MIT), mantido pela OpenNG; o major v2 acompanha o Angular 22, e o projeto declara como compromisso que um major compatível com cada novo major do Angular é a primeira entrega. 80+ componentes, acessibilidade WCAG 2.1 AA, *design tokens* em três níveis e modo *unstyled*. Mantém os prefixos `p-`/`pi-` e há schematic de migração a partir do PrimeNG v21 | **Adotada** com risco registrado abaixo |
| **Componentes próprios, sem kit de UI** | Controle total e zero dependência externa | Rejeitada: o custo de construir e testar tabela paginada, calendário, formulários, diálogos e acessibilidade não se justifica (Premissa II) e atrasa exatamente as telas que são o produto |
| **Tailwind/CSS framework utilitário** | Velocidade de estilização | Rejeitada: a identidade VIVORA precisa ser definida por tokens semânticos em SCSS; utilitários tenderiam a espalhar a paleta pelo template |
| **NgRx / biblioteca de estado global** | Estado normalizado e efeitos | Rejeitada para a primeira entrega: Signals + services por feature cobrem o VIVORA; adicionaria cerimônia de estado sem caso de uso (Premissa II). Revisitar por novo ADR se aparecer estado compartilhado complexo |
| **SSR / pré-renderização da landing** | Melhor SEO e primeiro paint da HU-001 | Adiada: SPA atende o produto na primeira entrega; se o produto exigir captação orgânica, decide-se por novo ADR |

### Risco registrado da adoção do Optimus UI

O fork é mantido por um pequeno grupo de voluntários, **sem SLA, sem contrato de suporte e sem as ferramentas comerciais da PrimeTek** (templates, PrimeBlocks, Theme Designer, Figma kit). Também **não persegue paridade com PrimeNG v22+**: os componentes *PrimeUI PRO* anunciados pela PrimeTek (Scheduler, Text Editor, Charts, DataGrid, Gantt, PDF Viewer) **não existem no fork e não passarão a existir**. Consequência prática e vinculante: a **grade semanal de disponibilidade (HU-007), a agenda (HU-009) e o calendário de horários livres (HU-008) serão montados com componentes básicos do kit**, não comprados de um componente pronto. Mitigações adotadas: (1) toda a identidade visual entra por **tokens SCSS** e pelo sistema de tokens do próprio kit, nunca por estilo inline ou sobrescrita pontual; (2) o kit é usado através de ** wrappers finos em `shared/`**, de modo que trocar de kit no futuro toque `shared/` e não as features; (3) o modo *unstyled* fica disponível como saída se a camada visual do kit se tornar insustentável; (4) upgrades de major do Optimus UI são tratados como tarefa de PR dedicado, com a suíte do ADR-0011 como rede de segurança.

## Decisão

Frontend em **Angular 22**, em `VIVORA_CLIENT/` (Premissa VII), com:

- **Componentes standalone**, `OnPush` e **Signals** para estado local; **Reactive Forms tipados** em toda entrada (HU-002, HU-003, HU-004, HU-005, HU-007, HU-012, HU-014).
- **SCSS** com camada de tokens em `VIVORA_CLIENT/src/styles` — tokens de marca (paleta e tipografia acima), tokens semânticos (`--color-acao`, `--cor-superficie`, `--cor-erro`) e tokens de componente; componentes consomem só o nível semântico.
- **Optimus UI (`@openng/optimus-ui`, major compatível com o Angular 22)** como kit de componentes, consumido por wrappers em `shared/`.
- **Rotas lazy por feature**, com as features espelhando os módulos do ADR-0001: `landing`, `auth`, `profile`, `search`, `availability`, `scheduling`, `notifications`, `clinical`.
- **`HttpClient` tipado por service de feature**, sem `any` na fronteira; tipos gerados ou mantidos a partir do contrato OpenAPI do Scalar (ADR-0002); estados **carregando / erro / vazio** explícitos em toda tela.
- **Interceptors no `core/`**: um anexa o access token — que vive **somente em memória**, no serviço de sessão em Signals — e conduz a renovação silenciosa pelo refresh em cookie `HttpOnly`, com requisição credenciada (ADR-0007, decisão D11; proibido `localStorage`/`sessionStorage`); o outro gera/propaga o `traceparent` W3C (ADR-0010, Premissa VI).
- **Consumo do formato tipado do ADR-0008** (`ProblemDetails` com erros de negócio) para exibir mensagens; proibido controlar fluxo de interface capturando exceção de requisição (Premissa X [B]).
- **Testes com Vitest** (runner do Angular) + Angular Testing Library, nomenclatura `Deve_[Comportamento]_[Condição]` verificada pelo linter (Premissa VIII) e cobertura ≥ 85% apurada para o cliente (Premissa I).
- **Mobile-first, responsivo e WCAG 2.1 AA** como requisito de escrita: elemento semântico correto, rótulo em todo campo, navegação por teclado, contraste da paleta verificado.

Estrutura de referência:

```text
VIVORA_CLIENT/
  src/
    app/
      core/        # interceptors (token, traceparent), guards de rota/papel, registro de config — importado uma vez
      layout/      # casca da aplicação: cabeçalho, navegação, rodapé, área autenticada
      features/    # landing, auth, profile, search, availability, scheduling, notifications, clinical
        <feature>/ components/  services/  models/  <feature>.routes.ts
      shared/      # wrappers do Optimus UI, componentes, pipes e diretivas reutilizáveis
    styles/        # tokens de marca, tokens semânticos, tipografia, reset, utilitários
```

Regra de dependência do cliente (espelha R1/R8 do ADR-0001): `shared/` não importa de `features/`; uma feature não importa dos internos de outra feature; comunicação entre features só por rota ou por service declarado no `core/`.

## Justificativa

Angular entrega formulários, rotas, HTTP e teste como um conjunto coeso — o que reduz a superfície de decisão para uma equipe pequena e mantém as premissas [B] verificáveis por uma única ferramenta de build. Signals + componentes standalone são o modelo atual do framework, evitando misturar eras diferentes no mesmo projeto. A identidade visual, que é requisito de produto, só escala por tokens; o SCSS próprio mais os tokens do kit permitem aplicar a paleta VIVORA uma única vez. O Optimus UI é adotado porque o PrimeNG aberto acabou em junho de 2026 e a alternativa comercial condiciona o uso a critérios de elegibilidade e chave de licença; o fork MIT remove essa condição e acompanha os majors do Angular, que é o que mantém o projeto upgradeável. O risco de manutenção comunitária é aceito conscientemente e encolhido pelos wrappers e pelos tokens.

## Consequências

### Positivas

- Identidade visual aplicada de um único lugar: mudar cor, fonte ou espaçamento é editar token, não percorrer templates (protetor da característica central do produto).
- Telas de formulários e listas nascem consistentes e acessíveis, com estados de erro ligados ao contrato do ADR-0008.
- Fronteira de feature espelhando módulo de negócio: uma fatia vertical de HU (ADR-0013) toca uma feature e o `shared/`, sem efeito borboleta.
- Cobertura e nomenclatura de teste no frontend medidos no mesmo portão do backend (Premissas I, VIII, IX).
- Sem custo de licença nem verificação de chave no build; a atualização de major do kit acompanha a do Angular.

### Negativas

- **Dependência comunitária**: sem SLA, sem suporte contratado e com "bus factor" explícito no próprio projeto. Um bug bloqueante pode depender de contribuição nossa ou de contorno local.
- **Sem os componentes PRO** (Scheduler, DataGrid, Charts, Text Editor): HU-007, HU-008 e HU-009 exigem montagem de grade/calendário com componentes básicos — esforço real de frontend que deve entrar na estimativa de cada fatia.
- Fork e PrimeNG comercial divergem: migração futura entre os dois não é gratuita.
- SPA pura não entrega SEO da landing (HU-001) nem primeira renderização rápida; decisão revisitável por ADR.
- Tokens em dois sistemas (SCSS nosso + tokens do kit) exigem disciplina para não divergirem; a convenção precisa ser mantida na revisão.
- Angular major exige plano de upgrade: a janela entre majors é curta e o kit precisa ter o major compatível publicado antes.

## Impactos nas Histórias de Usuário

| HU | Impacto da stack do cliente |
|---|---|
| HU-001 | Toda a história é cliente: seções da landing na feature `landing`, layout responsivo (critério de tela pequena), tokens de marca aplicados, sem conteúdo de fases futuras |
| HU-002 | Feature `auth`: formulários reativos tipados de cadastro, entrada, recuperação e nova senha, com estado de erro vindo do contrato tipado (e-mail duplicado, credenciais inválidas) |
| HU-003 | Formulário em duas partes (pessoal/profissional) com indicador visível de "pendente de validação" |
| HU-004 | Tela de edição do perfil e visão pública na mesma feature, reaproveitando componentes de `shared/` |
| HU-005 | Fila de validação do administrador (rota protegida por papel no `core/`), ação de aprovar e rejeitar com motivo |
| HU-006 | Tela de busca com seletor de especialidade e filtro de cidade/região, cartões de resultado e **estado vazio claro** — fluidez e responsividade são critério de aceitação |
| HU-007 | **Grade semanal editável e calendário de exceções montados com componentes básicos** (sem Scheduler comercial): é a história de maior esforço de frontend e o principal ponto do risco registrado |
| HU-008 | Calendário de horários livres e estado de erro "horário não está mais disponível" consumido do `Result`/`ProblemDetails` (sem try/catch de negócio) |
| HU-009 | Agenda por dia/semana, ações de cancelar (com confirmação) e marcar como realizada, visível só ao dono |
| HU-010 | Remarcação em fluxo único (libera o antigo e garante o novo) com estado de erro que mantém a consulta original visível |
| HU-011 | Central de notificações com lista cronológica e lida/não lida, acessível a ambos os perfis |
| HU-012 | Tela de registro de atendimento vinculada à consulta realizada, edição pelo autor |
| HU-013 | Lista de pacientes atendidos e prontuário cronológico com autor — leitura paginada (Premissa V) |
| HU-014 | Tela de novo pedido de exames e exibição no histórico |
| HU-015 | Histórico de consultas e prontuário do titular com linguagem legível para leigo e filtro simples |

## Referências

- `docs/engenharia/constitution.md` — Premissas I, II, VII, VIII, IX, X (e VI, via interceptor de correlação)
- `AGENTS.md` — identidade visual e responsividade como característica central
- ADR-0001 (features espelhando módulos), ADR-0002 (contrato), ADR-0008 (formato de erro), ADR-0010 (`traceparent`), ADR-0011 (Vitest)
- Fato verificado no blueprint (2026-12-08): PrimeTek arquivou o PrimeNG em 29/06/2026 e moveu os majors ≥ 22 para a licença PrimeUI; Optimus UI é o fork MIT do PrimeNG v21 com major v2 compatível com o Angular 22

# Constituição — VIVORA

**Versão:** 1.3 · **Atualizada:** 2026-12-18 · **Emendas:** 3

> Premissas inegociáveis de engenharia deste projeto — todo desenvolvimento, automatizado ou manual, as segue. Violação de premissa **[B]** impede a entrega; **[I]** exige justificativa técnica explícita aceita pelo responsável e registrada na entrega. As premissas são agnósticas de linguagem e stack: a ferramenta e o comando que medem cada premissa automatizada são definidos no pipeline para a stack em uso; este documento fixa a regra e o número, não o instrumento.

## Premissa I — Testes
- **[B]** Toda funcionalidade ou correção entra com teste automatizado desde o início do desenvolvimento, e esse teste falha sem a mudança — Verificação: teste
- **[B]** Cobertura de linhas ≥ 85% no backend e ≥ 85% no frontend, apuradas separadamente por aplicação. Denominador: código do projeto, excluído código gerado, migrations puras, ponto de entrada e DTO/configuração sem comportamento — exclusões configuradas no pipeline — Verificação: automatizada (ferramenta de cobertura no pipeline)
- **[B]** Proibido reduzir a cobertura existente para acomodar novas implementações — Verificação: automatizada (patamar mínimo no pipeline)
- **[I]** Testes validam comportamentos, regras de negócio, contratos e cenários de falha — não apenas executam linhas para inflar cobertura — Verificação: revisão de código
- **[I]** A profundidade do teste (unidade, integração, componentes) acompanha a responsabilidade do código testado — Verificação: revisão de código
- **[I]** Código não testável é tratado como defeito de design e reavaliado antes da entrega — Verificação: revisão de código

## Premissa II — Manutenibilidade
- **[B]** Complexidade cognitiva < 10 por método ou função — Verificação: automatizada (análise estática)
- **[B]** Duplicação de código < 2% — percentual de linhas duplicadas no projeto — Verificação: automatizada
- **[B]** Proibido duplicar regra de negócio entre módulos ou camadas — Verificação: revisão de código
- **[I]** Método ou função com até 40 linhas; nidificação de condicionais com até 3 níveis — Verificação: automatizada
- **[I]** Nenhum padrão, abstração, interface, camada ou mecanismo de indireção é introduzido sem justificativa técnica concreta (KISS, YAGNI) — Verificação: revisão de código
- **[I]** Métodos, funções e componentes têm responsabilidade clara e delimitada; baixo acoplamento e alta coesão (SOLID) — Verificação: revisão de código

## Premissa III — Domínio rico e linguagem ubíqua (DDD pragmático)
- **[B]** O domínio possui comportamento e regras de negócio próprias — proibido modelo anêmico — Verificação: teste + revisão de código
- **[B]** Entidades e agregados encapsulam suas invariantes e regras de negócio — Verificação: teste + revisão de código
- **[B]** Proibido regra de negócio em controller, endpoint, repositório ou serviço de infraestrutura — Verificação: teste de arquitetura + revisão de código
- **[I]** Nomes de tipos, métodos, propriedades e eventos seguem a linguagem ubíqua do negócio — Verificação: revisão de código
- **[I]** Limites de agregado definidos por consistência e invariantes — Verificação: revisão de código
- **[I]** Casos de uso representam explicitamente operações de negócio — Verificação: revisão de código
- **[I]** DTOs, modelos de persistência e modelos de domínio têm responsabilidades distintas quando necessário — Verificação: revisão de código
- **[I]** DDD não é justificativa para complexidade arquitetural que não sirva ao negócio — Verificação: revisão de código

## Premissa IV — Repositórios e encapsulamento de implementações
- **[B]** Somente contratos de repositório são expostos publicamente; a implementação concreta usa a menor visibilidade que a linguagem permite — Verificação: teste de arquitetura
- **[B]** Proibido expor implementação concreta por referência pública, método de fábrica público ou mecanismo equivalente — Verificação: teste de arquitetura + revisão de código
- **[B]** O acesso ao mecanismo de persistência é restrito à camada de persistência/infraestrutura — nenhum acesso fora dela — Verificação: teste de arquitetura
- **[B]** A comunicação entre camadas ocorre somente por contratos explícitos; o registro de implementações cabe ao mecanismo de injeção de dependência da própria camada — Verificação: teste de arquitetura + revisão de código
- **[I]** Visibilidade pública usada exclusivamente quando há necessidade real de exposição contratual — Verificação: revisão de código
- **[B]** Tipo transversal ao projeto — mecanismo compartilhado sem dono de negócio (p. ex. unidade de trabalho, resultado estruturado) — reside no núcleo transversal, nunca no namespace de um único módulo — Verificação: teste de arquitetura

## Premissa V — Consultas, paginação e eficiência de persistência
- **[B]** Toda consulta que retorna coleção é paginada — tamanho padrão 10, máximo 100, ambos validados no servidor — Verificação: teste + revisão de código
- **[B]** Paginação e agregações (contagem, soma, média, mínimo, máximo) são executadas na origem dos dados, nunca em memória sobre coleções completas — Verificação: teste de integração + revisão de código
- **[B]** Proibido carregar coleção irrestrita para depois filtrar, ordenar, paginar ou agregar em memória — Verificação: teste de integração + revisão de código
- **[B]** Nenhuma consulta executada pelo servidor retorna volume sem limite explícito ou sem agregação; operações em lote têm limite de tamanho — Verificação: teste + revisão de código
- **[B]** Proibida consulta N+1 — relacionamentos necessários ao caso de uso são carregados de forma explícita e planejada na consulta, considerando volume e cardinalidade — Verificação: teste de integração + análise de consultas
- **[B]** Lazy loading não é o mecanismo padrão de acesso a relacionamentos — Verificação: teste de integração + revisão de código
- **[B]** Toda consulta paginada tem ordenação determinística e retorna metadados de navegação (total de registros, página atual, tamanho de página) — Verificação: teste de contrato
- **[I]** Consultas de leitura destinadas a DTOs dispensam rastreio de alterações quando o mecanismo de persistência o suportar — Verificação: revisão de código
- **[I]** Consultas excepcionais de grande volume (administrativas) são justificadas, controladas e executadas por mecanismo dedicado — Verificação: revisão de código

## Premissa VI — Observabilidade
- **[B]** Logs são estruturados e toda requisição propaga um identificador de correlação do frontend à persistência — Verificação: teste de integração + revisão de código
- **[B]** Proibido credencial, dado pessoal sensível ou informação confidencial em logs, traces ou métricas — Verificação: revisão de código + varredura automatizada quando disponível
- **[I]** Operações críticas expõem métricas de latência, erro e throughput e permitem reconstruir o fluxo entre frontend, backend, serviços e persistência — Verificação: revisão de código
- **[I]** A instrumentação segue um padrão aberto, uniforme em todo o sistema — Verificação: revisão de código
- **[I]** Consultas lentas e falhas de persistência são registradas com contexto suficiente para diagnóstico — Verificação: revisão de código

## Premissa VII — Estrutura do projeto
- **[B]** Todo projeto de backend e de testes de backend existe somente sob `VIVORA_SERVICE/`; todo projeto de frontend e de testes de frontend existe somente sob `VIVORA_CLIENT/` — Verificação: automatizada (estrutura do repositório) + revisão de código
- **[B]** Novos projetos, módulos e bibliotecas seguem a organização de referência abaixo e os limites arquiteturais definidos — Verificação: revisão de código
- **[I]** Antes de criar projetos, a estrutura existente é verificada; proibida reorganização desnecessária — Verificação: revisão de código
- **[B]** Dentro da pasta de cada módulo, os tipos estão organizados em subpastas por núcleo semântico (p. ex.: requisições, respostas, validadores e endpoints na borda HTTP; comandos, casos de uso, serviços, contratos de repositório, políticas e erros na aplicação; repositórios e integrações na infraestrutura), e o namespace declarado de cada tipo espelha a sua subpasta — Verificação: teste de arquitetura + revisão de código
- **[I]** Em frontend organizado por componentes: cada componente reside na pasta com o próprio nome, reunindo seus arquivos (template, estilos e teste) — Verificação: revisão de código

```text
/
├── VIVORA_SERVICE/   → src/ (Domain, Application, Infrastructure, API) e tests/ (UnitTests, IntegrationTests, ArchitectureTests)
└── VIVORA_CLIENT/    → src/ e tests/
```

## Premissa VIII — Nomenclatura de testes
- **[B]** Métodos de teste de backend e frontend seguem o padrão `Deve_[Comportamento_Esperado]_[Contexto_Ou_Condicao]`, em português, `PascalCase` com underscores, respeitada a sintaxe de cada tecnologia — Verificação: automatizada (regra de nomenclatura no linter) + revisão de código
- **[B]** Proibido nome de teste genérico ou descontextualizado (`Teste1`, `TestMethod`, `ShouldWork`, `ValidarCadastro`, `Deve_Retornar_Sucesso`) — Verificação: revisão de código
- **[I]** Cada método de teste valida um único comportamento, e sua leitura dispensa a leitura da implementação — Verificação: revisão de código

Exemplos de nomenclatura válida:

```text
Deve_Criar_Conta_De_Paciente_Com_Campos_Obrigatorios
Deve_Retornar_Erro_Quando_Cpf_Do_Paciente_For_Invalido
Deve_Impedir_Cadastro_Quando_Email_Ja_Estiver_Em_Uso
Deve_Retornar_Pacientes_Paginados_Com_Dez_Registros
Deve_Carregar_Dados_Relacionados_Sem_Consultas_N1
Deve_Desabilitar_Botao_De_Cadastro_Enquanto_Requisicao_Estiver_Em_Andamento
```

## Premissa IX — Governança e verificação contínua
- **[B]** O pipeline de integração contínua impede a aprovação de alterações que violem qualquer premissa **[B]** — Verificação: automatizada
- **[I]** Exceção a premissa exige justificativa técnica explícita e aprovação da governança do projeto, registrada na entrega — Verificação: revisão de código

## Premissa X — Resultados de negócio e tratamento de exceções
- **[B]** Condições previsíveis do negócio — regra de negócio não atendida, validação de entrada inválida, comando inconsistente, conflito de negócio — são representadas por resultado explícito e estruturado; proibido usar exceção como controle de fluxo — Verificação: teste de arquitetura + teste
- **[B]** O projeto adota um único mecanismo canônico de resultado estruturado (Notification, Result ou equivalente), aplicado uniformemente por domínio, aplicação e interface; proibido manter mecanismos paralelos de resultado — Verificação: teste de arquitetura + revisão de código
- **[B]** As exceções são reservadas a: (a) condições anormais de origem técnica — indisponibilidade ou falha de persistência, falha de conexão, tempo limite de API externa, impasse (deadlock), falha de infraestrutura, erro inesperado de execução; (b) violação de invariante de entidade ou agregado decorrente de erro de programação — estado que não deveria existir — Verificação: teste de arquitetura + revisão de código
- **[B]** Exceções de falha técnica e de defesa de invariante possuem bases distintas e identificáveis; proibido às camadas de domínio e aplicação lançar ou capturar exceções fora da base de defesa de invariante — Verificação: teste de arquitetura
- **[B]** Exceção técnica é tratada no limite da aplicação e convertida em resposta de erro estruturada, sem vazar detalhes internos, pilha de chamadas ou dado sensível — Verificação: teste de integração + revisão de código
- **[B]** Cenários previsíveis de negócio são testados pela asserção sobre o resultado estruturado; proibido testar regra de negócio capturando exceção — Verificação: teste + revisão de código
- **[B]** No frontend, componentes consomem o resultado estruturado para apresentar erros de negócio; proibido controlar o fluxo da interface capturando exceção da requisição — Verificação: teste + revisão de código
- **[I]** Evento de domínio representa fato já ocorrido no domínio; proibido usá-lo como canal de falha, de validação ou de controle de fluxo — Verificação: revisão de código

# Premissa XI — Experiência do usuário, acessibilidade e autonomia de design

- **[B]** A aplicação possui ambientes de navegação distintos para visitantes, pacientes autenticados e profissionais autenticados. O layout e a navegação institucional não devem ser apresentados em áreas autenticadas — Verificação: teste de componente + teste de navegação.
- **[B]** A navegação de cada ambiente respeita o perfil e as permissões do usuário autenticado. A ocultação de opções na interface não substitui a autorização no backend — Verificação: teste de navegação + teste de autorização.
- **[B]** Os componentes de formulário utilizam prioritariamente a biblioteca de componentes visuais adotada pelo projeto (Optimus UI), sempre que existir componente correspondente — Verificação: revisão de código.
- **[B]** Os fluxos principais devem funcionar em diferentes dimensões de tela, sem perda de conteúdo ou funcionalidade essencial — Verificação: testes responsivos + revisão visual.
- **[B]** A interface não deve inventar dados, informações clínicas, regras de negócio ou comportamentos não sustentados pelos requisitos, contratos e regras do domínio — Verificação: revisão de código + testes.
- **[I]** O agente possui autonomia para propor e implementar soluções de composição visual, hierarquia da informação, organização de navegação, disposição de componentes, padrões de interação, responsividade e microinterações, respeitando a identidade do produto e as regras desta Constituição — Verificação: revisão de UX/UI.
- **[I]** Simplicidade visual não significa escassez de informação. O minimalismo deve favorecer compreensão, contexto, hierarquia e eficiência, evitando tanto a sobrecarga quanto o empobrecimento da experiência — Verificação: revisão de UX/UI.
- **[I]** Interfaces devem apresentar estados coerentes de carregamento, sucesso, vazio, erro, indisponibilidade e desabilitação, conforme o contexto de cada operação — Verificação: teste de componente + revisão de UX/UI.
- **[I]** A interface deve seguir boas práticas de acessibilidade, alinhadas à WCAG 2.2 nível AA, contemplando navegação por teclado, foco visível, contraste, identificação de campos, mensagens de erro e tecnologias assistivas — Verificação: análise automatizada + avaliação manual.
- **[I]** A identidade visual já aprovada deve ser preservada como referência. Evoluções em áreas internas podem adotar soluções próprias, desde que coerentes com o sistema visual do produto — Verificação: revisão de UX/UI.
- **[I]** Não são introduzidas bibliotecas, componentes ou abstrações visuais adicionais quando a infraestrutura existente atende à necessidade. Extensões são justificadas tecnicamente — Verificação: revisão de código.

**Esclarecimento complementar à Premissa II:** KISS e YAGNI orientam a simplicidade da implementação e evitam complexidade desnecessária. Não devem ser interpretados como justificativa para reduzir a qualidade visual, eliminar contexto necessário, empobrecer fluxos ou restringir a criatividade na experiência do usuário.

## Premissa XII — Legibilidade do código
- **[B]** Proibido invocar repositório ou serviço de escrita por item dentro de loop; coleções são persistidas por operação em lote do contrato (adicionar/remover o conjunto numa só chamada) — Verificação: revisão de código + teste de integração
- **[I]** O cabeçalho de um loop itera apenas variável ou propriedade nomeada; o resultado de chamada de método (consulta, espera assíncrona, filtro, cálculo) é atribuído antes a variável com nome de intenção — Verificação: revisão de código
- **[I]** Nomes revelam intenção (`lembretesParaDescartar`, não `lista` ou `x`); expressão complexa vira variável explicativa; retorno antecipado em vez de aninhamento — Verificação: revisão de código

## Emendas
| Versão | Data | O que mudou e por quê |
|---|---|---|
| 1.0 | 2026-12-08 | Redação inicial |
| 1.1 | 2026-12-08 | Criada Premissa X — resultados estruturados para condições previsíveis de negócio, exceções restritas a falhas técnicas e a defesa de invariante violada por erro de programação, teste de arquitetura bloqueante e regra equivalente para frontend. Motivo: impedir exceção como controle de fluxo e padronizar o tratamento de erros entre camadas |
| 1.2 | 2026-12-10 | Adicionadas regras em IV (tipo transversal no núcleo transversal) e VII (subpastas por núcleo semântico no módulo; componente frontend em pasta própria). Motivo: tornar verificável a convenção de organização praticada nos refactors de 2026-12-10, hoje só registrada em documento de arquitetura |
| 1.3 | 2026-12-18 | Criada Premissa XII — legibilidade: escrita em lote em vez de repositório por item em loop; loops iteram variáveis nomeadas; nomes que revelam intenção. Motivo: casos de uso chamavam o repositório item a item dentro de `foreach`, escondendo o custo e dificultando a leitura |

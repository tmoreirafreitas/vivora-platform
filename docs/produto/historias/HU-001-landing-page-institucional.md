# [HU-001-landing-page-institucional]

> Backlog: [HU-001-landing-page-institucional](../backlog.md)

## História
Como visitante, quero conhecer a proposta de valor, os benefícios e as funcionalidades do VIVORA em uma página inicial atrativa, para decidir entre cadastrar-me ou entrar na plataforma.

## Critérios de aceitação
- [x] Dado que sou um visitante não autenticado, quando acesso o endereço inicial do VIVORA, então vejo a proposta de valor, os benefícios e as funcionalidades do produto apresentadas de forma clara.
- [x] Dado que estou na página inicial, quando clico em "criar conta", então escolho entre paciente ou profissional e sigo para o fluxo de cadastro do perfil escolhido.
- [x] Dado que estou na página inicial, quando clico em "entrar", então sou levado ao acesso da plataforma.
- [x] Dado que estou na página inicial, quando consulto a seção "como funciona", então vejo o passo a passo resumido do agendamento no VIVORA — buscar profissional por especialidade, escolher horário livre e tê-lo confirmado na hora.
- [x] Dado que estou na página inicial, quando leio qualquer conteúdo exibido, então apenas funcionalidades previstas para a primeira entrega são apresentadas — nada de pagamento, prontuário ou pedidos de exames.
- [x] Dado que estou navegando pelo celular, quando percorro a página inicial, então o layout se adapta à tela menor sem perder conteúdo nem quebrar a identidade visual.

## Plano de execução
- Conteúdo: definir textos e estrutura da página a partir do contexto do backlog — proposta de valor, benefícios, funcionalidades da primeira entrega, passo a passo resumido e rodapé básico.
- Frontend: página inicial com as seções definidas (apresentação, benefícios, funcionalidades, "como funciona", rodapé) e identidade visual consistente (cores, tipografia, espaçamentos).
- Frontend: entradas "criar conta" — com escolha entre paciente ou profissional — e "entrar", que navegam para os fluxos de cadastro e acesso.
- Frontend: layout responsivo para celular e desktop.
- Testes: presenças e conteúdos das seções, navegação a partir de "criar conta" (com a escolha de perfil) e de "entrar", e adaptação do layout em tela pequena.

## Fora de escopo
- Fluxos de cadastro, acesso e recuperação de senha dos dois perfis (HU-002, HU-003).
- Busca de profissionais, disponibilidade e agendamento (HU-006 a HU-008) — a página apenas os apresenta.
- Área autenticada ou qualquer conteúdo após o login.
- FAQ, formulário de contato e páginas legais.
- Qualquer menção a pagamento, prontuário ou exames — capacidades de fases futuras.

## Sugestões
- A demonstração completa da navegação de "criar conta" e "entrar" depende das HU-002 e HU-003; se a HU-001 for entregue antes delas, as entradas podem apontar para rotas ainda sem fluxo.
- Confirmar se o passo a passo "como funciona" deve cobrir também o ponto de vista do profissional, além do paciente.
- Validar o texto final da página contra o escopo da primeira entrega antes de publicar — o risco é a página prometer capacidades que só chegam a partir da HU-009 (prontuário, histórico).
- Como a identidade visual é característica central do produto, vale fixar desde já um guia mínimo (paleta, tipografia) para reaproveitar nas próximas telas.

## Entrega
- Concluída em 2026-12-09 (branch `feat/hu-001-landing-page-institucional`): todos os critérios de aceitação verificados — 15/15 testes verdes com cobertura 100%, lint 0, build sem warnings —, revisão técnica aprovada após tratamento das ressalvas e avaliação visual do usuário em 1280/768/390.
- O guia mínimo de identidade foi registrado em [docs/arquitetura/identidade-visual.md](../arquitetura/identidade-visual.md) e evoluiu nesta entrega para a aplicação "Noite clínica" (camadas escuras por tokens derivados, paleta de marca intocada).

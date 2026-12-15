# [HU-004-perfil-profissional-publico]

> Backlog: [HU-004-perfil-profissional-publico](../backlog.md) · Requer: [HU-003-cadastro-e-acesso-do-profissional](HU-003-cadastro-e-acesso-do-profissional.md)

## História
Como profissional de saúde, quero manter meu perfil com minhas especialidades e meu local de atendimento, para ser encontrado com precisão e transmitir confiança a quem me procura.

## Critérios de aceitação
- [x] Dado que estou autenticado como profissional, quando configuro meu perfil com uma ou mais especialidades e meu único local de atendimento (com cidade/região), então o perfil é salvo com esses dados.
- [x] Dado que meu perfil está publicado, quando um paciente abre meu perfil, então ele vê minhas especialidades e o local de atendimento — e nada de dados pessoais ou clínicos.
- [x] Dado que meu perfil está incompleto — sem especialidade ou sem local —, quando ele é exibido na plataforma, então não aparece na busca de profissionais.
- [x] Dado que meu perfil já está publicado, quando edito especialidades ou local, então a edição vale imediatamente, sem passar por nova validação do administrador.
- [x] Dado que sou profissional validado, quando consulto meu perfil, então vejo o que o paciente vê, para conferir como estou sendo apresentado.

## Plano de execução
- Dependência: HU-003 (cadastro do profissional) entregue.
- Dados: perfil público com especialidades (catálogo fixo do produto) e um único local de atendimento com cidade/região; perfil só aparece na busca quando o cadastro for aprovado (HU-005).
- Backend: casos de uso para consultar, configurar e editar o perfil, com regra de publicação condicionada à validação do cadastro.
- Frontend: tela de edição do perfil para o profissional e visão pública do perfil, com identidade visual consistente.
- Testes: salvar e editar perfil, bloqueio de perfil incompleto na busca, conteúdo da visão pública, edição imediata após publicação.
- Docs: modelo de dados do perfil e catálogo de especialidades.

## Fora de escopo
- Abertura de conta e dados de credenciamento do cadastro (HU-003).
- Aprovação/rejeição do cadastro pelo administrador (HU-005).
- Grade de disponibilidade e horários (HU-007).
- Foto, mini-bio e outras informações de apresentação — não definidas para esta entrega.

## Sugestões
- Para "transmitir confiança", uma mini-bio no perfil seria um acréscimo de baixo custo; fica para decisão futura do produto.
- Confirmar a fonte e a lista do catálogo fixo de especialidades antes de implementar o seletor.
- O vínculo com o vínculo de atendimento (prontuário) nasce no agendamento (HU-008), não do perfil — manter as duas noções separadas.

## Entrega
- Concluída em 2026-12-11 (branch `feat/hu-004-perfil-profissional-publico`): todos os critérios de aceitação verificados — backend 301/301 testes verdes (145 de unidade + 11 de arquitetura + 145 de integração no PostgreSQL real, cobertura de linhas 92,3%) e frontend 81/81 testes verdes com cobertura 93,5/86,8/87,4/91,9 (mínimo exigido de 85), lint, build e formatação limpos, `has-pending-model-changes` zerado.
- O perfil é o conjunto já desenhado no modelo de dados: as especialidades reutilizam as linhas do cadastro e o local único ganhou a tabela `professional_locations` (cidade obrigatória, região e endereço opcionais, um local por linha no banco), materializada em migration nova com rollback provado. A publicação é derivada em leitura (aprovado + local + especialidade) — sem flag e sem passar pela validação de novo a cada edição.
- Decisões de produto registradas na entrega (2026-12-11): visão pública anônima servida só quando publicado (não publicado sai como o mesmo "não encontrado" do inexistente); local conforme o modelo de dados (só a cidade é obrigatória); o profissional edita em qualquer situação do credenciamento e confere a apresentação na prévia da tela de edição — a página pública real é a mesma para o dono validado e para o paciente.
- Documentação viva no mesmo fluxo: o fluxo em [docs/fluxos/perfil-publico-do-profissional.md](../../fluxos/perfil-publico-do-profissional.md) (contratos de `GET/PUT /api/profissionais/meu-perfil` e `GET /api/profissionais/{id}/perfil-publico`) e o delta do schema materializado registrado no cabeçalho de [docs/banco/der.md](../../banco/der.md).

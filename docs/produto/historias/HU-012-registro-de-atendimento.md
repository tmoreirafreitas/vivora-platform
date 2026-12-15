# [HU-012-registro-de-atendimento]

> Backlog: [HU-012-registro-de-atendimento](../backlog.md) · Requer: [HU-009-agenda-do-profissional](HU-009-agenda-do-profissional.md)

## História
Como profissional de saúde, quero registrar as informações do atendimento de uma consulta realizada, para documentar o que foi avaliado, combinado e conduzido.

## Critérios de aceitação
- [x] Dado que uma consulta minha foi marcada como realizada, quando registro o atendimento com o que foi avaliado, combinado e conduzido, então o registro fica vinculado à consulta e ao prontuário único do paciente.
- [x] Dado que uma consulta ainda não foi marcada como realizada, quando tento registrar o atendimento, então o registro não está disponível para aquela consulta.
- [x] Dado que um registro foi salvo, quando o autor o edita, então o conteúdo é atualizado e a versão mais recente é o que os profissionais com vínculo passam a ver.
- [x] Dado que um profissional não tem vínculo de atendimento com o paciente, quando tenta abrir ou criar o registro daquela consulta, então o acesso é negado.
- [x] Dado que o paciente tem atendimentos de profissionais diferentes, quando consulto o prontuário, então cada registro aparece identificado pelo autor e pela consulta.

## Plano de execução
- Dependência: HU-009 (agenda com marcação de realizada) entregue; vínculo de atendimento criado na HU-008.
- Dados: registro de atendimento com autor, consulta, data e conteúdo em texto livre; prontuário único do paciente agregando os registros.
- Backend: casos de uso de criação e edição do registro com autorização por vínculo e consulta realizada; leitura do prontuário por vínculo.
- Frontend: tela de registro vinculada à consulta realizada, com edição pelo autor, e visão do histórico do prontuário para o profissional.
- Testes: registro após realizada, bloqueio antes da marcação, edição pelo autor atualiza a visão comum, acesso sem vínculo negado, identificação de autor na leitura.
- Docs: modelo de dados do prontuário e regras de acesso (LGPD).

## Fora de escopo
- Pedidos de exames (HU-014).
- Visão do paciente sobre o prontuário (HU-015).
- Histórico de versões ou auditoria de alterações do registro.
- Exclusão de registro.

## Sugestões
- Confirmar se o registro terá seções (avaliação, conduta, combinado) ou texto único — texto único é o caminho mais simples para a primeira entrega.
- Registros clínicos são dado sensível (LGPD): auditoria mínima de quem acessou o prontuário deve entrar no backlog como evolução.
- Dois profissionais editando o mesmo registro ao mesmo tempo: sem regra definida; recomendar last-write simples e revisitar se houver reclamação.

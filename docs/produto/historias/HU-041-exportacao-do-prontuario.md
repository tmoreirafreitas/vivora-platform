# [HU-041-exportacao-do-prontuario]

> Backlog: [HU-041-exportacao-do-prontuario](../backlog.md) · Requer: [HU-015-historico-de-consultas-e-prontuario-do-paciente](HU-015-historico-de-consultas-e-prontuario-do-paciente.md)

## História
Como paciente, quero baixar meu prontuário completo em um documento, para levar meu histórico a qualquer profissional e exercer meu direito à portabilidade.

## Critérios de aceitação
- [ ] **Dado** que tenho atendimentos registrados, **quando** baixo meu prontuário, **então** recebo um documento com a identidade do VIVORA contendo meus dados de identificação, o histórico de consultas com data, profissional e desfecho, e todos os registros de atendimento e solicitações de exames de todos os profissionais, em ordem cronológica, com a data de geração.
- [ ] **Dado** que existe uma solicitação de exames revogada, **quando** baixo o prontuário, **então** ela aparece marcada como revogada.
- [ ] **Dado** que um profissional tem um rascunho de registro de atendimento em andamento, **quando** baixo o prontuário, **então** o rascunho não aparece.
- [ ] **Dado** que ainda não tenho nenhum registro, **quando** baixo o prontuário, **então** o documento traz meus dados e a indicação de que não há registros.
- [ ] **Dado** que sou responsável por um dependente, **quando** baixo o prontuário dele, **então** recebo o documento só com os dados e registros dele.
- [ ] **Dado** que não sou o paciente nem o seu responsável, **quando** tento baixar o prontuário, **então** o acesso é negado sem revelar que o paciente existe.

## Plano de execução
- **Dependência:** HU-015 (histórico e prontuário do paciente) entregue.
- **Backend:** geração do documento do prontuário completo do próprio paciente ou do dependente, com identificação, consultas, registros e solicitações, sem rascunhos; download apenas na plataforma.
- **Frontend:** ação de baixar o prontuário na tela do prontuário do paciente e de cada dependente.
- **Testes:** conteúdo completo e ordenado; solicitação revogada marcada; rascunho ausente; prontuário vazio; prontuário do dependente; acesso negado a terceiros.
- **Docs:** fluxo do histórico e prontuário do paciente atualizado com a exportação.

## Fora de escopo
- Arquivo em formato estruturado para leitura por outros sistemas.
- Envio do documento por e-mail ou diretamente a outra instituição.
- Exportação do prontuário pelo profissional.
- Assinatura digital do documento (HU-048).

## Sugestões
- A portabilidade prevista na proteção de dados pede, idealmente, um formato legível por máquina. O documento atende ao uso imediato; um formato estruturado pode virar história própria.
- Prontuários longos podem gerar documentos grandes; se a geração demorar, vale prepará-lo em segundo plano e avisar o paciente na central quando estiver pronto.
- Vale registrar cada exportação, para que o paciente saiba quando e quantas vezes o documento foi gerado.

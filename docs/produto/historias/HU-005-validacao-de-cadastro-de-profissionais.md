# [HU-005-validacao-de-cadastro-de-profissionais]

> Backlog: [HU-005-validacao-de-cadastro-de-profissionais](../backlog.md) · Requer: [HU-003-cadastro-e-acesso-do-profissional](HU-003-cadastro-e-acesso-do-profissional.md)

## História
Como administrador do VIVORA, quero validar os cadastros de profissionais antes que seus perfis sejam publicados na busca, para garantir que os pacientes encontrem apenas profissionais verificados.

## Critérios de aceitação
- [x] Dado que há cadastros de profissionais pendentes, quando abro a fila de validação, então vejo cada cadastro com os dados pessoais e profissionais declarados (registro no conselho e especialidades).
- [x] Dado que estou analisando um cadastro pendente, quando o aprovo, então o cadastro muda para aprovado e o perfil passa a aparecer na busca dos pacientes.
- [x] Dado que estou analisando um cadastro pendente, quando o rejeito informando o motivo, então o profissional recebe o motivo e pode corrigir seus dados e reenviar para nova análise.
- [x] Dado que um cadastro rejeitado foi corrigido e reenviado, quando ele chega à minha fila, então está de novo como pendente e posso aprová-lo ou rejeitá-lo novamente.
- [x] Dado que meu cadastro está pendente, quando o profissional usa a plataforma, então ele continua usando sua área normalmente; apenas a publicação na busca fica bloqueada até a aprovação.
- [x] Dado que sou profissional ou paciente, quando tento acessar a fila de validação, então o acesso é negado.

## Plano de execução
- Dependência: HU-003 (cadastro do profissional) entregue.
- Dados: status do cadastro (pendente, aprovado, rejeitado), motivo da rejeição e histórico de reenvios.
- Backend: casos de uso de listagem de pendentes, aprovação (com efeito de publicação do perfil na busca), rejeição com motivo e reenvio; controle de acesso restrito ao administrador.
- Frontend: tela administrativa com a fila de pendentes e os detalhes de cada cadastro, ação de aprovar e de rejeitar com motivo; no lado do profissional, status visível, motivo exibido e ação de corrigir/reenviar.
- Testes: aprovação publica na busca, rejeição exige motivo e mantém conta utilizável, reenvio volta para pendente, não administradores bloqueados.
- Docs: fluxo de validação com estados do cadastro e contrato da API.

## Fora de escopo
- Upload e conferência de documentos — a validação considera os dados declarados no cadastro.
- Validação automática ou integração com conselhos.
- Criação/gestão de contas de administrador — não há HU para isso ainda.
- Suspensão ou banimento de profissionais já publicados.

## Sugestões
- Definir como o administrador obtém sua conta (provisionamento interno) — é a primeira necessidade de papel administrativo do produto; considerar uma HU de apoio.
- Rejeições em série sem limite podem permitir cadastro indevido persistente; considerar limite ou registro de análises.
- Registrar quem analisou cada cadastro (auditoria simples) reforça a confiança no processo.

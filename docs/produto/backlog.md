# Backlog — VIVORA

**Atualizado:** 2026-12-14

## Contexto

VIVORA é uma plataforma web de agendamento de consultas médicas que conecta pacientes e profissionais de saúde — encontrar por especialidade, confirmar horário e acompanhar o cuidado — com experiência visual moderna, minimalista e consistente como característica central do produto.

Decisões de produto: atendimento presencial, com um único local de atendimento por profissional; disponibilidade em grade semanal recorrente, com exceções pontuais (folga, feriado, bloqueio); agendamento confirmado no momento da escolha, sem aprovação prévia do profissional; prontuário único por paciente, compartilhado com os profissionais que o atendem, e o vínculo de atendimento nasce quando a consulta é agendada; cancelamento pelos dois lados e remarcação em um único fluxo pelo paciente; comunicações por e-mail e central de notificações na plataforma; catálogo de especialidades como referência fixa do produto; recuperação de acesso faz parte do fluxo de autenticação; pagamento de consultas está fora do escopo inicial, tratado como evolução futura; consulta passada recebe desfecho do profissional (realizada, falta do paciente ou cancelada), corrigível por tempo limitado e com histórico; dados complementares do paciente (CPF, telefone, data de nascimento e endereço) exigidos a partir do primeiro agendamento, com CPF e data de nascimento inalteráveis pelo próprio usuário; dependentes menores de idade com responsável único e prontuário próprio, emancipados aos 18 anos; solicitação de exames estruturada a partir de catálogo com código TUSS, emitida como documento imutável com verificação pública de autenticidade; todo acesso a conteúdo clínico é registrado e visível ao paciente; conteúdo clínico nunca trafega no corpo de e-mails.

## Backlog

### [HU-001-landing-page-institucional]
- [x] Concluída
História: [HU-001-landing-page-institucional](historias/HU-001-landing-page-institucional.md)

Como visitante, quero conhecer a proposta de valor, os benefícios e as funcionalidades do VIVORA em uma página inicial atrativa, para decidir entre cadastrar-me ou entrar na plataforma.

### [HU-002-cadastro-e-acesso-do-paciente]
- [x] Concluída
História: [HU-002-cadastro-e-acesso-do-paciente](historias/HU-002-cadastro-e-acesso-do-paciente.md)

Como paciente, quero criar minha conta, acessar a plataforma e recuperar meu acesso quando necessário, para usar o VIVORA com meus dados sempre disponíveis.

### [HU-003-cadastro-e-acesso-do-profissional]
- [x] Concluída
História: [HU-003-cadastro-e-acesso-do-profissional](historias/HU-003-cadastro-e-acesso-do-profissional.md)

Como profissional de saúde, quero criar minha conta com meus dados pessoais e profissionais, para começar a oferecer meus atendimentos no VIVORA.

### [HU-004-perfil-profissional-publico]
- [x] Concluída
História: [HU-004-perfil-profissional-publico](historias/HU-004-perfil-profissional-publico.md)

Como profissional de saúde, quero manter meu perfil com minhas especialidades e meu local de atendimento, para ser encontrado com precisão e transmitir confiança a quem me procura. Requer: HU-003

### [HU-005-validacao-de-cadastro-de-profissionais]
- [x] Concluída
História: [HU-005-validacao-de-cadastro-de-profissionais](historias/HU-005-validacao-de-cadastro-de-profissionais.md)

Como administrador do VIVORA, quero validar os cadastros de profissionais antes que seus perfis sejam publicados na busca, para garantir que os pacientes encontrem apenas profissionais verificados. Requer: HU-003

### [HU-006-busca-de-profissionais-por-especialidade]
- [x] Concluída
História: [HU-006-busca-de-profissionais-por-especialidade](historias/HU-006-busca-de-profissionais-por-especialidade.md)

Como paciente, quero buscar profissionais por especialidade e refinar por cidade ou região, para encontrar quem atende exatamente o que preciso. Requer: HU-002, HU-004

### [HU-007-disponibilidade-de-atendimento]
- [x] Concluída
História: [HU-007-disponibilidade-de-atendimento](historias/HU-007-disponibilidade-de-atendimento.md)

Como profissional de saúde, quero publicar minha grade semanal de atendimento e bloquear dias ou horários pontuais, para que meus horários livres apareçam corretamente para os pacientes. Requer: HU-003

### [HU-008-agendar-consulta]
- [x] Concluída
História: [HU-008-agendar-consulta](historias/HU-008-agendar-consulta.md)

Como paciente, quero escolher um horário livre na agenda de um profissional e tê-lo confirmado no mesmo momento, para garantir meu atendimento sem conflito de horários. Requer: HU-006, HU-007

### [HU-009-agenda-do-profissional]
- [x] Concluída
História: [HU-009-agenda-do-profissional](historias/HU-009-agenda-do-profissional.md)

Como profissional de saúde, quero visualizar minha agenda e cancelar uma consulta já marcada, comunicando o paciente, para me organizar e liberar horários com clareza. Requer: HU-008

### [HU-010-cancelar-ou-remarcar-consulta]
- [x] Concluída
História: [HU-010-cancelar-ou-remarcar-consulta](historias/HU-010-cancelar-ou-remarcar-consulta.md)

Como paciente, quero cancelar uma consulta ou movê-la para outro horário do mesmo profissional em um único fluxo, para me adaptar sem perder o vínculo com o atendimento. Requer: HU-008

### [HU-011-comunicacoes-de-agendamento]
- [x] Concluída
História: [HU-011-comunicacoes-de-agendamento](historias/HU-011-comunicacoes-de-agendamento.md)

Como paciente ou profissional de saúde, quero receber confirmações, lembretes e avisos de cancelamento por e-mail e na central de notificações da plataforma, para nunca perder ou deixar de atender uma consulta. Requer: HU-008

### [HU-012-registro-de-atendimento]
- [x] Concluída
História: [HU-012-registro-de-atendimento](historias/HU-012-registro-de-atendimento.md)

Como profissional de saúde, quero registrar as informações do atendimento de uma consulta realizada, para documentar o que foi avaliado, combinado e conduzido. Requer: HU-009

### [HU-013-historico-clinico-do-paciente]
- [x] Concluída
História: [HU-013-historico-clinico-do-paciente](historias/HU-013-historico-clinico-do-paciente.md)

Como profissional de saúde, quero consultar o histórico clínico dos pacientes que atendo, incluindo o que outros profissionais registraram, para dar continuidade ao cuidado com o contexto completo. Requer: HU-012

### [HU-014-pedido-de-exames]
- [x] Concluída
História: [HU-014-pedido-de-exames](historias/HU-014-pedido-de-exames.md)

Como profissional de saúde, quero cadastrar pedidos de exames para um paciente que atendo, para registrar e comunicar o que precisa ser investigado no acompanhamento. Requer: HU-012

### [HU-015-historico-de-consultas-e-prontuario-do-paciente]
- [x] Concluída
História: [HU-015-historico-de-consultas-e-prontuario-do-paciente](historias/HU-015-historico-de-consultas-e-prontuario-do-paciente.md)

Como paciente, quero consultar meu histórico de consultas e as informações registradas no meu prontuário, para acompanhar meu cuidado e saber exatamente o que foi registrado sobre mim. Requer: HU-012

### [HU-016-desfecho-de-consultas-passadas]
- [ ] Concluída
História: [HU-016-desfecho-de-consultas-passadas](historias/HU-016-desfecho-de-consultas-passadas.md)

Como profissional de saúde, quero registrar o desfecho das consultas cujo horário já passou — realizada, falta do paciente ou cancelada —, mesmo depois do expediente, para manter minha agenda fiel ao que de fato aconteceu. Requer: HU-009

### [HU-056-correcao-de-desfecho-com-historico]
- [ ] Concluída
História: [HU-056-correcao-de-desfecho-com-historico](historias/HU-056-correcao-de-desfecho-com-historico.md)

Como profissional de saúde, quero corrigir um desfecho registrado por engano dentro do prazo, com o motivo e o histórico das alterações preservados, para manter a agenda correta sem perder a rastreabilidade. Requer: HU-016

### [HU-017-pendencias-de-desfecho]
- [ ] Concluída
História: [HU-017-pendencias-de-desfecho](historias/HU-017-pendencias-de-desfecho.md)

Como profissional de saúde, quero ser lembrado e ver em um painel as consultas que ainda aguardam desfecho, para não deixar nenhum atendimento sem registro. Requer: HU-016

### [HU-018-agenda-do-dia]
- [ ] Concluída
História: [HU-018-agenda-do-dia](historias/HU-018-agenda-do-dia.md)

Como profissional de saúde, quero uma visão operacional do meu dia com as consultas de hoje, o próximo atendimento e o acesso rápido ao prontuário, para conduzir o expediente sem procurar informação. Requer: HU-016

### [HU-019-escolha-de-data-e-horario]
- [ ] Concluída
História: [HU-019-escolha-de-data-e-horario](historias/HU-019-escolha-de-data-e-horario.md)

Como paciente, quero escolher primeiro o dia e depois o horário livre daquele dia, para encontrar a consulta que me serve sem percorrer listas extensas de horários. Requer: HU-008

### [HU-020-janela-de-agendamento]
- [ ] Concluída
História: [HU-020-janela-de-agendamento](historias/HU-020-janela-de-agendamento.md)

Como profissional de saúde, quero definir até quando no futuro e com quanta antecedência mínima os pacientes podem agendar comigo, para não ser surpreendido por consultas em cima da hora nem comprometer datas distantes. Requer: HU-007

### [HU-021-cancelamento-com-sugestao-de-horarios]
- [ ] Concluída
História: [HU-021-cancelamento-com-sugestao-de-horarios](historias/HU-021-cancelamento-com-sugestao-de-horarios.md)

Como profissional de saúde, quero cancelar uma consulta informando o motivo e oferecer ao paciente acesso direto aos meus próximos horários livres, para que ele remarque com facilidade quando eu tiver um imprevisto. Requer: HU-019

### [HU-022-nova-consulta-a-partir-de-consulta-passada]
- [ ] Concluída
História: [HU-022-nova-consulta-a-partir-de-consulta-passada](historias/HU-022-nova-consulta-a-partir-de-consulta-passada.md)

Como profissional de saúde, quero marcar uma nova consulta para o paciente a partir de uma consulta passada que não aconteceu, mantendo as duas ligadas, para dar continuidade ao cuidado com o histórico honesto do que ocorreu. Requer: HU-016, HU-019

### [HU-023-confirmacao-de-presenca]
- [ ] Concluída
História: [HU-023-confirmacao-de-presenca](historias/HU-023-confirmacao-de-presenca.md)

Como paciente, quero confirmar minha presença ou avisar que não poderei comparecer a partir do lembrete da consulta, para liberar o horário a tempo e dar previsibilidade ao profissional. Requer: HU-011, HU-016

### [HU-024-dados-complementares-do-paciente]
- [ ] Concluída
História: [HU-024-dados-complementares-do-paciente](historias/HU-024-dados-complementares-do-paciente.md)

Como paciente, quero completar e manter atualizados meus dados cadastrais — CPF, RG, telefone, data de nascimento e endereço preenchido a partir do CEP —, para ser corretamente identificado no atendimento e nos documentos emitidos. Requer: HU-002, HU-008

### [HU-025-dados-cadastrais-do-paciente-para-o-profissional]
- [ ] Concluída
História: [HU-025-dados-cadastrais-do-paciente-para-o-profissional](historias/HU-025-dados-cadastrais-do-paciente-para-o-profissional.md)

Como profissional de saúde, quero ver os dados cadastrais necessários ao atendimento dos pacientes com quem tenho vínculo, para identificá-los e contatá-los sem acessar informações além do necessário. Requer: HU-024

### [HU-026-edicao-de-dados-do-profissional]
- [ ] Concluída
História: [HU-026-edicao-de-dados-do-profissional](historias/HU-026-edicao-de-dados-do-profissional.md)

Como profissional de saúde, quero editar meus dados pessoais, profissionais e do local de atendimento — com endereço a partir do CEP e nova validação quando o registro no conselho mudar —, para manter meu perfil correto sem deixar de ser encontrado. Requer: HU-004, HU-005

### [HU-027-aviso-de-expiracao-da-sessao]
- [ ] Concluída
História: [HU-027-aviso-de-expiracao-da-sessao](historias/HU-027-aviso-de-expiracao-da-sessao.md)

Como paciente ou profissional de saúde, quero ser avisado com o tempo restante antes de minha sessão expirar por inatividade e poder continuar conectado, para não perder o que estou fazendo e ter meus dados protegidos quando me ausento. Requer: HU-002, HU-003

### [HU-028-dispositivos-conectados]
- [ ] Concluída
História: [HU-028-dispositivos-conectados](historias/HU-028-dispositivos-conectados.md)

Como paciente ou profissional de saúde, quero ver os dispositivos conectados à minha conta e encerrar os que não reconheço, para manter o controle do meu acesso. Requer: HU-002, HU-003

### [HU-029-troca-de-email]
- [ ] Concluída
História: [HU-029-troca-de-email](historias/HU-029-troca-de-email.md)

Como paciente ou profissional de saúde, quero trocar o e-mail da minha conta com confirmação no novo endereço e aviso no antigo, para manter meu acesso e minhas comunicações sob meu controle. Requer: HU-028

### [HU-030-registro-de-atendimento-estruturado]
- [ ] Concluída
História: [HU-030-registro-de-atendimento-estruturado](historias/HU-030-registro-de-atendimento-estruturado.md)

Como profissional de saúde, quero registrar o atendimento em seções de subjetivo, objetivo, avaliação e plano, com o rascunho preservado enquanto escrevo, para documentar com clareza e sem perder conteúdo em uma interrupção. Requer: HU-012, HU-016

### [HU-031-catalogo-de-exames]
- [ ] Concluída
História: [HU-031-catalogo-de-exames](historias/HU-031-catalogo-de-exames.md)

Como administrador do VIVORA, quero manter o catálogo de exames com código de referência, categoria e preparo, para que os profissionais solicitem exames de forma padronizada. Requer: HU-005

### [HU-032-solicitacao-estruturada-de-exames]
- [ ] Concluída
História: [HU-032-solicitacao-estruturada-de-exames](historias/HU-032-solicitacao-estruturada-de-exames.md)

Como profissional de saúde, quero solicitar exames selecionando-os do catálogo, com indicação clínica, observações e preparo por exame, para emitir pedidos completos e padronizados. Requer: HU-014, HU-031

### [HU-033-combos-de-exames-favoritos]
- [ ] Concluída
História: [HU-033-combos-de-exames-favoritos](historias/HU-033-combos-de-exames-favoritos.md)

Como profissional de saúde, quero salvar grupos de exames que costumo solicitar juntos e aplicá-los com um clique, para agilizar os pedidos recorrentes. Requer: HU-032

### [HU-034-documento-da-solicitacao-de-exames]
- [ ] Concluída
História: [HU-034-documento-da-solicitacao-de-exames](historias/HU-034-documento-da-solicitacao-de-exames.md)

Como paciente, quero baixar a solicitação de exames em um documento de layout profissional, separado por tipo de exame e com autenticidade verificável por quem o recebe, para realizar os exames sem precisar voltar ao consultório. Requer: HU-024, HU-026, HU-032

### [HU-035-exames-mais-solicitados]
- [ ] Concluída
História: [HU-035-exames-mais-solicitados](historias/HU-035-exames-mais-solicitados.md)

Como administrador do VIVORA, quero acompanhar os exames mais solicitados por período e especialidade, sem identificar pacientes, para evoluir o catálogo e apoiar análises futuras. Requer: HU-032

### [HU-036-declaracao-de-comparecimento]
- [ ] Concluída
História: [HU-036-declaracao-de-comparecimento](historias/HU-036-declaracao-de-comparecimento.md)

Como paciente, quero emitir uma declaração de comparecimento de uma consulta realizada, para comprovar minha presença no trabalho ou na escola. Requer: HU-016, HU-034

### [HU-037-dependentes]
- [ ] Concluída
História: [HU-037-dependentes](historias/HU-037-dependentes.md)

Como paciente, quero cadastrar meus filhos menores de idade como dependentes e agendar consultas em nome deles, cada um com seu próprio prontuário, para cuidar da saúde da família em uma única conta. Requer: HU-024

### [HU-038-emancipacao-do-dependente]
- [ ] Concluída
História: [HU-038-emancipacao-do-dependente](historias/HU-038-emancipacao-do-dependente.md)

Como responsável por um dependente que completou 18 anos, quero transferir a ele uma conta própria com seu prontuário, para que ele passe a cuidar da própria saúde com privacidade. Requer: HU-037

### [HU-039-transparencia-de-acesso-ao-prontuario]
- [ ] Concluída
História: [HU-039-transparencia-de-acesso-ao-prontuario](historias/HU-039-transparencia-de-acesso-ao-prontuario.md)

Como paciente, quero saber quais profissionais acessaram meu prontuário e meus dados, e quando, para confiar que minhas informações são vistas apenas por quem me atende. Requer: HU-015

### [HU-040-suporte-e-correcoes-administrativas]
- [ ] Concluída
História: [HU-040-suporte-e-correcoes-administrativas](historias/HU-040-suporte-e-correcoes-administrativas.md)

Como administrador do VIVORA, quero corrigir o CPF e a data de nascimento que o usuário não pode alterar sozinho, com motivo registrado, para resolver os pedidos de suporte sem comprometer a integridade dos registros. Requer: HU-024, HU-037

### [HU-057-conflito-de-dependentes]
- [ ] Concluída
História: [HU-057-conflito-de-dependentes](historias/HU-057-conflito-de-dependentes.md)

Como administrador do VIVORA, quero resolver cadastros de dependentes em conflito, mantendo ou transferindo o responsável com motivo registrado, para que cada menor tenha um único responsável sem perder seu prontuário. Requer: HU-037

### [HU-058-correcao-de-desfecho-pelo-suporte]
- [ ] Concluída
História: [HU-058-correcao-de-desfecho-pelo-suporte](historias/HU-058-correcao-de-desfecho-pelo-suporte.md)

Como administrador do VIVORA, quero corrigir o desfecho de uma consulta depois do prazo de correção do profissional, com motivo registrado no histórico, para atender pedidos de suporte sem comprometer a rastreabilidade. Requer: HU-056

### [HU-041-exportacao-do-prontuario]
- [ ] Concluída
História: [HU-041-exportacao-do-prontuario](historias/HU-041-exportacao-do-prontuario.md)

Como paciente, quero baixar meu prontuário completo em um documento, para levar meu histórico a qualquer profissional e exercer meu direito à portabilidade. Requer: HU-015

### [HU-042-encerramento-de-conta-do-paciente]
- [ ] Concluída
História: [HU-042-encerramento-de-conta-do-paciente](historias/HU-042-encerramento-de-conta-do-paciente.md)

Como paciente, quero encerrar minha conta, com a retenção apenas do que a lei exige guardar, para exercer meu direito de deixar a plataforma. Requer: HU-037, HU-041

### [HU-043-dependente-adulto-sob-cuidado]
- [ ] Concluída

Como paciente, quero cuidar de um adulto sob minha responsabilidade, como um pai idoso, mediante o consentimento dele, para agendar e acompanhar seus atendimentos. Requer: HU-037

### [HU-044-corresponsavel-de-dependente]
- [ ] Concluída

Como responsável por um dependente, quero convidar outro responsável para compartilhar o cuidado dele, para que ambos possam agendar e acompanhar seus atendimentos. Requer: HU-037

### [HU-045-chamados-de-suporte]
- [ ] Concluída

Como paciente ou profissional de saúde, quero abrir e acompanhar pedidos de suporte dentro da plataforma, para resolver problemas sem depender de canais externos. Requer: HU-040

### [HU-046-registro-clinico-com-dados-estruturados]
- [ ] Concluída

Como profissional de saúde, quero registrar sinais vitais e diagnóstico codificado no atendimento, para acompanhar a evolução do paciente com precisão e permitir análises clínicas. Requer: HU-030

### [HU-047-painel-de-exames-do-profissional]
- [ ] Concluída

Como profissional de saúde, quero ver os exames e os grupos de exames que mais solicito, para conhecer meu padrão de pedidos e agilizar os próximos. Requer: HU-033

### [HU-048-assinatura-digital-de-documentos]
- [ ] Concluída

Como profissional de saúde, quero assinar digitalmente os documentos que emito com certificado com validade jurídica, para que sejam aceitos sem assinatura manuscrita. Requer: HU-034

### [HU-049-atestado-medico]
- [ ] Concluída

Como profissional de saúde habilitado, quero emitir atestados para os pacientes que atendo, para documentar afastamentos sem recorrer a outros meios. Requer: HU-034

### [HU-050-receituario]
- [ ] Concluída

Como profissional de saúde habilitado, quero prescrever medicamentos a partir de um catálogo, inclusive os de controle especial, para entregar receitas válidas pela plataforma. Requer: HU-048

### [HU-051-encerramento-de-conta-do-profissional]
- [ ] Concluída

Como profissional de saúde, quero encerrar minha conta preservando a autoria dos registros clínicos que fiz, para deixar a plataforma sem prejudicar o cuidado dos meus pacientes. Requer: HU-026

### [HU-052-restricao-por-faltas-reincidentes]
- [ ] Concluída

Como profissional de saúde, quero que pacientes com faltas reincidentes tenham o agendamento restringido, para proteger meus horários de ausências repetidas. Requer: HU-023

### [HU-053-avaliacao-do-profissional]
- [ ] Concluída

Como paciente, quero avaliar o profissional após uma consulta realizada, para ajudar outros pacientes a escolher com confiança. Requer: HU-016

### [HU-054-lista-de-espera]
- [ ] Concluída

Como paciente, quero entrar em uma lista de espera e ser avisado quando abrir um horário mais cedo com o profissional, para antecipar meu atendimento. Requer: HU-019

### [HU-055-atendimento-clinico-pelo-celular]
- [ ] Concluída

Como profissional de saúde, quero registrar o atendimento e solicitar exames pelo celular durante a consulta, com acessibilidade, para documentar o cuidado sem depender de um computador. Requer: HU-030, HU-032

## Primeira entrega

HU-001 a HU-008 formam a menor entrega funcional utilizável de ponta a ponta: landing page, cadastro dos dois perfis, perfil profissional publicado, busca por especialidade, disponibilidade semanal e agendamento confirmado. HU-009 em diante aprofundam o cuidado e a operação da agenda.

## Evolução da plataforma

HU-016 a HU-042, HU-056, HU-057 e HU-058 formam a evolução atual, em ordem de entrega: gestão de consultas pelo profissional e agendamento (HU-016, HU-056 e HU-017 a HU-023), cadastro e conta (HU-024 a HU-029), registro clínico e exames (HU-030 a HU-036) e dependentes, transparência e direitos do titular (HU-037 a HU-042, HU-057 e HU-058). HU-043 a HU-055 são evoluções futuras, entregues por último.

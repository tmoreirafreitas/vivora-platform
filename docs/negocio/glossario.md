# Glossário — VIVORA

**Atualizado:** 2026-12-08 · **Território:** `ape-docs` · **Fontes:** nomes de negócio e tabelas de [`docs/banco/mer.md`](../banco/mer.md) (fonte da verdade do vocabulário) e [`docs/banco/der.md`](../banco/der.md); decisões de produto em `AGENTS.md`

> O VIVORA tem **um vocabulário só**: os nomes em português são os nomes oficiais do negócio; a coluna **"nome no código (en)"** é o **mapa oficial** para o código, que é escrito em inglês. Ninguém inventa sinônimo — nem no produto, nem no código. Nome sem tabela é conceito que não vira registro próprio.

---

## Identidade e perfis

| Termo (pt-BR) | O que é, em uma frase | Nome no código (en) |
|---|---|---|
| **Conta de Acesso** | O registro único de quem entra no VIVORA — paciente, profissional ou administrador — com e-mail e senha. | `users` |
| **Paciente** | O papel de quem busca atendimento e agenda consultas; é o titular dos dados de saúde. | `patients` |
| **Profissional de saúde** | O papel de quem atende, define a própria agenda e registra o cuidado. | `professionals` |
| **Administrador do VIVORA** | O papel da equipe do produto, único que valida cadastros de profissionais. | `admins` |
| **Especialidade** | Cada área de atuação do catálogo fixo do produto (ex.: cardiologia, pediatria). | `specialties` |
| **Catálogo de especialidades** | A lista fixa de especialidades definida pelo produto; o profissional escolhe nela, não cria a sua. | `specialties` (conteúdo do catálogo) |
| **Credenciamento do profissional** | O conjunto que o administrador valida: registro no conselho e situação do cadastro (pendente, aprovado ou rejeitado). | `professional_credentialing` |
| **Especialidade do profissional** | A relação de cada profissional com as especialidades que atende. | `professional_specialties` |
| **Local de atendimento** | O único endereço presencial onde o profissional atende, com cidade/região para a busca. | `professional_locations` |
| **Envio de credenciamento** | O registro de que o profissional submeteu (ou reenviou) o cadastro para análise. | `credentialing_submissions` |
| **Análise de credenciamento** | A decisão do administrador sobre um envio — aprovar ou rejeitar, com motivo e autor. | `credentialing_reviews` |
| **Perfil publicado** | O perfil que aparece na busca: só existe quando o cadastro está aprovado, com local cadastrado e ao menos uma especialidade. | predicado na view `v_published_professional_search` (não é registro próprio) |
| **Recuperação de acesso** | O caminho de quem esqueceu a senha: pedido por e-mail e definição de nova senha por link de uso único. | `password_reset_tokens` |
| **Sessão de acesso** | O acesso contínuo de quem entrou, com renovação automática e revogável. | `refresh_tokens` |

## Agenda

| Termo (pt-BR) | O que é, em uma frase | Nome no código (en) |
|---|---|---|
| **Disponibilidade** | O que o profissional disponibiliza para agendamento: a grade semanal, a duração do atendimento e as exceções. | contexto `availability` |
| **Grade semanal** | O padrão recorrente de dias e faixas de horário em que o profissional atende. | `weekly_schedules` |
| **Duração do atendimento** | O tempo padrão de cada consulta do profissional, que recorta a grade em horários. | `availability_settings` |
| **Exceção de disponibilidade** | Folga, feriado ou bloqueio pontual sobre datas concretas. | `availability_exceptions` |
| **Horário livre** | Um horário que o paciente pode escolher agora — resultado do cálculo entre grade, exceções e consultas já marcadas; não fica guardado, é apurado na hora. | sem tabela — calculado na leitura (ADR-0006) |
| **Horizonte de agendamento** | A janela de dias à frente em que a agenda é visível (padrão sugerido: 60 dias); é parâmetro, não regra fixa. | parâmetro de configuração |
| **Consulta** | O atendimento marcado: paciente, profissional, horário e situação (agendada, realizada ou cancelada). | `appointments` |
| **Agendamento imediato** | O horário escolhido pelo paciente é confirmado e garantido na hora, sem aprovação do profissional. | regra do caso de uso de agendar (HU-008) |
| **Remarcação** | Trocar o horário de uma consulta futura em um único movimento: libera o antigo e garante o novo ao mesmo tempo. | caso de uso de remarcar (HU-010) |
| **Conflito de horário** | A situação impossível no VIVORA: duas consultas sobrepostas do mesmo profissional, ou do mesmo paciente. | impedido pelas garantias de não-sobreposição (ADR-0005) |
| **Vínculo de atendimento** | A relação paciente ↔ profissional que nasce no primeiro agendamento e autoriza o acesso ao prontuário; é permanente. | `care_links` |
| **Fuso do profissional** | A região horária em que a grade do profissional é interpretada (padrão: America/Sao_Paulo). | fuso em `professionals` |

## Prontuário

| Termo (pt-BR) | O que é, em uma frase | Nome no código (en) |
|---|---|---|
| **Prontuário** | O conjunto de tudo que foi registrado sobre a saúde de um paciente, em ordem cronológica; é uma leitura, não um registro separado. | agregado na view `v_medical_record` (sem tabela própria) |
| **Registro de atendimento** | O texto clínico do que foi avaliado e conduzido em uma consulta realizada, com autor identificado. | `clinical_notes` |
| **Pedido de exames** | O pedido de exames e instruções que o profissional faz a um paciente que atende. | `exam_requests` |
| **Consulta realizada** | A consulta que aconteceu; é o que libera o registro de atendimento. | estado da consulta (HU-009 → HU-012) |

## Comunicações

| Termo (pt-BR) | O que é, em uma frase | Nome no código (en) |
|---|---|---|
| **Central de notificações** | O espaço dentro do VIVORA onde cada usuário vê seus avisos, em ordem cronológica, com lida/não lida. | `notifications` |
| **Confirmação de agendamento** | O aviso de que a consulta foi marcada, enviado ao paciente e ao profissional. | evento de notificação (HU-011) |
| **Lembrete** | O aviso enviado 24 horas antes da consulta; é re-marcado quando a consulta é remarcada. | evento de notificação (HU-011) |
| **Aviso de cancelamento** | O aviso de que a consulta foi cancelada, enviado a quem não cancelou. | evento de notificação (HU-011) |

## Conceitos de produto

| Termo (pt-BR) | O que é, em uma frase |
|---|---|
| **Fatia vertical** | A forma de entregar o produto: cada história atravessa tudo — do registro ao contrato à tela — em uma única entrega. |
| **Primeira entrega** | O conjunto HU-001 a HU-008: da página inicial ao agendamento com garantia de horário. |
| **LGPD** | A lei brasileira de proteção de dados que rege como dados pessoais e clínicos são protegidos e quem pode vê-los. |

## Como manter

Nome novo no produto → entra aqui primeiro, com o nome em inglês correspondente, e só depois no código e nos modelos ([`mer.md`](../banco/mer.md)). Os nomes desta tabela são os mesmos do modelo de dados; se divergirem, o `mer.md` e o código mandam no nome técnico e este glossário é corrigido no mesmo fluxo.

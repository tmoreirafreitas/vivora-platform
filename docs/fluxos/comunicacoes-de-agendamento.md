# Fluxo — Comunicações de agendamento (HU-011)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Application/Scheduling/Services/MontarNotificacoesDeConsulta.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/AgendarConsulta.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/CancelarConsulta.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/CancelarMinhaConsulta.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/RemarcarMinhaConsulta.cs`, `VIVORA_SERVICE/src/Domain/Notifications/Notification.cs`, `VIVORA_SERVICE/src/Application/Notifications/UseCases/EntregarEmailsPendentes.cs`, `VIVORA_SERVICE/src/Api/Notifications/Endpoints/NotificationsEndpoints.cs`, `VIVORA_CLIENT/src/app/features/notificacoes/central-notificacoes/` e os testes de integração — descreve o código **implementado**, não o planejado.

> Toda consulta marcada, remarcada ou cancelada comunica os dois lados na hora, em dois canais: a **central de notificações** da plataforma (sempre garantida, porque a mensagem nasce na mesma transação do fato) e o **e-mail** (melhor esforço, com retentativa limitada pelo worker). O lembrete nasce pré-criado no agendamento para vencer 24 horas antes da consulta: remarcar re-escreve o vencimento e cancelar o remove se ele ainda não disparou.

```mermaid
sequenceDiagram
    actor P as "Paciente"
    actor M as "Profissional"
    participant SPA as "SPA"
    participant API as "API Scheduling"
    participant DB as "PostgreSQL"
    participant W as "Worker de e-mail"
    participant SMTP as "SMTP (Mailpit em dev)"

    alt "agendamento confirmado"
        P->>SPA: "escolhe o horário livre e confirma"
        SPA->>API: "POST /api/profissionais/{id}/consultas"
        API->>DB: "consulta e vínculo numa transação"
        API->>DB: "confirmação e lembrete dos dois lados na mesma transação"
        DB-->>API: "tudo ou nada gravados juntos"
        API-->>SPA: "201 com a consulta confirmada"
        W->>DB: "lê e-mails pendentes vencidos em lote limitado"
        DB-->>W: "confirmação do paciente e do profissional"
        W->>SMTP: "confirmações com link para a página de cada um"
        SMTP-->>W: "aceite registrado por envio"
        W->>DB: "marca cada envio como enviado"
    else "vencimento do lembrete (24h antes)"
        W->>DB: "lê lembretes pendentes vencidos"
        DB-->>W: "lembrete do paciente e do profissional"
        W->>SMTP: "lembretes com a outra parte e o horário da consulta"
        W->>DB: "marca cada envio como enviado"
    else "central consultada"
        P->>SPA: "abre a central de notificações"
        SPA->>API: "GET /api/notificacoes"
        API->>DB: "mensagens de inbox vencidas do dono em ordem cronológica"
        DB-->>API: "página com lida e não lida"
        API-->>SPA: "200 com a página"
        SPA-->>P: "mensagens com marcação de leitura"
    end
```

## Mapa de eventos, destinatários e canais

| Evento | Destinatários | Canais | Vencimento |
|---|---|---|---|
| `appointment_created` (confirmação) | paciente e profissional | inbox + e-mail para cada um | imediato |
| `appointment_reminder` (lembrete) | paciente e profissional | inbox + e-mail para cada um | `starts_at − 24h`, pré-criado no agendamento |
| `appointment_cancelled` (cancelamento) | só o outro lado — quem cancela já sabe | inbox + e-mail | imediato |
| `appointment_rescheduled` (remarcação) | paciente e profissional | inbox + e-mail para cada um | imediato |

## Regras que o fluxo aplica

- **A comunicação nasce com o fato** (critério 1): agendar, cancelar e remarcar gravam as linhas de notificação na **mesma transação** da mudança da consulta. Disputa perdida ou remarcação recusada faz rollback de tudo — nenhuma mensagem órfã de uma consulta que não aconteceu. A central lê direto a tabela: ela é o canal garantido.
- **Lembrete pré-criado e re-marcado** (critério 2): as linhas do lembrete nascem com o agendamento vencendo 24 horas antes do início em UTC. Remarcar re-escreve o vencimento das linhas existentes para o novo horário (rearmando as que já dispararam, para o novo lembrete sair no novo instante) e atualiza o aviso de remarcação no lugar — a unicidade por evento-consulta-destinatário-canal do DER §4.1 impede duplicar. Consulta marcada a menos de 24 horas tem o lembrete já vencido no ato: o worker o dispara logo após a confirmação.
- **Cancelamento avisa o outro lado e cala o lembrete** (critério 3): cancelar pelos dois lados grava o aviso só para quem não cancelou. O lembrete que ainda não foi comunicado é removido na mesma transação — e-mail pendente ou falho e inbox ainda não vencida somem. O lembrete já disparado fica como histórico, seguido do aviso de cancelamento. Marcar como realizada aplica a mesma remoção do pendente.
- **Central cronológica com leitura** (critério 4): a lista mostra só as mensagens de inbox já vencidas do dono — o lembrete pré-criado só aparece quando vence — da mais recente para a mais antiga, paginada (padrão 10, máximo 100). Marcar uma como lida é idempotente e marcar todas alcança todas as vencidas não lidas do dono num só comando na origem. Mensagem de outro dono e inexistente devolvem o mesmo `404 notificacao-nao-encontrada`.
- **E-mail é melhor esforço com estado** (ADR-0009): cada envio guarda tentativas, próxima tentativa e última falha. Falha de SMTP não desfaz a consulta nem a mensagem da central — o worker retenta com backoff limitado e fecha em falha no teto, sem reenviar o já enviado.
- **Conteúdo mínimo e sem dado clínico**: o snapshot de cada mensagem traz a outra parte e o horário da consulta formatado no fuso do profissional (pt-BR). O e-mail leva link para a página do destinatário — consultas do paciente, agenda do profissional — sobre a base pública do cliente. Nome, e-mail completo e conteúdo nunca vão para log.
- **Só os dois papéis têm central**: paciente e profissional leem e marcam as próprias mensagens pelo `sub` da sessão. Visitante recebe `401` e o administrador `403` pela política do papel. Sem SMS, push ou preferência de canal neste escopo.

## Modelos de e-mail

O assunto é o título do snapshot e o corpo carrega o texto gravado mais o link. A data sai no fuso do profissional.

| Evento | Assunto para o paciente | Assunto para o profissional |
|---|---|---|
| Confirmação | Consulta confirmada | Nova consulta agendada |
| Lembrete | Lembrete de consulta | Lembrete de consulta |
| Cancelamento | Consulta cancelada | Consulta cancelada |
| Remarcação | Consulta remarcada | Consulta remarcada |

## Contrato (espelha `NotificationsEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/notificacoes?pagina=&tamanhoPagina=` | paciente ou profissional (dono) | `200` página `{itens, pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` — item `{id, evento, titulo, corpo, lida, quando, consultaId}` | `400 paginacao-invalida` · `401`/`403` do transporte |
| `POST /api/notificacoes/{id}/ler` | paciente ou profissional (dono) | `200` com a mensagem já lida | `401`/`403` do transporte · `404 notificacao-nao-encontrada` |
| `POST /api/notificacoes/ler-todas` | paciente ou profissional (dono) | `200 {marcadas}` | `401`/`403` do transporte |

Os encerramentos de leitura não recebem corpo: o dono vem do `sub` e o instante é o do servidor. `quando` é o vencimento efetivo da mensagem para o destinatário — para o lembrete, o instante do disparo.

## Telas

- **Central de notificações** (`/minha-conta/notificacoes`, autenticada): cada mensagem é uma linha com título, corpo, instante no fuso de quem lê e o estado em texto ("Não lida" com borda lateral de destaque, "Lida"). Não lida oferece "Marcar como lida" na própria linha; havendo não lidas, "Marcar todas como lidas" aparece no topo e o resultado volta no mesmo vocabulário ("2 mensagens marcadas como lidas"). "Mostrar mais mensagens" anexa a próxima página. Vazia orienta que confirmações, lembretes e avisos aparecem ali e volta para a conta; falha de rede ou do servidor oferece nova tentativa, e falha ao marcar mostra o detalhe junto à ação. Conta que não é de paciente nem profissional vê o aviso da área, sem nenhuma chamada da central. O link mora em **Minha conta** para os dois papéis.

**Fluxos irmãos:** [agendar-consulta.md](agendar-consulta.md) · [agenda-do-profissional.md](agenda-do-profissional.md) · [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md) · [recuperacao-de-acesso.md](recuperacao-de-acesso.md)

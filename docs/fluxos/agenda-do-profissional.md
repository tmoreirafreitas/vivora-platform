# Fluxo — Agenda do profissional (HU-009)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Scheduling/Endpoints/SchedulingEndpoints.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/ListarMinhaAgenda.cs`, `CancelarConsulta.cs`, `MarcarConsultaRealizada.cs`, `VIVORA_SERVICE/src/Domain/Scheduling/Appointment.cs`, `VIVORA_CLIENT/src/app/features/agendamento/minha-agenda/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O profissional vê as consultas futuras da própria agenda organizadas por data — paciente, horário e status — e encerra cada uma delas na própria linha: **cancelar** (com confirmação, liberando o horário) ou **marcar como realizada** (o gatilho que libera o registro do atendimento, HU-012). Cancelada ou realizada, a consulta sai da garantia de não-conflito no banco e a linha fica no histórico com autor e instante do ato.

```mermaid
sequenceDiagram
    actor PR as "Profissional"
    actor PA as "Paciente"
    participant SPA as "SPA (Minha agenda)"
    participant API as "API Scheduling"
    participant DB as "PostgreSQL"

    PR->>SPA: "abre Minha agenda"
    SPA->>API: "GET /api/profissionais/minha-agenda"
    API-->>SPA: "futuras paginadas, nome do paciente em lote"
    PR->>SPA: "confirma cancelar ou marcar realizada"
    SPA->>API: "POST /api/profissionais/minha-agenda/{id}/cancelar ou /marcar-realizada"
    API->>API: "é agendada e é do profissional? (passada não cancela)"
    API->>DB: "transição de status com autor e instante"
    DB-->>API: "encerrada, o horário sai da garantia"
    alt "cancelada ou realizada"
        API-->>SPA: "200 com o novo status"
        SPA->>PR: "linha atualizada com o desfecho nomeado"
        PA->>SPA: "vê a consulta cancelada na própria lista"
    else "inexistente, de outro profissional ou já encerrada"
        API-->>SPA: "404 único ou 409 tipado, nada muda"
        SPA->>SPA: "aviso com o detalhe do servidor e agenda recarregada"
    end
```

## Máquina de estados da consulta

```mermaid
stateDiagram-v2
    [*] --> scheduled: "consulta confirmada no agendamento"
    scheduled --> scheduled: "paciente remarca para outro horário do mesmo profissional (HU-010)"
    scheduled --> cancelled: "profissional cancela antes do início"
    scheduled --> completed: "profissional marca como realizada"
    cancelled --> [*]
    completed --> [*]
```

## Regras que o fluxo aplica

- **Agenda do dono, por data** (critério 1): futuras de qualquer status em ordem crescente de início, paginadas (padrão 10, máximo 100, metadados de navegação) com o nome do paciente lido em lote — nunca e-mail nem dado clínico. A tela agrupa por dia no fuso de quem lê. Passada não entra: o histórico completo é da HU-015.
- **Cancelar libera o horário** (critério 2): só consulta agendada com início futuro pode ser cancelada; ela fica `cancelled` com autor (o profissional da sessão) e instante registrados e sai da garantia de não-conflito no banco — o horário volta a aparecer nos livres. Não há campo de motivo nesta entrega.
- **Realizada grava o instante** (critério 4): só consulta agendada pode ser marcada como realizada, em qualquer data — a futura do critério ou a passada pendente de conclusão. O `completed_at` é o gatilho que libera o registro do atendimento (HU-012).
- **Encerrada é terminal**: repetir cancelamento ou realização sobre consulta já cancelada ou realizada devolve `409 consulta-ja-encerrada`; cancelar consulta já passada devolve `409 consulta-nao-cancelavel` — o caminho dela é marcar como realizada.
- **Só o dono encerra** (critério 5): consulta de outro profissional e consulta inexistente devolvem o mesmo `404 consulta-nao-encontrada`, sem confirmar existência nem titular. O profissional vem sempre do `sub` do token, nunca de um id do corpo.
- **O paciente enxerga o cancelamento** (critério 3): a lista de próximas consultas do paciente passa a mostrar agendadas **e canceladas** futuras com o respectivo status; realizada e passada ficam fora (histórico é da HU-015). A comunicação ativa por e-mail e central de notificações chegou com a HU-011 ([comunicacoes-de-agendamento.md](comunicacoes-de-agendamento.md)): cancelar e realizar removem o lembrete pendente na mesma transação do encerramento, e o outro lado recebe o aviso de cancelamento nos dois canais.
- **O paciente também encerra e remarca do lado dele** (HU-010): cancelar pela própria lista grava o paciente como autor, e a remarcação troca o intervalo da mesma consulta numa transação — a agenda do profissional passa a mostrar a consulta no novo horário, sem linha cancelada intermediária. Ver [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md).
- **Registro e prontuário na linha** (HU-012): a linha realizada oferece "Registro do atendimento" (tela própria da consulta) e toda linha oferece "Prontuário" do paciente, onde ficam os registros de todos os autores e as realizadas ainda sem registro. Ver [registro-de-atendimento.md](registro-de-atendimento.md).

## Contrato (espelha `SchedulingEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/minha-agenda?pagina=&tamanhoPagina=` | papel profissional | `200 {itens[{id, pacienteId, pacienteNome, inicio, fim, status}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` |
| `POST /api/profissionais/minha-agenda/{consultaId}/cancelar` | papel profissional (dono) | `200 {id, pacienteId, inicio, fim, status: cancelled}` | `401`/`403` do transporte · `404 consulta-nao-encontrada` · `409 consulta-ja-encerrada` · `409 consulta-nao-cancelavel` |
| `POST /api/profissionais/minha-agenda/{consultaId}/marcar-realizada` | papel profissional (dono) | `200 {id, pacienteId, inicio, fim, status: completed}` | `401`/`403` do transporte · `404 consulta-nao-encontrada` · `409 consulta-ja-encerrada` |

Os encerramentos não recebem corpo: quem encerra é o dono da sessão e o instante é o do servidor. Sem login, 401; paciente e administrador recebem 403 pela política do papel.

## Telas

- **Minha agenda** (`/minha-conta/agenda`, autenticada): título e, por dia, as consultas com nome do paciente, faixa de horário e status em texto ("Agendada", "Cancelada", "Realizada" — nunca só por cor). Consulta agendada oferece "Cancelar consulta" e "Marcar como realizada", cada uma com confirmação inline na própria linha ("Sim, cancelar consulta" avisa que o horário volta a ficar livre); o sucesso nomeia o resultado e atualiza a linha no lugar. Erro tipado do servidor volta como alerta com o detalhe e a agenda recarrega; falha de rede mantém a confirmação aberta para nova tentativa. A linha realizada oferece ainda "Registro do atendimento" e toda linha oferece "Prontuário" do paciente (HU-012). Vazia, orienta à configuração de disponibilidade. Conta que não é de profissional vê o aviso da área, sem nenhuma chamada da agenda.
- **Minhas consultas do paciente** (`/minha-conta/consultas`, autenticada): a consulta cancelada pelo profissional permanece na lista com o status "Cancelada" (HU-009) ao lado das agendadas.

**Fluxos irmãos:** [agendar-consulta.md](agendar-consulta.md) · [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md) · [disponibilidade-de-atendimento.md](disponibilidade-de-atendimento.md)

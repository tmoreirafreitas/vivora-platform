# Fluxo — Cancelar ou remarcar consulta (HU-010)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Scheduling/Endpoints/SchedulingEndpoints.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/CancelarMinhaConsulta.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/RemarcarMinhaConsulta.cs`, `VIVORA_SERVICE/src/Domain/Scheduling/Appointment.cs`, `VIVORA_CLIENT/src/app/features/agendamento/minhas-consultas/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O paciente encerra ou move a própria consulta na linha dela em **Minhas consultas**: cancelar pede confirmação e devolve o horário à agenda; remarcar escolhe outro horário livre do **mesmo** profissional e troca o intervalo da consulta na mesma operação — o horário antigo é liberado e o novo garantido juntos, então a consulta nunca fica sem horário. Se o novo horário foi ocupado durante o fluxo, a consulta original permanece intacta no horário antigo.

```mermaid
sequenceDiagram
    actor P as "Paciente"
    participant SPA as "SPA (Minhas consultas)"
    participant API as "API Scheduling"
    participant AVL as "Leitura de disponibilidade"
    participant DB as "PostgreSQL"

    alt "cancelar"
        P->>SPA: "confirma o cancelamento na linha da consulta"
        SPA->>API: "POST /api/pacientes/minhas-consultas/{id}/cancelar"
        API->>API: "é agendada e é do paciente? (passada não cancela)"
        API->>DB: "status cancelada com autor e instante"
        DB-->>API: "consulta sai da garantia e o horário volta a ficar livre"
        API-->>SPA: "200 com o novo status"
        SPA->>P: "linha atualizada como cancelada"
    else "remarcar"
        P->>SPA: "abre a remarcação e escolhe um horário livre do profissional"
        SPA->>API: "GET horários livres do profissional"
        API-->>SPA: "horários livres paginados"
        P->>SPA: "confirma a remarcação para o horário escolhido"
        SPA->>API: "POST /api/pacientes/minhas-consultas/{id}/remarcar {inicio}"
        API->>AVL: "o instante é horário livre exato do mesmo profissional?"
        API->>API: "a própria agenda está livre no novo horário?"
        API->>DB: "troca o intervalo da consulta numa transação"
        alt "remarcada"
            DB-->>API: "novo horário garantido e antigo liberado no mesmo commit"
            API-->>SPA: "200 com o novo intervalo"
            SPA->>P: "linha atualizada com o novo horário"
        else "novo horário ocupado ou agenda sobreposta"
            DB-->>API: "conflito da restrição e troca desfeita"
            API-->>SPA: "409 tipado e consulta original intacta"
            SPA->>SPA: "alerta com o detalhe e horários livres recarregados"
        end
    else "consulta passada, já encerrada ou de outro paciente"
        API-->>SPA: "409 tipado ou 404 único, nada muda"
        SPA->>SPA: "aviso com o detalhe do servidor"
    end
```

## Máquina de estados da consulta

```mermaid
stateDiagram-v2
    [*] --> scheduled: "consulta confirmada no agendamento"
    scheduled --> scheduled: "paciente remarca para outro horário do mesmo profissional"
    scheduled --> cancelled: "paciente ou profissional cancela antes do início"
    scheduled --> completed: "profissional marca como realizada"
    cancelled --> [*]
    completed --> [*]
```

## Regras que o fluxo aplica

- **Cancelar libera o horário** (critério 1): só consulta agendada com início futuro pode ser cancelada pelo paciente; ela fica `cancelled` com o paciente como autor e o instante registrados e sai da garantia de não-conflito no banco — o horário volta a aparecer nos livres. Não há campo de motivo nesta entrega.
- **Remarcação é um só ato** (critério 2): a mesma consulta troca de intervalo numa única transação — não existe o estado "cancelada e sem novo horário". O novo início precisa ser um horário livre exato do mesmo profissional (grade vigente recortada pela duração, sem exceção e sem consulta, futuro e dentro do horizonte visível). A duração é a vigente no ato da remarcação e congela de novo; identidade, profissional e vínculo não mudam.
- **Disputa mantém a original** (critério 3): se outro paciente ocupou o novo horário durante o fluxo, a restrição de exclusão do banco desfaz a troca inteira — o paciente recebe `horario-indisponivel` e a consulta permanece no horário antigo, intacta. Sobreposição com outra consulta do próprio paciente (com este ou outro profissional) devolve `conflito-na-sua-agenda`, também sem tocar a original. Sob contenção simultânea do índice, as duas escritas podem ocasionalmente deadlockar: nesse caso a operação repete a transação (limitado a três tentativas) e a nova tentativa volta o mesmo `409` tipado — nunca um erro interno.
- **Passada não se cancela nem se remarca** (critério 4): cancelar ou remarcar consulta com início no passado devolve `409 consulta-no-passado`. Consulta já cancelada ou realizada devolve `409 consulta-ja-encerrada` — encerrada é terminal, e remarcar não a ressuscita.
- **Só o dono mexe** (critério 5, lado paciente): consulta de outro paciente e consulta inexistente devolvem o mesmo `404 consulta-nao-encontrada`, sem confirmar existência nem titular. O paciente vem sempre do `sub` do token, nunca de um id do corpo. O profissional vê o efeito na própria agenda: a cancelada aparece com status "Cancelada" e a remarcada aparece no novo horário.
- **Remarcar não exige publicação**: o vínculo entre paciente e profissional já existe — o novo horário só nasce da grade vigente, lida pela mesma conta dos horários livres públicos. Remarcar para outro profissional não existe neste fluxo: seria um novo agendamento.

## Contrato (espelha `SchedulingEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/pacientes/minhas-consultas/{consultaId}/cancelar` | papel paciente (dono) | `200 {id, pacienteId, inicio, fim, status: cancelled}` | `401`/`403` do transporte · `404 consulta-nao-encontrada` · `409 consulta-ja-encerrada` · `409 consulta-no-passado` |
| `POST /api/pacientes/minhas-consultas/{consultaId}/remarcar` `{inicio}` | papel paciente (dono) | `200 {id, profissionalId, inicio, fim, status: scheduled}` | `401`/`403` do transporte · `400 validacao-de-campo` · `404 consulta-nao-encontrada` · `409 consulta-ja-encerrada` · `409 consulta-no-passado` · `409 horario-indisponivel` · `409 conflito-na-sua-agenda` |

Os encerramentos não recebem corpo: quem cancela é o dono da sessão e o instante é o do servidor. Na remarcação o corpo carrega só o `inicio` absoluto: o fim deriva da duração vigente e o profissional é o da própria consulta. Sem login, 401; profissional e administrador recebem 403 pela política do papel.

## Telas

- **Minhas consultas** (`/minha-conta/consultas`, autenticada): cada consulta agendada oferece "Cancelar consulta" e "Remarcar consulta", cada uma com confirmação inline na própria linha — cancelar avisa que o horário volta a ficar livre ("Sim, cancelar consulta"); remarcar expande um painel com os horários livres do mesmo profissional em botões (dia abreviado e faixa de relógio no fuso de quem lê), escolher um horário abre a confirmação nomeada ("Remarcar consulta" → o novo horário) e concluir atualiza a linha no lugar com o aviso do novo horário. Erro tipado do servidor volta como alerta com o detalhe — na remarcação a escolha se desfaz, os livres recarregam e a consulta segue no horário antigo; falha de rede mantém a confirmação aberta para nova tentativa. Consulta cancelada não oferece ações. Conta que não é de paciente vê o aviso da área, sem nenhuma chamada das consultas.

**Fluxos irmãos:** [agendar-consulta.md](agendar-consulta.md) · [agenda-do-profissional.md](agenda-do-profissional.md) · [disponibilidade-de-atendimento.md](disponibilidade-de-atendimento.md)

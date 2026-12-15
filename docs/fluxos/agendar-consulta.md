# Fluxo — Agendar consulta (HU-008)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Scheduling/Endpoints/SchedulingEndpoints.cs`, `VIVORA_SERVICE/src/Application/Scheduling/UseCases/`, `VIVORA_SERVICE/src/Domain/Scheduling/` (consulta e vínculo), `VIVORA_CLIENT/src/app/features/agendamento/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O paciente escolhe um horário livre na página pública do profissional e a consulta é **confirmada no mesmo momento** — sem aprovação prévia. A garantia de que ninguém ocupa o mesmo horário duas vezes é do banco (duas restrições de exclusão gist, uma por profissional e uma por paciente); a regra de disponibilidade — grade, bloqueio, duração — continua no domínio, lida pelo contrato com o módulo de disponibilidade.

```mermaid
sequenceDiagram
    actor P as "Paciente"
    actor V as "Visitante sem login"
    participant SPA as "SPA (página pública do profissional)"
    participant API as "API Scheduling"
    participant AVL as "Leitura de disponibilidade"
    participant DB as "PostgreSQL"

    P->>SPA: "escolhe um horário livre e confirma"
    SPA->>API: "POST /api/profissionais/{id}/consultas {inicio}"
    API->>API: "profissional publicado? horário livre exato? agenda do paciente livre?"
    API->>DB: "consulta e vínculo na mesma transação"
    DB-->>API: "confirmada, ou conflito da constraint do perdedor"
    alt "confirmada"
        API-->>SPA: "201 consulta confirmada"
        SPA->>P: "vai para Minhas consultas"
    else "horário indisponível ou agenda sobreposta"
        API-->>SPA: "409 erro tipado, nenhuma consulta criada"
        SPA->>SPA: "recarrega os horários livres"
    end
    V->>SPA: "clica num horário sem login"
    SPA->>V: "login ou cadastro, com retorno a esta página"
```

## Regras que o fluxo aplica

- **Confirmação imediata do horário livre exato** (critério 1): só pode ser agendado o início que consta nos horários livres calculados — grade recortada pela duração vigente, sem exceção e sem consulta de pé, no futuro e dentro do horizonte visível, de profissional publicado. O fim nunca vem do cliente: é o início mais a duração vigente, **congelada** na consulta (mudar a grade depois não reescreve o agendado).
- **Disputa resolvida no banco** (critério 2): entre a leitura de livres e a escrita, outro paciente pode confirmar o mesmo horário. A restrição de exclusão por profissional recusa a segunda escrita (SQLSTATE 23P01) e a transação inteira desfaz — **nenhuma consulta fantasma e nenhum vínculo órfão**; o perdedor recebe `horario-indisponivel` e a tela recarrega os livres. Sob contenção simultânea do índice gist, as duas escritas podem ocasionalmente **deadlockar** (SQLSTATE 40P01) em vez de esperar a exclusão: nesse caso a confirmação repete a transação inteira (limitado a três tentativas) e a nova tentativa esbarra na restrição já commitada pelo vencedor, voltando o mesmo `409` tipado — nunca um erro interno.
- **Agenda do próprio paciente protegida** (critério 3): consulta sobreposta — com o mesmo profissional ou com outro — é recusada com `conflito-na-sua-agenda`, primeiro na checagem do caso de uso e, sob concorrência, na restrição por paciente. Horários encostados (um termina quando o outro começa) não conflitam: o intervalo é semiaberto `[início, fim)`.
- **Só paciente agenda** (critério 4): visitante recebe 401 e é levado ao login/cadastro — com retorno validado à página do profissional, sem reserva prévia do horário; profissional e administrador recebem 403. O paciente é sempre o `sub` do token, nunca um id do corpo.
- **Não publicado não agenda**: profissional sem publicação derivada (pendente, rejeitado ou perfil incompleto) e profissional inexistente devolvem o mesmo 404 do perfil público, sem revelar cadastro ou situação.
- **O vínculo nasce na mesma operação** (critério 6): consulta e vínculo paciente–profissional persistem numa única transação — o vínculo é a base de permissão do prontuário e é único por par: a segunda consulta do mesmo par o encontra pronto, sem duplicar.
- **Lista do paciente** (critério 5 + HU-009): próximas consultas agendadas **e canceladas pelo profissional** em ordem crescente de início, paginadas (padrão 10, máximo 100) com o nome do profissional lido em lote e o status de cada uma — passada e realizada fora; o histórico completo é da HU-015.

## Contrato (espelha `SchedulingEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/profissionais/{id}/consultas` `{inicio}` | papel paciente | `201 {id, profissionalId, inicio, fim, status}` | `401`/`403` do transporte · `400 validacao-de-campo` · `404 perfil-nao-encontrado` · `409 horario-indisponivel` · `409 conflito-na-sua-agenda` |
| `GET /api/pacientes/minhas-consultas?pagina=&tamanhoPagina=` | papel paciente | `200 {itens[{id, profissionalId, profissionalNome, inicio, fim, status}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` |

O corpo do agendamento carrega só o `inicio` absoluto: o fim deriva da duração vigente e o paciente vem do `sub` do token. Os horários oferecidos na tela vêm de `GET /api/profissionais/{id}/horarios-livres` (fluxo de disponibilidade), anônimo e só para publicados.

## Telas

- **Página pública do profissional** (`/profissionais/:id`, anônima): abaixo do cartão do perfil, a seção **Horários livres** lista os horários em botões (dia abreviado e faixa de relógio no fuso de quem lê), com mostrar mais anexando páginas. Paciente escolhe um horário e confirma em linha ("Agendar consulta" → a lista de consultas); o 409 volta como alerta com a orientação do servidor e a lista recarrega. O visitante que clica é levado ao login/cadastro com retorno a esta página. Profissional e administrador veem o aviso da área do paciente, sem ação de agendar.
- **Minhas consultas** (`/minha-conta/consultas`, autenticada): cada consulta mostra profissional, data e faixa de horário e o estado em texto — "Agendada" ou "Cancelada" (a cancelada pelo profissional, HU-009); mostrar mais anexa as seguintes. A consulta agendada oferece cancelar e remarcar na própria linha (HU-010, ver [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md)). Vazia, aponta a busca de profissionais. Conta que não é de paciente vê o aviso da área, sem nenhuma chamada das consultas.
- **Estados**: carregando; falha de carregamento com nova tentativa nomeada; nenhum horário livre indicado com orientação de voltar mais tarde; erro da confirmação no aviso (horário indisponível ou agenda sobreposta, com a orientação correspondente); sucesso nomeado pela navegação à lista já com a nova consulta.

**Fluxos irmãos:** [disponibilidade-de-atendimento.md](disponibilidade-de-atendimento.md) · [perfil-publico-do-profissional.md](perfil-publico-do-profissional.md) · [busca-de-profissionais.md](busca-de-profissionais.md)

# Fluxo — Pedido de exames (HU-014)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Clinical/Endpoints/PedidoExamesEndpoints.cs`, `VIVORA_SERVICE/src/Application/Clinical/UseCases/CriarPedidoExames.cs`, `ObterPedidoExames.cs`, `EditarPedidoExames.cs` e `ListarProntuario.cs`, `VIVORA_SERVICE/src/Domain/Clinical/ExamRequest.cs`, `VIVORA_SERVICE/src/Infrastructure/Clinical/Repositories/` e `VIVORA_CLIENT/src/app/features/clinica/` — descreve o código **implementado**, não o planejado.

> O profissional pede exames a um paciente que atende, a qualquer momento do acompanhamento: escreve os exames em texto livre e, se quiser, as instruções de preparo. O pedido entra no prontuário único do paciente, identificado pelo autor e pela data, intercalado em ordem cronológica com os registros de atendimento — e todos os profissionais com vínculo o veem, podendo dar continuidade. Só o autor edita o próprio pedido. Sem vínculo, sem acesso.

```mermaid
sequenceDiagram
    actor PR as "Profissional"
    participant SPA as "SPA (Prontuário e pedido)"
    participant API as "API Clinical"
    participant SCH as "Scheduling (vínculo)"
    participant DB as "PostgreSQL"

    PR->>SPA: "no prontuário, escolhe Novo pedido de exames"
    PR->>SPA: "escreve exames e, se quiser, instruções"
    SPA->>API: "POST /api/profissionais/prontuario/{pacienteId}/pedidos-exames"
    API->>SCH: "o profissional tem vínculo com o paciente?"
    alt "tem vínculo"
        API->>DB: "grava o pedido com autor e data"
        API-->>SPA: "201 pedido criado"
        SPA->>API: "GET /api/profissionais/prontuario/{pacienteId}"
        API->>DB: "registros e pedidos do paciente em ordem cronológica"
        API-->>SPA: "itens intercalados, cada um com autor e data"
    else "sem vínculo ou paciente inexistente"
        API-->>SPA: "404 prontuario-nao-encontrado"
    end
```

## Regras que o fluxo aplica

- **Vínculo autoriza, autor pelo token** (critérios 1 e 3, R04): pedir exames exige vínculo de atendimento com o paciente; o autor vem sempre do `sub`, nunca do corpo, e o paciente vem do caminho. Sem vínculo — ou paciente inexistente — o mesmo `404 prontuario-nao-encontrado` da leitura do prontuário, sem confirmar que o paciente existe.
- **A qualquer momento do vínculo**: o pedido não depende de uma consulta realizada (pendência P3 respondida).
- **Vínculo opcional ao atendimento** (HU-015): ao **criar** o pedido, o profissional pode indicar uma consulta **realizada** do próprio par (`consultaId`). Consulta inexistente ou de outro par responde `404 consulta-nao-encontrada`; consulta ainda não realizada, `409 consulta-nao-realizada`. O vínculo fica gravado em `exam_requests.appointment_id` e não muda na edição. É ele que faz o pedido aparecer no detalhe daquele atendimento para o paciente — ver [historico-e-prontuario-do-paciente.md](historico-e-prontuario-do-paciente.md).
- **Texto livre com limites**: exames são obrigatórios, com até 2.000 caracteres; instruções são opcionais, com até 4.000. Os dois textos são aparados; instruções em branco ficam ausentes. O banco recusa exames em branco (`ck_exam_requests_exams_not_blank`).
- **Só o autor edita** (sem cancelamento): o autor substitui exames e instruções no lugar — só a versão atual existe. A leitura avulsa do pedido é exclusiva do autor; para os demais, pedido de outro autor, de outro paciente ou inexistente devolve o mesmo `404 pedido-exames-nao-encontrado`.
- **No prontuário, ao lado dos registros** (critérios 2 e 4): a leitura do prontuário reúne registros de atendimento e pedidos de exames de todos os autores numa única sequência cronológica crescente (pela data de criação, desempate pelo identificador), paginada no banco (padrão 10, máximo 100). Todo profissional com vínculo vê os pedidos de todos os autores.
- **Contagem da lista de pacientes**: o total de cada paciente em "Pacientes" soma registros e pedidos de exames do prontuário — ver [historico-clinico-do-paciente.md](historico-clinico-do-paciente.md).
- **Dado de saúde**: exames e instruções nunca entram em log, trace ou métrica (Premissa VI).

## Contrato (espelha `PedidoExamesEndpoints.cs` e `ClinicalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `POST /api/profissionais/prontuario/{pacienteId}/pedidos-exames` | papel profissional (vínculo) | `201 {id, pacienteId, autorId, exames, instrucoes, criadoEm, atualizadoEm, consultaId}` | `401`/`403` do transporte · `400 validacao-de-campo` (exames, instrucoes) · `404 prontuario-nao-encontrado` · `404 consulta-nao-encontrada` · `409 consulta-nao-realizada` |
| `GET /api/profissionais/prontuario/{pacienteId}/pedidos-exames/{pedidoId}` | papel profissional (autor) | `200 {id, pacienteId, autorId, exames, instrucoes, criadoEm, atualizadoEm, consultaId}` | `401`/`403` do transporte · `404 pedido-exames-nao-encontrado` |
| `PUT /api/profissionais/prontuario/{pacienteId}/pedidos-exames/{pedidoId}` | papel profissional (autor) | `200 {id, pacienteId, autorId, exames, instrucoes, criadoEm, atualizadoEm, consultaId}` | `401`/`403` do transporte · `400 validacao-de-campo` (exames, instrucoes) · `404 pedido-exames-nao-encontrado` |
| `GET /api/profissionais/prontuario/{pacienteId}?pagina=&tamanhoPagina=` | papel profissional (vínculo) | `200 {pacienteId, pacienteNome, itens[{tipo, id, autorId, autorNome, consultaId, consultaInicio, consultaFim, conteudo, exames, instrucoes, criadoEm, atualizadoEm}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` · `404 prontuario-nao-encontrado` |

O corpo de salvar é `{exames, instrucoes, consultaId}`, com `consultaId` opcional e considerado só na criação (a edição ignora o campo). Na leitura do prontuário, `tipo` é `registro` ou `pedido-exames`: o registro traz `consultaId`, `consultaInicio`, `consultaFim` e `conteudo` (com `exames` e `instrucoes` nulos); o pedido traz `exames` e `instrucoes` (com `conteudo` nulo) e, quando vinculado a um atendimento, os campos da consulta preenchidos — nulos no pedido avulso. Visitante recebe `401`; paciente ou administrador recebem `403` pela política do papel.

## Telas

- **Prontuário do paciente** (`/minha-conta/prontuario/:pacienteId`): abaixo do título, a ação "Novo pedido de exames". A seção "Registros e pedidos de exames" intercala os dois tipos em ordem cronológica; o pedido aparece com o autor, "Pedido de exames de <data>", os exames e, quando houver, o bloco "Instruções", marcado na linha do tempo por um marco vazado (o registro mantém o marco cheio). "Editar pedido" aparece somente nos próprios. O pedido vinculado mostra "Pedido no atendimento de <data>". No registro próprio e em cada consulta realizada ainda sem registro, a ação "Pedir exames" abre o novo pedido já vinculado àquele atendimento. A busca "Buscar no prontuário" filtra os itens já carregados por autor, registro, exames ou instruções.
- **Pedido de exames** (`/minha-conta/prontuario/:pacienteId/pedidos-exames/novo` e `/:pedidoId`): título "Novo pedido de exames" ou "Editar pedido de exames"; aberto a partir de um atendimento, mostra "Este pedido fica vinculado ao atendimento de <data>" com a opção "Desvincular do atendimento" antes de salvar, e na edição de um pedido vinculado, "Este pedido está vinculado a um atendimento."; uma folha com "Exames pedidos" e "Instruções ao paciente (opcional)", cada campo com contador do limite; "Salvar pedido" volta ao prontuário. Exames em branco são recusados antes do envio; erro de campo do servidor marca o campo; sem vínculo, o aviso do servidor aparece sem perder o texto; pedido de outro autor mostra o aviso com "Voltar para o prontuário", sem formulário; falha de rede ao abrir oferece "Tentar novamente" e ao salvar mantém o texto com o aviso. Conta que não é de profissional vê o aviso da área, sem nenhuma chamada.

**Fora desta entrega:** catálogo de exames, resultado de exame, ação do paciente sobre o pedido, impressão ou exportação, cancelamento do pedido e troca do vínculo de atendimento depois de criado. A visão do próprio paciente sobre o prontuário está em [historico-e-prontuario-do-paciente.md](historico-e-prontuario-do-paciente.md).

**Fluxos irmãos:** [registro-de-atendimento.md](registro-de-atendimento.md) · [historico-clinico-do-paciente.md](historico-clinico-do-paciente.md) · [historico-e-prontuario-do-paciente.md](historico-e-prontuario-do-paciente.md)

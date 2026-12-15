# Fluxo — Registro de atendimento (HU-012)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Clinical/Endpoints/ClinicalEndpoints.cs`, `VIVORA_SERVICE/src/Application/Clinical/UseCases/`, `VIVORA_SERVICE/src/Domain/Clinical/ClinicalNote.cs`, `VIVORA_SERVICE/src/Infrastructure/Clinical/` e `VIVORA_SERVICE/src/Infrastructure/Persistence/Configurations/ClinicalNoteConfiguration.cs`, `VIVORA_CLIENT/src/app/features/clinica/` e os testes de integração — descreve o código **implementado**, não o planejado.

> O profissional escreve o que foi avaliado, combinado e conduzido sobre uma consulta **marcada como realizada**: um registro por consulta, em texto livre, editável só pelo autor, que passa a fazer parte do prontuário único do paciente — visível a todo profissional com vínculo de atendimento com aquele paciente. Sem consulta realizada, sem registro; sem vínculo, sem acesso.

```mermaid
sequenceDiagram
    actor PR as "Profissional"
    participant SPA as "SPA (Registro e prontuário)"
    participant API as "API Clinical"
    participant SCH as "Scheduling (contrato)"
    participant DB as "PostgreSQL"

    PR->>SPA: "abre o registro da consulta"
    SPA->>API: "GET /api/profissionais/minha-agenda/{consultaId}/registro"
    API->>SCH: "consulta é do profissional e já foi realizada?"
    API->>SCH: "existe vínculo com o paciente?"
    alt "registro existe"
        API-->>SPA: "200 com o conteúdo atual, modo edição"
    else "realizada ainda sem registro"
        API-->>SPA: "404 registro-nao-encontrado, modo criação"
    else "não realizada, de outro profissional ou sem vínculo"
        API-->>SPA: "409 tipado ou 404 único, sem formulário"
    end
    PR->>SPA: "escreve o atendimento e salva"
    SPA->>API: "POST (criar) ou PUT (editar) com o conteúdo"
    API->>DB: "grava no prontuário do paciente"
    DB-->>API: "registro vigente"
    API-->>SPA: "201 ou 200 com autor, paciente e consulta"
    SPA->>PR: "navega ao prontuário do paciente"
    PR->>SPA: "abre o prontuário do paciente"
    SPA->>API: "GET /api/profissionais/prontuario/{pacienteId}"
    API->>SCH: "o profissional tem vínculo com o paciente?"
    API-->>SPA: "registros cronológicos com autor e consulta"
    SPA->>API: "GET .../consultas-realizadas"
    API-->>SPA: "realizadas suas ainda sem registro"
```

## Regras que o fluxo aplica

- **Um registro por consulta realizada** (critério 1): o registro nasce vinculado à consulta e ao paciente, em texto livre único — o que foi avaliado, combinado e conduzido — aparado, obrigatório e com no máximo 10.000 caracteres. A unicidade é do banco (`ux_clinical_notes_appointment`) e o conteúdo em branco é recusado também por CHECK nomeado; o segundo registro sobre a mesma consulta devolve `409 registro-ja-existe` — o caminho dela é editar.
- **Só depois da realização** (critério 2): consulta agendada ou cancelada devolve `409 consulta-nao-realizada` ao abrir, criar ou editar. O gatilho é a marcação de realizada da agenda (HU-009), nunca o relógio — consulta futura marcada como realizada já pode ser registrada.
- **Edição do autor, versão atual somente** (critério 3): só quem registrou edita, e o conteúdo novo substitui o anterior no lugar — os profissionais com vínculo passam a ver a versão mais recente já na leitura seguinte. Não há histórico de versões nesta entrega.
- **Vínculo autoriza, dono pelo token** (critério 4): criar, abrir e editar exigem que a consulta seja do profissional da sessão, que ela esteja realizada e que exista vínculo de atendimento com o paciente — o profissional vem sempre do `sub`, nunca de um id do corpo. Consulta inexistente, de outro profissional ou sem vínculo devolve o mesmo `404 consulta-nao-encontrada`, sem revelar existência nem titular. Ler o prontuário sem vínculo (ou de paciente inexistente) devolve o mesmo `404 prontuario-nao-encontrado` (R04) — e o vínculo, permanente (R03), sobrevive ao cancelamento de qualquer consulta.
- **Prontuário identificado, em ordem cronológica** (critério 5): a leitura do prontuário agrega os registros do paciente de todos os autores em ordem cronológica crescente (padrão 10, máximo 100, metadados de navegação), cada um identificado pelo autor (nome) e pela consulta de origem (intervalo). Prontuário não é tabela: é esta leitura sobre os registros. A lista dos pacientes do profissional, que leva a este prontuário, está em [historico-clinico-do-paciente.md](historico-clinico-do-paciente.md) (HU-013), e a visão do paciente é da HU-015.
- **A realizada passada se alcança pelo prontuário**: como a agenda lista só futuras, a tela do prontuário lista também as consultas realizadas do próprio profissional com aquele paciente ainda sem registro, com a ação de registrar — nenhuma consulta realizada fica sem caminho para o registro.
- **Conteúdo clínico nunca vai para log**: nenhum erro, log ou mensagem carrega o texto do registro; os erros tipados falam apenas da regra.

## Contrato (espelha `ClinicalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/minha-agenda/{consultaId}/registro` | papel profissional (dono) | `200 {id, consultaId, pacienteId, profissionalId, conteudo, criadoEm, atualizadoEm}` | `401`/`403` do transporte · `404 consulta-nao-encontrada` · `404 registro-nao-encontrado` · `409 consulta-nao-realizada` |
| `POST /api/profissionais/minha-agenda/{consultaId}/registro` | papel profissional (dono) | `201 {id, consultaId, pacienteId, profissionalId, conteudo, criadoEm, atualizadoEm}` | `401`/`403` do transporte · `400 validacao-de-campo` (conteúdo) · `404 consulta-nao-encontrada` · `409 consulta-nao-realizada` · `409 registro-ja-existe` |
| `PUT /api/profissionais/minha-agenda/{consultaId}/registro` | papel profissional (autor) | `200 {id, consultaId, pacienteId, profissionalId, conteudo, criadoEm, atualizadoEm}` | `401`/`403` do transporte · `400 validacao-de-campo` (conteúdo) · `404 consulta-nao-encontrada` · `404 registro-nao-encontrado` · `409 consulta-nao-realizada` |
| `GET /api/profissionais/prontuario/{pacienteId}?pagina=&tamanhoPagina=` | papel profissional (vínculo) | `200 {pacienteId, pacienteNome, itens[{tipo, id, autorId, autorNome, consultaId, consultaInicio, consultaFim, conteudo, exames, instrucoes, criadoEm, atualizadoEm}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` — desde a HU-014 os itens intercalam registros (`tipo` `registro`) e pedidos de exames (`tipo` `pedido-exames`), ver [pedido-de-exames.md](pedido-de-exames.md) | `401`/`403` do transporte · `400 paginacao-invalida` · `404 prontuario-nao-encontrado` |
| `GET /api/profissionais/prontuario/{pacienteId}/consultas-realizadas?pagina=&tamanhoPagina=` | papel profissional (vínculo) | `200 {itens[{id, inicio, fim}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` · `404 prontuario-nao-encontrado` |

Todos os caminhos exigem o papel profissional: visitante recebe `401` e paciente ou administrador recebem `403` pela política do papel. O corpo de salvar é somente `{conteudo}` — autor e consulta nunca viajam no corpo.

## Telas

- **Registro do atendimento** (`/minha-conta/agenda/:consultaId/registro`, autenticada): abrir sem registro nasce vazio no modo de criação; com registro abre preenchido para editar. O campo nomeia o conteúdo ("O que foi avaliado, combinado e conduzido"), com contador de caracteres até o teto e erro de campo junto ao texto; salvar ("Salvar registro") grava e navega ao prontuário do paciente. Consulta não realizada volta como alerta com o detalhe do servidor e sem formulário; falha de rede na carga oferece nova tentativa e, ao salvar, mantém o texto para tentar de novo. Conta que não é de profissional vê o aviso da área, sem nenhuma chamada do registro.
- **Prontuário do paciente** (`/minha-conta/prontuario/:pacienteId`, autenticada): título com o nome do paciente e os registros em ordem cronológica — autor, consulta de origem e conteúdo vigente — com "Editar registro" somente nos próprios. Abaixo, "Consultas realizadas sem registro" lista as realizadas suas ainda sem registro, cada uma com "Registrar atendimento". Ambas as listas paginam com "mostrar mais" anexando a próxima página, cada uma com erro e nova tentativa próprios. Sem vínculo, o aviso da área substitui as listas. Conta que não é de profissional vê o aviso da área, sem nenhuma chamada do prontuário.
- **Minha agenda** (`/minha-conta/agenda`, autenticada): a linha realizada oferece "Registro do atendimento" e toda linha oferece "Prontuário" do paciente — ver [agenda-do-profissional.md](agenda-do-profissional.md).

**Fora desta entrega:** pedidos de exames no prontuário (entregues na HU-014 — ver [pedido-de-exames.md](pedido-de-exames.md)), a lista de pacientes (entregue na HU-013 — ver [historico-clinico-do-paciente.md](historico-clinico-do-paciente.md)), a visão do próprio paciente sobre seu prontuário (HU-015), histórico de versões do registro e exclusão. A auditoria de quem acessou o prontuário permanece pendência registrada de produto (P5 do modelo de dados) — nenhum acesso clínico é registrado em log nesta entrega.

**Fluxos irmãos:** [agenda-do-profissional.md](agenda-do-profissional.md) · [agendar-consulta.md](agendar-consulta.md) · [comunicacoes-de-agendamento.md](comunicacoes-de-agendamento.md)

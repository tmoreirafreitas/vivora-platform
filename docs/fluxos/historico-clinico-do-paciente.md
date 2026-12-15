# Fluxo — Histórico clínico do paciente (HU-013)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Clinical/Endpoints/ClinicalEndpoints.cs`, `VIVORA_SERVICE/src/Application/Clinical/UseCases/ListarMeusPacientes.cs` e `ListarProntuario.cs`, `VIVORA_SERVICE/src/Infrastructure/Clinical/Repositories/ClinicalNoteRepository.cs`, `VIVORA_CLIENT/src/app/features/clinica/` e os testes de integração do prontuário — descreve o código **implementado**, não o planejado.

> O profissional chega ao histórico clínico pelos **pacientes que atende**: a lista mostra apenas quem tem vínculo de atendimento com ele, e cada paciente abre o prontuário único — os registros de todos os profissionais que o atendem, em ordem cronológica, cada um identificado pelo autor. O vínculo nasce no agendamento e não se perde com o cancelamento: quem já atendeu não perde o contexto. Sem vínculo, sem acesso.

```mermaid
sequenceDiagram
    actor PR as "Profissional"
    participant SPA as "SPA (Pacientes e prontuário)"
    participant API as "API Clinical"
    participant SCH as "Scheduling (vínculo)"
    participant DB as "PostgreSQL"

    PR->>SPA: "abre Pacientes"
    SPA->>API: "GET /api/profissionais/meus-pacientes"
    API->>DB: "pacientes com vínculo do profissional da sessão"
    DB-->>API: "nome, consulta mais recente do par e total de registros"
    API-->>SPA: "página ordenada da consulta mais recente à mais antiga"
    PR->>SPA: "digita parte do nome"
    SPA->>API: "GET /api/profissionais/meus-pacientes?nome="
    API-->>SPA: "só os vinculados cujo nome contém o trecho"
    PR->>SPA: "abre um paciente"
    SPA->>API: "GET /api/profissionais/prontuario/{pacienteId}"
    API->>SCH: "o profissional tem vínculo com o paciente?"
    alt "tem vínculo, inclusive após cancelamento"
        API-->>SPA: "registros de todos os autores em ordem cronológica"
    else "sem vínculo ou paciente inexistente"
        API-->>SPA: "404 prontuario-nao-encontrado"
    end
```

## Regras que o fluxo aplica

- **Só quem o profissional atende** (critério 4): a lista parte do vínculo de atendimento do profissional da sessão — o profissional vem sempre do `sub`, nunca de parâmetro. Não existe busca na base inteira de pacientes: o filtro por nome age apenas sobre os vinculados.
- **Vínculo permanente** (critério 2, R03): o vínculo nasce no primeiro agendamento e sobrevive ao cancelamento de qualquer consulta. Paciente cuja única consulta foi cancelada continua na lista, e o prontuário dele continua acessível.
- **Histórico completo, identificado e cronológico** (critério 1): o prontuário reúne os registros de todos os profissionais com vínculo, em ordem cronológica crescente, cada um com o autor e a consulta de origem — a leitura é a mesma do registro de atendimento, ver [registro-de-atendimento.md](registro-de-atendimento.md).
- **Sem vínculo, acesso negado** (critério 3, R04): prontuário de paciente sem vínculo — ou inexistente — devolve o mesmo `404 prontuario-nao-encontrado`, sem confirmar que o paciente existe.
- **Ordem da lista**: da consulta mais recente do par à mais antiga, qualquer que seja a situação dela (agendada, realizada ou cancelada); desempate estável pelo identificador do paciente. Consultas marcadas para o futuro aparecem primeiro.
- **Filtro por nome**: trecho do nome, sem distinção de acento nem de maiúsculas, com até 100 caracteres; o texto é aparado e caracteres curinga digitados são tratados como texto comum.
- **Paginação na origem** (Premissa V): padrão 10, máximo 100, com metadados de navegação; fora da faixa devolve `400 paginacao-invalida`.
- **Sem conteúdo clínico na lista**: a lista expõe apenas nome, data da consulta mais recente e a quantidade de registros — o conteúdo fica no prontuário. Nenhum conteúdo clínico vai para log.

## Contrato (espelha `ClinicalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/profissionais/meus-pacientes?nome=&pagina=&tamanhoPagina=` | papel profissional (dono pelo token) | `200 {itens[{pacienteId, pacienteNome, consultaMaisRecenteInicio, totalRegistros}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` · `400 filtro-nome-invalido` (nome acima de 100 caracteres) |
| `GET /api/profissionais/prontuario/{pacienteId}?pagina=&tamanhoPagina=` | papel profissional (vínculo) | ver [registro-de-atendimento.md](registro-de-atendimento.md) | `401`/`403` do transporte · `400 paginacao-invalida` · `404 prontuario-nao-encontrado` |

Visitante recebe `401`; paciente ou administrador recebem `403` pela política do papel. `consultaMaisRecenteInicio` é o início em UTC da consulta mais recente do par; `totalRegistros` de cada item conta os itens do prontuário do paciente — registros de atendimento e, desde a HU-014, pedidos de exames —, de todos os autores.

## Telas

- **Pacientes** (`/minha-conta/pacientes`, item "Pacientes" do grupo Atendimento na navegação do profissional): busca "Buscar paciente pelo nome" feita pelo servidor após uma breve pausa na digitação; total de pacientes encontrados; lista em superfície única, cada linha com o nome (que abre o prontuário), "Próxima consulta em …" ou "Última consulta em …" e a quantidade de registros no prontuário. Quando há consultas futuras e passadas na lista, uma linha "Hoje" separa quem tem consulta marcada de quem já foi atendido. "Mostrar mais pacientes" anexa a próxima página. Sem pacientes, a tela explica que eles aparecem a partir do primeiro agendamento e oferece "Ver a agenda"; busca sem resultado oferece "Limpar busca"; falha de rede mostra alerta com "Tentar novamente". Conta que não é de profissional vê o aviso da área, sem nenhuma chamada.
- **Prontuário do paciente** (`/minha-conta/prontuario/:pacienteId`): ver [registro-de-atendimento.md](registro-de-atendimento.md).

**Fora desta entrega:** a visão do próprio paciente (HU-015) e a auditoria de acesso ao prontuário (pendência P5 do modelo de dados). A retenção do vínculo e do prontuário quando o paciente encerra a conta segue como pendência P6.

**Fluxos irmãos:** [registro-de-atendimento.md](registro-de-atendimento.md) · [pedido-de-exames.md](pedido-de-exames.md) · [agendar-consulta.md](agendar-consulta.md) · [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md)

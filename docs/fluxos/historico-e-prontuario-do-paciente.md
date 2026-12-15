# Fluxo — Histórico de consultas e prontuário do paciente (HU-015)

**Atualizado:** 2026-12-11 · **Fonte da verdade:** `VIVORA_SERVICE/src/Api/Scheduling/Endpoints/SchedulingEndpoints.cs` e `VIVORA_SERVICE/src/Application/Scheduling/UseCases/ListarMeuHistorico.cs`, `VIVORA_SERVICE/src/Api/Clinical/Endpoints/ClinicalEndpoints.cs` e `VIVORA_SERVICE/src/Application/Clinical/UseCases/ListarMeuProntuario.cs`, `VIVORA_SERVICE/src/Infrastructure/Scheduling/Repositories/AppointmentRepository.cs` e `VIVORA_SERVICE/src/Infrastructure/Clinical/Repositories/ClinicalNoteRepository.cs`, `VIVORA_CLIENT/src/app/features/agendamento/meu-historico/` e `VIVORA_CLIENT/src/app/features/clinica/` — descreve o código **implementado**, não o planejado.

> O paciente acompanha a própria saúde em dois lugares: o **histórico de consultas** — agendadas, realizadas e canceladas, da mais recente à mais antiga, com data, horário e profissional — e o **meu prontuário** — os registros de atendimento e os pedidos de exames de todos os profissionais que o atendem, com autor e data, exatamente como foram escritos. Numa consulta realizada, o paciente abre o que foi registrado naquele atendimento. É o acesso do titular aos próprios dados (LGPD): a conta vem sempre da sessão, e ninguém além do titular — e dos profissionais com vínculo, por outro caminho — lê esses dados.

```mermaid
sequenceDiagram
    actor PA as "Paciente"
    participant SPA as "SPA (Histórico e Meu prontuário)"
    participant SCH as "API Scheduling"
    participant CLN as "API Clinical"
    participant DB as "PostgreSQL"

    PA->>SPA: "abre Histórico de consultas"
    SPA->>SCH: "GET /api/pacientes/meu-historico?situacao&pagina&tamanhoPagina"
    SCH->>DB: "consultas do titular, início decrescente"
    SCH-->>SPA: "200 página com profissional, início, fim e situação"
    PA->>SPA: "numa realizada, Ver o que foi registrado"
    SPA->>CLN: "GET /api/pacientes/meu-prontuario?consultaId&pagina&tamanhoPagina"
    alt "consulta do titular"
        CLN->>DB: "registro e pedidos vinculados àquela consulta"
        CLN-->>SPA: "200 itens com autor e data"
    else "consulta de outra pessoa ou inexistente"
        CLN-->>SPA: "404 consulta-nao-encontrada"
    end
    PA->>SPA: "abre Meu prontuário"
    SPA->>CLN: "GET /api/pacientes/meu-prontuario?pagina&tamanhoPagina"
    CLN->>DB: "registros e pedidos do titular, mais recentes primeiro"
    CLN-->>SPA: "200 itens intercalados, cada um com autor e data"
```

## Regras que o fluxo aplica

- **Titular pela sessão** (critérios 1, 2 e 3; SEG-Z07): as duas rotas exigem o papel de paciente e tomam o titular do `sub` do token — não há identificador de paciente no caminho nem no corpo, então não existe como pedir os dados de outra pessoa. Profissional e administrador recebem `403` pela política do papel; visitante, `401`. O profissional continua lendo o prontuário pelo vínculo de atendimento ([historico-clinico-do-paciente.md](historico-clinico-do-paciente.md)).
- **Histórico completo** (critério 1): todas as situações — `scheduled`, `completed` e `cancelled` —, futuras e passadas, ordenadas pelo início decrescente (desempate pelo identificador), paginadas no banco (padrão 10, máximo 100). O filtro `situacao` é aplicado no servidor; valor fora das três situações devolve `400 situacao-invalida`. A consulta remarcada aparece no horário efetivo, sem linha da tentativa anterior.
- **"Minhas consultas" não muda**: continua mostrando só as próximas consultas, com as ações de cancelar e remarcar (HU-010). O histórico é leitura.
- **Prontuário do titular** (critério 2): a mesma leitura agregada que o profissional vê (registros de atendimento e pedidos de exames de todos os autores), porém do mais recente ao mais antigo; o prontuário do profissional segue em ordem crescente. Nada é copiado para uma estrutura do paciente — é a mesma fonte, recortada pelo titular.
- **O que foi registrado num atendimento** (critério 4): com `consultaId`, a leitura devolve só o registro daquela consulta e os pedidos de exames vinculados a ela. Consulta que não é do titular — ou inexistente — responde o mesmo `404 consulta-nao-encontrada`, sem confirmar que existe.
- **Pedido vinculado ao atendimento**: o profissional pode criar o pedido de exames a partir de uma consulta realizada do par; é esse vínculo que faz o pedido aparecer no detalhe do atendimento — ver [pedido-de-exames.md](pedido-de-exames.md).
- **Sem edição pelo paciente**: o paciente lê; correção de dados, exportação e cancelamento ou remarcação a partir do histórico ficam fora desta entrega.
- **Dado de saúde**: conteúdo de registros e pedidos nunca entra em log, trace ou métrica (Premissa VI).

## Contrato (espelha `SchedulingEndpoints.cs` e `ClinicalEndpoints.cs`)

Erros em **ProblemDetails RFC 9457** (`application/problem+json`): `type` = código estável, `title` = classe do erro, `detail` = mensagem pt-BR, `errors[]` = `{code, message, field}`.

| Método / caminho | Protegido | Sucesso | Erros prováveis (`type`) |
|---|---|---|---|
| `GET /api/pacientes/meu-historico?situacao=&pagina=&tamanhoPagina=` | papel paciente (titular) | `200 {itens[{id, profissionalId, profissionalNome, inicio, fim, status}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` · `400 situacao-invalida` |
| `GET /api/pacientes/meu-prontuario?consultaId=&pagina=&tamanhoPagina=` | papel paciente (titular) | `200 {pacienteId, pacienteNome, itens[{tipo, id, autorId, autorNome, consultaId, consultaInicio, consultaFim, conteudo, exames, instrucoes, criadoEm, atualizadoEm}], pagina, tamanhoPagina, totalRegistros, totalPaginas, temProximaPagina, temPaginaAnterior}` | `401`/`403` do transporte · `400 paginacao-invalida` · `404 consulta-nao-encontrada` |

`situacao` e `consultaId` são opcionais. No prontuário, `tipo` é `registro` ou `pedido-exames`; o pedido vinculado a um atendimento traz `consultaId`, `consultaInicio` e `consultaFim` preenchidos, e o pedido avulso os traz nulos.

## Telas

A navegação do paciente ganhou duas abas: **Histórico** e **Prontuário**. Com sete destinos, no celular e em telas médias só a aba ativa mostra o rótulo — as demais mostram o ícone, com o nome completo como nome acessível e dica; em tela larga todas mostram o rótulo curto.

- **Histórico de consultas** (`/minha-conta/historico`): bilhetes com o dia, o profissional, a faixa de horário e a situação (Agendada, Realizada ou Cancelada); o ano aparece no canhoto quando não é o corrente. Uma linha "Hoje, <dia por extenso>" separa as próximas consultas das anteriores. O filtro Todas · Agendadas · Realizadas · Canceladas busca no servidor; filtro sem resultado avisa ("Nenhuma consulta cancelada por aqui."). Na consulta realizada, "Ver o que foi registrado" abre no próprio bilhete o registro e os pedidos daquele atendimento, ou avisa que nada foi registrado. "Mostrar consultas anteriores" carrega a página seguinte. Sem consultas, a tela convida a buscar profissionais.
- **Meu prontuário** (`/minha-conta/prontuario`): as entradas agrupadas por mês ("Dezembro de 2026"), numa linha do tempo com marco cheio para o registro do atendimento e anel para o pedido de exames. Cada entrada mostra o autor, a consulta de origem ou a data do pedido, o texto como foi escrito, o bloco "Como se preparar" quando o pedido tem instruções, "Pedido no atendimento de <data>" quando o pedido é vinculado e "Atualizado em <data>" quando o autor editou depois. "Mostrar registros anteriores" carrega a página seguinte; prontuário vazio explica quando as entradas aparecem.
- Nas duas telas, falha de rede oferece "Tentar novamente", e conta que não é de paciente vê o aviso da área, sem nenhuma chamada.

**Fora desta entrega:** edição pelo paciente, solicitação de correção de dados (LGPD), exportação, e cancelar ou remarcar a partir do histórico.

**Fluxos irmãos:** [agendar-consulta.md](agendar-consulta.md) · [cancelar-ou-remarcar-consulta.md](cancelar-ou-remarcar-consulta.md) · [registro-de-atendimento.md](registro-de-atendimento.md) · [pedido-de-exames.md](pedido-de-exames.md)

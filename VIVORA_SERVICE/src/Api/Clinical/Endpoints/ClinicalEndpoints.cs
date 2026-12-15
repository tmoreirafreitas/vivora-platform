using FluentValidation;
using Vivora.Api.Clinical.Requests;
using Vivora.Api.Clinical.Responses;
using Vivora.Api.Errors;
using Vivora.Application.Clinical.Commands;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.UseCases;
using Vivora.Application.Identity.Errors;
using Vivora.Domain.Kernel;

namespace Vivora.Api.Clinical.Endpoints;

/// <summary>
/// Endpoints do registro de atendimento (HU-012) e do prontuário do titular (HU-015): finos
/// pela regra R5 do ADR-0001 — a borda valida o formato, extrai o dono do sub do JWT (nunca do
/// corpo) e delega a regra ao caso de uso de Clinical. Só o papel profissional entra nas rotas
/// do profissional e só o paciente na rota do próprio prontuário — visitante recebe 401 e
/// outro papel, 403 — negar por padrão. O conteúdo clínico nunca é registrado em log.
/// </summary>
public static class ClinicalEndpoints
{
    public const string RegistroAtendimentoPath = "/api/profissionais/minha-agenda/{consultaId:guid}/registro";

    public const string ProntuarioPath = "/api/profissionais/prontuario/{pacienteId:guid}";

    public const string ConsultasRealizadasSemRegistroPath =
        "/api/profissionais/prontuario/{pacienteId:guid}/consultas-realizadas";

    public const string MeusPacientesPath = "/api/profissionais/meus-pacientes";

    /// <summary>Prontuário do paciente autenticado, lido pelo próprio titular (HU-015).</summary>
    public const string MeuProntuarioPath = "/api/pacientes/meu-prontuario";

    /// <summary>Nome da política do papel paciente (espelha Scheduling).</summary>
    public const string PacientePolicyName = "papel-paciente";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    /// <summary>Nome da política do papel profissional (espelha Scheduling e Profiles).</summary>
    public const string ProfissionalPolicyName = "papel-profissional";

    public static void MapClinicalEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // HU-012 AC1: registrar o atendimento da consulta realizada — só o dono, pelo sub.
        endpoints.MapPost(RegistroAtendimentoPath, CriarRegistroAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-012 AC3/AC4: abrir o registro da consulta realizada — só o dono, pelo sub.
        endpoints.MapGet(RegistroAtendimentoPath, ObterRegistroAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-012 AC3: editar o conteúdo do próprio registro — só o autor, pelo sub.
        endpoints.MapPut(RegistroAtendimentoPath, EditarRegistroAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-012 AC5: prontuário do paciente para quem tem vínculo — só o profissional.
        endpoints.MapGet(ProntuarioPath, ListarProntuarioAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-012: realizadas próprias ainda sem registro, para registrar depois — só o dono.
        endpoints.MapGet(ConsultasRealizadasSemRegistroPath, ListarConsultasRealizadasSemRegistroAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-013 AC4: pacientes com vínculo de atendimento — só os do profissional do sub.
        endpoints.MapGet(MeusPacientesPath, ListarMeusPacientesAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-015 AC2/AC3/AC4: o próprio prontuário do paciente — só papel paciente, pelo sub.
        endpoints.MapGet(MeuProntuarioPath, ListarMeuProntuarioAsync)
            .RequireAuthorization(PacientePolicyName);
    }

    private static async Task<IResult> ListarMeusPacientesAsync(
        string? nome,
        int? pagina,
        int? tamanhoPagina,
        ListarMeusPacientes listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            professionalId,
            nome,
            pagina ?? 1,
            tamanhoPagina ?? ListarMeusPacientes.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaPacientes = resultado.Value;
        return Results.Json(new PaginaPacientesVinculadosResponse(
            paginaPacientes.Select(paciente => new PacienteVinculadoResponse(
                paciente.PatientId, paciente.PatientName,
                paciente.LatestAppointmentStartsAt, paciente.NotesCount)).ToList(),
            paginaPacientes.PageNumber,
            paginaPacientes.PageSize,
            paginaPacientes.TotalCount,
            paginaPacientes.TotalPages,
            paginaPacientes.HasNextPage,
            paginaPacientes.HasPreviousPage));
    }

    private static async Task<IResult> CriarRegistroAsync(
        Guid consultaId,
        SalvarRegistroAtendimentoRequest pedido,
        IValidator<SalvarRegistroAtendimentoRequest> validator,
        CriarRegistroAtendimento criar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await criar.ExecuteAsync(
            new CriarRegistroAtendimentoCommand(professionalId, consultaId, pedido.Conteudo),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> ObterRegistroAsync(
        Guid consultaId,
        ObterRegistroAtendimento obter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await obter.ExecuteAsync(professionalId, consultaId, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> EditarRegistroAsync(
        Guid consultaId,
        SalvarRegistroAtendimentoRequest pedido,
        IValidator<SalvarRegistroAtendimentoRequest> validator,
        EditarRegistroAtendimento editar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await editar.ExecuteAsync(
            new EditarRegistroAtendimentoCommand(professionalId, consultaId, pedido.Conteudo),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> ListarProntuarioAsync(
        Guid pacienteId,
        int? pagina,
        int? tamanhoPagina,
        ListarProntuario listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            professionalId,
            pacienteId,
            pagina ?? 1,
            tamanhoPagina ?? ListarProntuario.DefaultPageSize,
            cancellationToken);

        return ResultProblemConverter.ToFailure(resultado) ?? Results.Json(ParaPaginaProntuario(resultado.Value));
    }

    private static async Task<IResult> ListarMeuProntuarioAsync(
        Guid? consultaId,
        int? pagina,
        int? tamanhoPagina,
        ListarMeuProntuario listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            patientId,
            consultaId,
            pagina ?? 1,
            tamanhoPagina ?? ListarMeuProntuario.DefaultPageSize,
            cancellationToken);

        return ResultProblemConverter.ToFailure(resultado) ?? Results.Json(ParaPaginaProntuario(resultado.Value));
    }

    // Profissional (HU-012/014) e titular (HU-015) respondem a mesma página do prontuário.
    private static PaginaProntuarioResponse ParaPaginaProntuario(ProntuarioResumo prontuario)
    {
        var paginaItens = prontuario.Items;
        return new PaginaProntuarioResponse(
            prontuario.PatientId,
            prontuario.PatientName,
            paginaItens.Select(ParaItemProntuarioResponse).ToList(),
            paginaItens.PageNumber,
            paginaItens.PageSize,
            paginaItens.TotalCount,
            paginaItens.TotalPages,
            paginaItens.HasNextPage,
            paginaItens.HasPreviousPage);
    }

    private static async Task<IResult> ListarConsultasRealizadasSemRegistroAsync(
        Guid pacienteId,
        int? pagina,
        int? tamanhoPagina,
        ListarConsultasRealizadasSemRegistro listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            professionalId,
            pacienteId,
            pagina ?? 1,
            tamanhoPagina ?? ListarConsultasRealizadasSemRegistro.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaConsultas = resultado.Value;
        return Results.Json(new PaginaConsultasRealizadasSemRegistroResponse(
            paginaConsultas.Select(consulta => new ConsultaRealizadaSemRegistroResponse(
                consulta.AppointmentId, consulta.StartsAt, consulta.EndsAt)).ToList(),
            paginaConsultas.PageNumber,
            paginaConsultas.PageSize,
            paginaConsultas.TotalCount,
            paginaConsultas.TotalPages,
            paginaConsultas.HasNextPage,
            paginaConsultas.HasPreviousPage));
    }

    private static ItemDoProntuarioResponse ParaItemProntuarioResponse(ItemDoProntuarioResumo item) => new(
        item.Kind == ProntuarioItemTipo.PedidoExames ? "pedido-exames" : "registro",
        item.Id, item.AuthorId, item.AuthorName,
        item.AppointmentId, item.AppointmentStartsAt, item.AppointmentEndsAt,
        item.Content, item.Exams, item.Instructions, item.CreatedAt, item.UpdatedAt);

    private static RegistroAtendimentoResponse ParaResponse(
        RegistroAtendimentoResumo registro) => new(
            registro.Id, registro.AppointmentId, registro.PatientId, registro.ProfessionalId,
            registro.Content, registro.CreatedAt, registro.UpdatedAt);

    internal static bool TryGetSubjectId(HttpContext httpContext, out Guid subjectId, out IResult? erro)
    {
        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out subjectId))
        {
            erro = ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);
            return false;
        }

        erro = null;
        return true;
    }
}

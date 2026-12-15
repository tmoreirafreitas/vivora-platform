using FluentValidation;
using Vivora.Api.Errors;
using Vivora.Application.Kernel;
using Vivora.Api.Scheduling.Requests;
using Vivora.Api.Scheduling.Responses;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Scheduling.Commands;
using Vivora.Application.Scheduling.Responses;
using Vivora.Application.Scheduling.UseCases;
using Vivora.Domain.Kernel;

namespace Vivora.Api.Scheduling.Endpoints;

/// <summary>
/// Endpoints de agendamento e agenda (HU-008/HU-009/HU-010): finos pela regra R5 do ADR-0001 —
/// a borda valida o formato, extrai o dono do sub do JWT (nunca do corpo) e delega a regra ao
/// caso de uso de Scheduling. Cada lado só no seu papel: paciente agenda, vê, cancela e
/// remarca as próprias consultas; profissional vê a própria agenda e encerra as suas
/// consultas — visitante recebe 401 e o outro papel, 403 — negar por padrão.
/// </summary>
public static class SchedulingEndpoints
{
    public const string AgendarConsultaPath = "/api/profissionais/{id:guid}/consultas";

    public const string MinhasConsultasPath = "/api/pacientes/minhas-consultas";

    /// <summary>Histórico de consultas do paciente autenticado (HU-015).</summary>
    public const string MeuHistoricoPath = "/api/pacientes/meu-historico";

    public const string MinhaAgendaPath = "/api/profissionais/minha-agenda";

    public const string CancelarConsultaPath = "/api/profissionais/minha-agenda/{consultaId:guid}/cancelar";

    public const string MarcarRealizadaPath = "/api/profissionais/minha-agenda/{consultaId:guid}/marcar-realizada";

    public const string CancelarMinhaConsultaPath = "/api/pacientes/minhas-consultas/{consultaId:guid}/cancelar";

    public const string RemarcarMinhaConsultaPath = "/api/pacientes/minhas-consultas/{consultaId:guid}/remarcar";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    /// <summary>Nome da política do papel paciente (espelha papel-profissional e papel-admin).</summary>
    public const string PacientePolicyName = "papel-paciente";

    /// <summary>Nome da política do papel profissional (espelha papel-paciente e papel-admin).</summary>
    public const string ProfissionalPolicyName = "papel-profissional";

    public static void MapSchedulingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // HU-008 AC1: confirmar o horário livre — só papel paciente; o dono é o sub.
        endpoints.MapPost(AgendarConsultaPath, AgendarConsultaAsync)
            .RequireAuthorization(PacientePolicyName);

        // HU-008 AC5: próximas consultas do próprio paciente — só papel paciente.
        endpoints.MapGet(MinhasConsultasPath, ListarMinhasConsultasAsync)
            .RequireAuthorization(PacientePolicyName);

        // HU-015 AC1/AC3: histórico completo do próprio paciente — só papel paciente, pelo sub.
        endpoints.MapGet(MeuHistoricoPath, ListarMeuHistoricoAsync)
            .RequireAuthorization(PacientePolicyName);

        // HU-009 AC1: agenda futura do próprio profissional — só papel profissional.
        endpoints.MapGet(MinhaAgendaPath, ListarMinhaAgendaAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-009 AC2/AC5: cancelar consulta da própria agenda — só o dono, pelo sub.
        endpoints.MapPost(CancelarConsultaPath, CancelarConsultaAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-009 AC4/AC5: marcar consulta da própria agenda como realizada — só o dono.
        endpoints.MapPost(MarcarRealizadaPath, MarcarRealizadaAsync)
            .RequireAuthorization(ProfissionalPolicyName);

        // HU-010 AC1/AC4: cancelar consulta da própria lista — só papel paciente, pelo sub.
        endpoints.MapPost(CancelarMinhaConsultaPath, CancelarMinhaConsultaAsync)
            .RequireAuthorization(PacientePolicyName);

        // HU-010 AC2/AC3/AC4: remarcar consulta da própria lista — só papel paciente, pelo sub.
        endpoints.MapPost(RemarcarMinhaConsultaPath, RemarcarMinhaConsultaAsync)
            .RequireAuthorization(PacientePolicyName);
    }

    private static async Task<IResult> AgendarConsultaAsync(
        Guid id,
        AgendarConsultaRequest pedido,
        IValidator<AgendarConsultaRequest> validator,
        AgendarConsulta agendar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await agendar.ExecuteAsync(
            new AgendarConsultaCommand(patientId, id, pedido.Inicio!.Value),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(
            new ConsultaConfirmadaResponse(
                resultado.Value.Id,
                resultado.Value.ProfessionalId,
                resultado.Value.StartsAt,
                resultado.Value.EndsAt,
                resultado.Value.Status),
            statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> ListarMinhasConsultasAsync(
        int? pagina,
        int? tamanhoPagina,
        ListarMinhasConsultas listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            patientId,
            pagina ?? 1,
            tamanhoPagina ?? ListarMinhasConsultas.DefaultPageSize,
            cancellationToken);

        return ResultProblemConverter.ToFailure(resultado) ?? Results.Json(ParaPagina(resultado.Value));
    }

    private static async Task<IResult> ListarMeuHistoricoAsync(
        string? situacao,
        int? pagina,
        int? tamanhoPagina,
        ListarMeuHistorico listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            patientId,
            situacao,
            pagina ?? 1,
            tamanhoPagina ?? ListarMeuHistorico.DefaultPageSize,
            cancellationToken);

        return ResultProblemConverter.ToFailure(resultado) ?? Results.Json(ParaPagina(resultado.Value));
    }

    private static async Task<IResult> ListarMinhaAgendaAsync(
        int? pagina,
        int? tamanhoPagina,
        ListarMinhaAgenda listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            professionalId,
            pagina ?? 1,
            tamanhoPagina ?? ListarMinhaAgenda.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaResultados = resultado.Value;
        return Results.Json(new PaginaMinhaAgendaResponse(
            paginaResultados.Select(ParaAgendaResponse).ToList(),
            paginaResultados.PageNumber,
            paginaResultados.PageSize,
            paginaResultados.TotalCount,
            paginaResultados.TotalPages,
            paginaResultados.HasNextPage,
            paginaResultados.HasPreviousPage));
    }

    private static async Task<IResult> CancelarConsultaAsync(
        Guid consultaId,
        CancelarConsulta cancelar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await cancelar.ExecuteAsync(
            new CancelarConsultaCommand(professionalId, consultaId),
            cancellationToken);
        return ResponderEncerrada(resultado);
    }

    private static async Task<IResult> MarcarRealizadaAsync(
        Guid consultaId,
        MarcarConsultaRealizada marcar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await marcar.ExecuteAsync(
            new MarcarConsultaRealizadaCommand(professionalId, consultaId),
            cancellationToken);
        return ResponderEncerrada(resultado);
    }

    private static async Task<IResult> CancelarMinhaConsultaAsync(
        Guid consultaId,
        CancelarMinhaConsulta cancelar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await cancelar.ExecuteAsync(
            new CancelarMinhaConsultaCommand(patientId, consultaId),
            cancellationToken);
        return ResponderEncerrada(resultado);
    }

    private static async Task<IResult> RemarcarMinhaConsultaAsync(
        Guid consultaId,
        RemarcarMinhaConsultaRequest pedido,
        IValidator<RemarcarMinhaConsultaRequest> validator,
        RemarcarMinhaConsulta remarcar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetSubjectId(httpContext, out var patientId, out var erro))
            return erro!;

        var resultado = await remarcar.ExecuteAsync(
            new RemarcarMinhaConsultaCommand(patientId, consultaId, pedido.Inicio!.Value),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(new ConsultaConfirmadaResponse(
            resultado.Value.Id,
            resultado.Value.ProfessionalId,
            resultado.Value.StartsAt,
            resultado.Value.EndsAt,
            resultado.Value.Status));
    }

    private static IResult ResponderEncerrada(Result<ConsultaEncerradaResumo> resultado)
    {
        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(new ConsultaEncerradaResponse(
            resultado.Value.Id,
            resultado.Value.PatientId,
            resultado.Value.StartsAt,
            resultado.Value.EndsAt,
            resultado.Value.Status));
    }

    private static ConsultaDaAgendaResponse ParaAgendaResponse(
        AgendaConsultaResumo consulta) =>
        new(
            consulta.Id,
            consulta.PatientId,
            consulta.PatientName,
            consulta.StartsAt,
            consulta.EndsAt,
            consulta.Status);

    // Próximas (HU-008/009) e histórico (HU-015) respondem a mesma página do paciente.
    private static PaginaMinhasConsultasResponse ParaPagina(PagedList<MinhaConsultaResumo> pagina) => new(
        pagina.Select(ParaResponse).ToList(),
        pagina.PageNumber,
        pagina.PageSize,
        pagina.TotalCount,
        pagina.TotalPages,
        pagina.HasNextPage,
        pagina.HasPreviousPage);

    private static MinhaConsultaResponse ParaResponse(
        MinhaConsultaResumo consulta) =>
        new(
            consulta.Id,
            consulta.ProfessionalId,
            consulta.ProfessionalName,
            consulta.StartsAt,
            consulta.EndsAt,
            consulta.Status);

    private static bool TryGetSubjectId(HttpContext httpContext, out Guid subjectId, out IResult? erro)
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

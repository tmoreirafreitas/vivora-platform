using Vivora.Api.Errors;
using Vivora.Api.Notifications.Responses;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Notifications.Responses;
using Vivora.Application.Notifications.UseCases;
using Vivora.Domain.Kernel;

namespace Vivora.Api.Notifications.Endpoints;

/// <summary>
/// Endpoints da central de notificações (HU-011 AC4): finos pela regra R5 do ADR-0001 — extraem
/// o dono do sub do JWT (nunca do corpo) e delegam ao caso de uso. Paciente e profissional têm
/// central; visitante recebe 401 e o administrador, 403 — negar por padrão.
/// </summary>
public static class NotificationsEndpoints
{
    public const string CentralPath = "/api/notificacoes";

    public const string MarcarLidaPath = "/api/notificacoes/{id:guid}/ler";

    public const string MarcarTodasPath = "/api/notificacoes/ler-todas";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    /// <summary>Nome da política dos dois papéis com central (espelha papel-paciente/profissional/admin).</summary>
    public const string PacienteOuProfissionalPolicyName = "papel-paciente-ou-profissional";

    public static void MapNotificationsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(CentralPath, ListarAsync)
            .RequireAuthorization(PacienteOuProfissionalPolicyName);

        endpoints.MapPost(MarcarLidaPath, MarcarLidaAsync)
            .RequireAuthorization(PacienteOuProfissionalPolicyName);

        endpoints.MapPost(MarcarTodasPath, MarcarTodasAsync)
            .RequireAuthorization(PacienteOuProfissionalPolicyName);
    }

    private static async Task<IResult> ListarAsync(
        int? pagina,
        int? tamanhoPagina,
        ListarNotificacoes listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var destinatario, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            destinatario,
            pagina ?? 1,
            tamanhoPagina ?? ListarNotificacoes.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaResultados = resultado.Value;
        return Results.Json(new PaginaNotificacoesResponse(
            paginaResultados.Select(ParaResponse).ToList(),
            paginaResultados.PageNumber,
            paginaResultados.PageSize,
            paginaResultados.TotalCount,
            paginaResultados.TotalPages,
            paginaResultados.HasNextPage,
            paginaResultados.HasPreviousPage));
    }

    private static async Task<IResult> MarcarLidaAsync(
        Guid id,
        MarcarNotificacaoLida marcar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var destinatario, out var erro))
            return erro!;

        var resultado = await marcar.ExecuteAsync(destinatario, id, cancellationToken);
        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> MarcarTodasAsync(
        MarcarTodasComoLidas marcarTodas,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetSubjectId(httpContext, out var destinatario, out var erro))
            return erro!;

        var resultado = await marcarTodas.ExecuteAsync(destinatario, cancellationToken);
        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(new MarcarTodasLidasResponse(resultado.Value));
    }

    private static NotificacaoResponse ParaResponse(NotificacaoResumo notificacao) =>
        new(
            notificacao.Id,
            notificacao.Evento,
            notificacao.Titulo,
            notificacao.Corpo,
            notificacao.Lida,
            notificacao.Quando,
            notificacao.ConsultaId);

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

using FluentValidation;
using Vivora.Api.Errors;
using Vivora.Api.Profiles.Requests;
using Vivora.Api.Profiles.Responses;
using Vivora.Application.Identity.Errors;
using Vivora.Application.Profiles.Commands;
using Vivora.Application.Profiles.Responses;
using Vivora.Application.Profiles.UseCases;

namespace Vivora.Api.Profiles.Endpoints;

/// <summary>
/// Endpoints de validação de cadastros do administrador (HU-005): finos pela regra R5 do
/// ADR-0001 — a borda valida formato (FluentValidation) e declara o papel exigido na rota
/// (ADR-0007 item 7a: só <c>admin</c> enxerga a fila e analisa; paciente e profissional
/// recebem 403, anônimo 401). O autor da análise é sempre o <c>sub</c> do access JWT,
/// nunca um parâmetro do pedido — a auditoria da revisão nasce verdadeira.
/// </summary>
public static class CredentialingValidationEndpoints
{
    public const string FilaPendentesPath = "/api/administracao/credenciamentos/pendentes";
    public const string AprovarPath = "/api/administracao/credenciamentos/{id:guid}/aprovar";
    public const string RejeitarPath = "/api/administracao/credenciamentos/{id:guid}/rejeitar";

    /// <summary>Política de papel do administrador (ADR-0007 item 7a), registrada no Program.</summary>
    public const string AdminPolicyName = "papel-admin";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    public static void MapCredentialingValidationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(FilaPendentesPath, ListarPendentesAsync)
            .RequireAuthorization(AdminPolicyName);
        endpoints.MapPost(AprovarPath, AprovarAsync)
            .RequireAuthorization(AdminPolicyName);
        endpoints.MapPost(RejeitarPath, RejeitarAsync)
            .RequireAuthorization(AdminPolicyName);
    }

    /// <summary>
    /// AC1: fila de pendentes paginada (Premissa V: padrão 10, máximo 100, FIFO) — parâmetro
    /// fora da faixa é o erro tipado de validação do módulo.
    /// </summary>
    private static async Task<IResult> ListarPendentesAsync(
        int? pagina,
        int? tamanhoPagina,
        ListarCredenciamentosPendentes listar,
        CancellationToken cancellationToken)
    {
        var resultado = await listar.ExecuteAsync(
            pagina ?? 1,
            tamanhoPagina ?? ListarCredenciamentosPendentes.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaFila = resultado.Value;
        return Results.Json(new PaginaCredenciamentosPendentesResponse(
            paginaFila.Select(ParaResponse).ToList(),
            paginaFila.PageNumber,
            paginaFila.PageSize,
            paginaFila.TotalCount,
            paginaFila.TotalPages,
            paginaFila.HasNextPage,
            paginaFila.HasPreviousPage));
    }

    /// <summary>AC2: aprovar o cadastro pendente — a publicação na busca decorre do approved.</summary>
    private static async Task<IResult> AprovarAsync(
        Guid id,
        AprovarCredenciamento aprovar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(httpContext.User.FindFirst(SubClaimType)?.Value, out var adminId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await aprovar.ExecuteAsync(
            new AprovarCredenciamentoCommand(id, adminId), cancellationToken);

        return ParaResultado(resultado);
    }

    /// <summary>AC3: rejeitar o cadastro pendente com motivo obrigatório ao profissional.</summary>
    private static async Task<IResult> RejeitarAsync(
        Guid id,
        RejeitarCredenciamentoRequest pedido,
        IValidator<RejeitarCredenciamentoRequest> validator,
        RejeitarCredenciamento rejeitar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!Guid.TryParse(httpContext.User.FindFirst(SubClaimType)?.Value, out var adminId))
            return ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);

        var resultado = await rejeitar.ExecuteAsync(
            new RejeitarCredenciamentoCommand(id, adminId, pedido.Motivo!), cancellationToken);

        return ParaResultado(resultado);
    }

    private static IResult ParaResultado(
        Vivora.Domain.Kernel.Result<CredenciamentoResumo> resultado)
    {
        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var credenciamento = resultado.Value;
        return Results.Json(new CredenciamentoAtualResponse(
            credenciamento.StatusCredenciamento,
            credenciamento.NomeConselho,
            credenciamento.RegistroConselho,
            credenciamento.EnviadoEm,
            credenciamento.MotivoRejeicao));
    }

    private static CredenciamentoPendenteResponse ParaResponse(CredenciamentoPendenteResumo pendente) =>
        new(
            pendente.ProfessionalId,
            pendente.Nome,
            pendente.Email,
            pendente.NomeConselho,
            pendente.RegistroConselho,
            pendente.EnviadoEm,
            pendente.TotalReenvios,
            pendente.Especialidades);
}

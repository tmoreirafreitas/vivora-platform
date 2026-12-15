using System.Globalization;
using FluentValidation;
using Vivora.Api.Availability.Requests;
using Vivora.Api.Availability.Responses;
using Vivora.Api.Availability.Validators;
using Vivora.Api.Errors;
using Vivora.Application.Availability.Commands;
using Vivora.Application.Availability.Responses;
using Vivora.Application.Availability.UseCases;
using Vivora.Application.Identity.Errors;

namespace Vivora.Api.Availability.Endpoints;

/// <summary>
/// Endpoints de disponibilidade (HU-007): finos pela regra R5 do ADR-0001 — a borda valida
/// formato (FluentValidation), extrai o dono do sub do JWT nas rotas próprias e delega a
/// regra aos casos de uso de Availability. A leitura de horários livres é anônima de
/// propósito (vitrine pública do profissional publicado, como perfil e busca — o login só
/// será exigido ao agendar, HU-008).
/// </summary>
public static class AvailabilityEndpoints
{
    public const string MinhaDisponibilidadePath = "/api/profissionais/minha-disponibilidade";
    public const string MinhasExcecoesPath = "/api/profissionais/minhas-excecoes";
    public const string MinhaExcecaoPath = "/api/profissionais/minhas-excecoes/{id:guid}";
    public const string HorariosLivresPath = "/api/profissionais/{id:guid}/horarios-livres";

    /// <summary>Claim sub do access JWT — preservada como emitida (MapInboundClaims=false).</summary>
    private const string SubClaimType = "sub";

    public static void MapAvailabilityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // HU-007: disponibilidade editável do dono — só papel profissional; recurso é o sub.
        endpoints.MapGet(MinhaDisponibilidadePath, ObterMinhaDisponibilidadeAsync)
            .RequireAuthorization(Vivora.Api.Profiles.Endpoints.ProfessionalEndpoints.ProfissionalPolicyName);
        endpoints.MapPut(MinhaDisponibilidadePath, SalvarMinhaGradeAsync)
            .RequireAuthorization(Vivora.Api.Profiles.Endpoints.ProfessionalEndpoints.ProfissionalPolicyName);

        // HU-007 AC2/AC4: bloqueios pontuais do dono — listar paginado, criar e remover.
        endpoints.MapGet(MinhasExcecoesPath, ListarMinhasExcecoesAsync)
            .RequireAuthorization(Vivora.Api.Profiles.Endpoints.ProfessionalEndpoints.ProfissionalPolicyName);
        endpoints.MapPost(MinhasExcecoesPath, CriarExcecaoAsync)
            .RequireAuthorization(Vivora.Api.Profiles.Endpoints.ProfessionalEndpoints.ProfissionalPolicyName);
        endpoints.MapDelete(MinhaExcecaoPath, RemoverExcecaoAsync)
            .RequireAuthorization(Vivora.Api.Profiles.Endpoints.ProfessionalEndpoints.ProfissionalPolicyName);

        // HU-007 AC1: horários livres calculados na leitura — anônimos, só para publicado
        // (o caso de uso responde o 404 único do não publicado, sem revelar cadastro).
        endpoints.MapGet(HorariosLivresPath, ListarHorariosLivresAsync);
    }

    private static async Task<IResult> ObterMinhaDisponibilidadeAsync(
        HttpContext httpContext,
        ObterMinhaDisponibilidade obter,
        CancellationToken cancellationToken)
    {
        if (!TryGetProfessionalId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await obter.ExecuteAsync(professionalId, cancellationToken);
        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> SalvarMinhaGradeAsync(
        SalvarMinhaGradeRequest pedido,
        IValidator<SalvarMinhaGradeRequest> validator,
        SalvarMinhaGrade salvar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetProfessionalId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await salvar.ExecuteAsync(
            new SalvarMinhaGradeCommand(
                professionalId,
                pedido.DuracaoMinutos,
                pedido.Faixas!.Select(faixa => new FaixaGradeCommand(
                    faixa.DiaSemana,
                    ParseTime(faixa.Inicio!),
                    ParseTime(faixa.Fim!))).ToList()),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> ListarMinhasExcecoesAsync(
        int? pagina,
        int? tamanhoPagina,
        ListarMinhasExcecoes listar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetProfessionalId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await listar.ExecuteAsync(
            professionalId,
            pagina ?? 1,
            tamanhoPagina ?? ListarMinhasExcecoes.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaResultados = resultado.Value;
        return Results.Json(new PaginaExcecoesResponse(
            paginaResultados.Select(ParaResponse).ToList(),
            paginaResultados.PageNumber,
            paginaResultados.PageSize,
            paginaResultados.TotalCount,
            paginaResultados.TotalPages,
            paginaResultados.HasNextPage,
            paginaResultados.HasPreviousPage));
    }

    private static async Task<IResult> CriarExcecaoAsync(
        CriarExcecaoRequest pedido,
        IValidator<CriarExcecaoRequest> validator,
        CriarExcecao criar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!TryGetProfessionalId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await criar.ExecuteAsync(
            new CriarExcecaoCommand(
                professionalId,
                pedido.Tipo!,
                pedido.InicioLocal!.Value,
                pedido.FimLocal!.Value,
                pedido.Motivo),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(
            ParaResponse(resultado.Value), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> RemoverExcecaoAsync(
        Guid id,
        RemoverExcecao remover,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!TryGetProfessionalId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await remover.ExecuteAsync(professionalId, id, cancellationToken);
        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.NoContent();
    }

    private static async Task<IResult> ListarHorariosLivresAsync(
        Guid id,
        DateTimeOffset? inicio,
        DateTimeOffset? fim,
        int? pagina,
        int? tamanhoPagina,
        ListarHorariosLivres listar,
        CancellationToken cancellationToken)
    {
        var resultado = await listar.ExecuteAsync(
            id,
            inicio,
            fim,
            pagina ?? 1,
            tamanhoPagina ?? ListarHorariosLivres.DefaultPageSize,
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        if (falha is not null)
            return falha;

        var paginaResultados = resultado.Value;
        return Results.Json(new PaginaHorariosLivresResponse(
            paginaResultados.Select(horario => new HorarioLivreResponse(horario.Inicio, horario.Fim)).ToList(),
            paginaResultados.PageNumber,
            paginaResultados.PageSize,
            paginaResultados.TotalCount,
            paginaResultados.TotalPages,
            paginaResultados.HasNextPage,
            paginaResultados.HasPreviousPage));
    }

    private static bool TryGetProfessionalId(HttpContext httpContext, out Guid professionalId, out IResult? erro)
    {
        var assunto = httpContext.User.FindFirst(SubClaimType)?.Value;
        if (!Guid.TryParse(assunto, out professionalId))
        {
            erro = ResultProblemConverter.ToProblem([IdentityErrors.SessaoInvalida]);
            return false;
        }

        erro = null;
        return true;
    }

    private static TimeOnly ParseTime(string valor) =>
        SalvarMinhaGradeValidator.TryParseTime(valor, out var hora)
            ? hora
            : throw new InvalidOperationException("Horário já validado pela borda não pôde ser convertido.");

    private static MinhaDisponibilidadeResponse ParaResponse(MinhaDisponibilidadeResumo disponibilidade) =>
        new(
            disponibilidade.DuracaoMinutos,
            disponibilidade.Fuso,
            disponibilidade.Faixas.Select(faixa => new FaixaGradeResponse(
                faixa.Id,
                faixa.DiaSemana,
                faixa.Inicio.ToString("HH:mm", CultureInfo.InvariantCulture),
                faixa.Fim.ToString("HH:mm", CultureInfo.InvariantCulture))).ToList());

    private static ExcecaoResponse ParaResponse(ExcecaoResumo excecao) =>
        new(excecao.Id, excecao.Tipo, excecao.Inicio, excecao.Fim, excecao.Motivo);
}

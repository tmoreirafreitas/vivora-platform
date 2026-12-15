using FluentValidation;
using Vivora.Api.Clinical.Requests;
using Vivora.Api.Clinical.Responses;
using Vivora.Api.Errors;
using Vivora.Application.Clinical.Commands;
using Vivora.Application.Clinical.Responses;
using Vivora.Application.Clinical.UseCases;

namespace Vivora.Api.Clinical.Endpoints;

/// <summary>
/// Endpoints do pedido de exames (HU-014): finos pela regra R5 do ADR-0001 — a borda valida
/// o formato, extrai o autor do sub do JWT (nunca do corpo) e delega a regra ao caso de uso
/// de Clinical. Só o papel profissional entra — visitante recebe 401 e paciente ou
/// administrador, 403. Exames e instruções nunca são registrados em log.
/// </summary>
public static class PedidoExamesEndpoints
{
    public const string PedidosExamesPath = "/api/profissionais/prontuario/{pacienteId:guid}/pedidos-exames";

    public const string PedidoExamesPath = PedidosExamesPath + "/{pedidoId:guid}";

    public static void MapPedidoExamesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // HU-014 AC1/AC3: pedir exames para paciente com vínculo — o autor é o sub.
        endpoints.MapPost(PedidosExamesPath, CriarPedidoAsync)
            .RequireAuthorization(ClinicalEndpoints.ProfissionalPolicyName);

        // HU-014: abrir o próprio pedido para editar — só o autor, pelo sub.
        endpoints.MapGet(PedidoExamesPath, ObterPedidoAsync)
            .RequireAuthorization(ClinicalEndpoints.ProfissionalPolicyName);

        // HU-014: o autor substitui exames e instruções no lugar.
        endpoints.MapPut(PedidoExamesPath, EditarPedidoAsync)
            .RequireAuthorization(ClinicalEndpoints.ProfissionalPolicyName);
    }

    private static async Task<IResult> ObterPedidoAsync(
        Guid pacienteId,
        Guid pedidoId,
        ObterPedidoExames obter,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!ClinicalEndpoints.TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await obter.ExecuteAsync(professionalId, pacienteId, pedidoId, cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> EditarPedidoAsync(
        Guid pacienteId,
        Guid pedidoId,
        SalvarPedidoExamesRequest pedido,
        IValidator<SalvarPedidoExamesRequest> validator,
        EditarPedidoExames editar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!ClinicalEndpoints.TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await editar.ExecuteAsync(
            new EditarPedidoExamesCommand(professionalId, pacienteId, pedidoId, pedido.Exames, pedido.Instrucoes),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value));
    }

    private static async Task<IResult> CriarPedidoAsync(
        Guid pacienteId,
        SalvarPedidoExamesRequest pedido,
        IValidator<SalvarPedidoExamesRequest> validator,
        CriarPedidoExames criar,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var validacao = await validator.ValidateAsync(pedido, cancellationToken);
        var falhaValidacao = ValidationBridge.FromValidationResult(validacao);
        if (falhaValidacao.IsFailure)
            return ResultProblemConverter.ToProblem(falhaValidacao.Errors);

        if (!ClinicalEndpoints.TryGetSubjectId(httpContext, out var professionalId, out var erro))
            return erro!;

        var resultado = await criar.ExecuteAsync(
            new CriarPedidoExamesCommand(professionalId, pacienteId, pedido.Exames, pedido.Instrucoes, pedido.ConsultaId),
            cancellationToken);

        var falha = ResultProblemConverter.ToFailure(resultado);
        return falha ?? Results.Json(ParaResponse(resultado.Value), statusCode: StatusCodes.Status201Created);
    }

    private static PedidoExamesResponse ParaResponse(PedidoExamesResumo pedido) => new(
        pedido.Id, pedido.PatientId, pedido.AuthorId, pedido.Exams, pedido.Instructions,
        pedido.CreatedAt, pedido.UpdatedAt, pedido.AppointmentId);
}

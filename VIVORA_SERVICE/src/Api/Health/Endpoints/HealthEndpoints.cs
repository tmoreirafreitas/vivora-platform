using Microsoft.AspNetCore.Http;
using Vivora.Application.Health;

using Vivora.Api.Health.Responses;
namespace Vivora.Api.Health.Endpoints;

/// <summary>
/// Endpoint de saúde da fundação: status da aplicação e da conectividade com o banco.
/// Endpoint fino (regra R5 do ADR-0001): sem regra de negócio — delega a sonda à
/// Application (contrato) e converte o resultado em resposta HTTP.
/// </summary>
public static class HealthEndpoints
{
    public const string StatusOk = "ok";
    public const string StatusUnavailable = "unavailable";

    public static void MapHealthEndpoints(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/health", CheckHealthAsync);

    private static async Task<IResult> CheckHealthAsync(
        IDatabaseConnectivityProbe database,
        CancellationToken cancellationToken)
    {
        var databaseAvailable = await database.IsAvailableAsync(cancellationToken);

        return databaseAvailable
            ? TypedResults.Ok(new HealthResponse(StatusOk, StatusOk))
            : TypedResults.Json(
                new HealthResponse(StatusUnavailable, StatusUnavailable),
                statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}

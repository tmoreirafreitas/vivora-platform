using Vivora.Domain.Kernel;
using Vivora.Application.Kernel;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Vivora.Api.Errors;

/// <summary>
/// Endpoints de injeção de falha controlada — habilitados SOMENTE por configuração explícita
/// (<c>FaultInjection:Enabled=true</c>, presente apenas nos testes de integração que exercitam
/// o handler de falha técnica e o conversor de ProblemDetails). Não existem em dev nem em
/// produção: a configuração nunca é ligada fora do portão de testes.
/// </summary>
public static class FaultInjectionEndpoints
{
    public const string TechnicalFaultPath = "/api/_faults/tecnica";
    public const string InvariantFaultPath = "/api/_faults/invariante";
    public const string ConflictFaultPath = "/api/_faults/conflito";
    public const string UnexpectedFaultPath = "/api/_faults/inesperada";

    public static void MapFaultInjectionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(TechnicalFaultPath, ThrowTechnicalAsync);
        endpoints.MapGet(InvariantFaultPath, ThrowInvariantAsync);
        endpoints.MapGet(UnexpectedFaultPath, ThrowUnexpectedAsync);

        // Caminho de falha de negócio: erro em conflito convertido pelo conversor único.
        endpoints.MapGet(ConflictFaultPath, () =>
            ResultProblemConverter.ToProblem([
                new AppError(
                    ErrorClass.Conflict,
                    "email-duplicado",
                    "Este e-mail já está em uso. Tente entrar ou recuperar o acesso.",
                    Field: "email"),
            ]));
    }

    private static Task<IResult> ThrowTechnicalAsync() =>
        throw new TechnicalFailureException("Falha técnica simulada para o teste de integração.");

    private static Task<IResult> ThrowInvariantAsync() =>
        throw new InvariantViolationException("Violação de invariante simulada para o teste.");

    private static Task<IResult> ThrowUnexpectedAsync() =>
        throw new InvalidOperationException("Falha inesperada simulada para o teste — nunca deve vazar ao cliente.");
}
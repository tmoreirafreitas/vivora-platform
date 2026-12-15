namespace Vivora.Api.Health.Responses;

/// <summary>Contrato de resposta de saúde da aplicação.</summary>
public sealed record HealthResponse(string Status, string Database);

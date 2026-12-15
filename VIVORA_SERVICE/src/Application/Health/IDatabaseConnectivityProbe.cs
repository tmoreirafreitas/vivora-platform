namespace Vivora.Application.Health;

/// <summary>
/// Sonda de conectividade com o banco. Porta consumida pela Api e implementada pela
/// Infrastructure — a comunicação entre camadas ocorre somente por contrato explícito
/// (Premissa IV [B]); o EF Core fica confinado à Infrastructure (regra R3 do ADR-0001).
/// </summary>
public interface IDatabaseConnectivityProbe
{
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken);
}

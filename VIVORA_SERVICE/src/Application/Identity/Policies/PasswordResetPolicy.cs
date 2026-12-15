namespace Vivora.Application.Identity.Policies;

/// <summary>
/// Política do token de recuperação (AC5/SEG-A13), validada fail-fast na composição: janela
/// de até 30 minutos entre a emissão e o consumo. Parâmetro aprovado por quem implementa
/// (memória da HU); o teto de 30 minutos é fixo da estratégia de segurança.
/// </summary>
/// <param name="Minutes">Janela do token em minutos (1 a 30 — SEG-A13).</param>
public sealed record PasswordResetPolicy(int Minutes)
{
    /// <summary>Janela do token como TimeSpan (a partir da emissão).</summary>
    public TimeSpan Window => TimeSpan.FromMinutes(Minutes);
}

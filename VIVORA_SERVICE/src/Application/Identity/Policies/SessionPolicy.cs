namespace Vivora.Application.Identity.Policies;

/// <summary>
/// Política de sessão (AC1/AC3), validada fail-fast na composição: duração do access JWT
/// (≤ 15 minutos — SEG-A03) e janela do refresh token (SEG-A08: expirado exige novo
/// login). Valores vêm da configuração (Auth:Jwt:AccessTokenMinutes / RefreshTokenDays);
/// segredos nunca vêm de appsettings comitado (SEG-C01/C03).
/// </summary>
/// <param name="AccessTokenMinutes">Duração do access JWT em minutos (1 a 15).</param>
/// <param name="RefreshTokenDays">Janela do refresh token em dias (padrão 30).</param>
public sealed record SessionPolicy(int AccessTokenMinutes, int RefreshTokenDays)
{
    /// <summary>Janela do refresh token como TimeSpan (a partir da emissão).</summary>
    public TimeSpan RefreshWindow => TimeSpan.FromDays(RefreshTokenDays);
}

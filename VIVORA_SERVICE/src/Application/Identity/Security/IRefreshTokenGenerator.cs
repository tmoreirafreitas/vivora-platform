namespace Vivora.Application.Identity.Security;

/// <summary>
/// Geração do refresh token opaco (SEG-A05): CSPRNG com entropia ≥ 256 bits. O valor cru
/// existe apenas para o cookie HttpOnly da borda — o que se persiste e se busca é somente
/// o <see cref="Hash"/>, nunca o token (Premissa VI: valor de token nunca vai para log).
/// </summary>
public interface IRefreshTokenGenerator
{
    /// <summary>Gera um novo token opaco (valor cru — só para o cookie).</summary>
    string Generate();

    /// <summary>Hash determinístico do token (o que o banco guarda e busca).</summary>
    string Hash(string token);
}

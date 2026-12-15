using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Vivora.Application.Identity.Policies;
using Vivora.Application.Identity.Security;

namespace Vivora.Infrastructure.Identity.Security;

/// <summary>
/// Parâmetros de emissão do access JWT resolvidos na composição (SEG-A03): issuer e
/// audience da configuração (Auth:Jwt:Issuer / Auth:Jwt:Audience) com padrão de código
/// quando ausentes. São contrato com o validador JwtBearer da borda — o teste de contrato
/// de claims confere os valores exatos.
/// </summary>
/// <param name="Issuer">Emissor do token (claim iss).</param>
/// <param name="Audience">Audiência do token (claim aud).</param>
public sealed record JwtEmissionOptions(string Issuer, string Audience);

/// <summary>
/// Emissão do access JWT (SEG-A03/A04): HMAC-SHA256 com chave simétrica ≥ 256 bits vinda
/// da configuração (SEG-C03 — segredo nunca comitado), expiração ≤ 15 minutos e claims
/// MÍNIMAS {sub, role, jti, exp, iss, aud} — sem iat/nbf e nunca e-mail ou nome no token.
/// O jti é o id da sessão de refresh (D11), ligando o access à cadeia de rotação.
/// </summary>
public sealed class JwtAccessTokenIssuer(
    SymmetricSecurityKey signingKey,
    SessionPolicy sessionPolicy,
    JwtEmissionOptions emissionOptions) : IAccessTokenIssuer
{
    private const string RoleClaimType = "role";

    public IssuedAccessToken Issue(Guid userId, string role, Guid sessionId)
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(sessionPolicy.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(RoleClaimType, role),
            new(JwtRegisteredClaimNames.Jti, sessionId.ToString()),
        };

        // Construção direta do token (sem SecurityTokenDescriptor): o CreateToken do handler
        // acrescenta nbf automaticamente — fora do contrato de claims MÍNIMAS exatas do
        // SEG-A03. O construtor com notBefore nulo emite só o que foi declarado:
        // {sub, role, jti, exp, iss, aud} — sem iat/nbf e sem dado pessoal.
        var token = new JwtSecurityToken(
            issuer: emissionOptions.Issuer,
            audience: emissionOptions.Audience,
            claims: claims,
            notBefore: null,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

        var handler = new JwtSecurityTokenHandler();
        var expiresIn = (int)Math.Floor((expiresAt - DateTimeOffset.UtcNow).TotalSeconds);
        return new IssuedAccessToken(handler.WriteToken(token), expiresIn);
    }
}

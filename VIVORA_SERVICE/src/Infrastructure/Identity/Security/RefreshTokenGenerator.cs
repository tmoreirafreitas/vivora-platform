using System.Security.Cryptography;
using System.Text;
using Vivora.Application.Identity.Security;

namespace Vivora.Infrastructure.Identity.Security;

/// <summary>
/// Tokens opacos de longa e curta vida (SEG-A05 refresh / SEG-A13 recuperação): 32 bytes de
/// CSPRNG (256 bits de entropia) em base64url sem padding — 43 caracteres do alfabeto
/// [A-Za-z0-9-_]. O hash é SHA-256 em hex minúsculo (64 caracteres): é o que o banco
/// persiste (token_hash) e o que a busca usa. O valor cru nunca vai para o banco nem para
/// log (Premissa VI). Um único mecanismo serve as duas famílias de token; as interfaces
/// separadas refletem contratos de vida diferentes (rotação × uso único com janela).
/// </summary>
public sealed class RefreshTokenGenerator : IRefreshTokenGenerator, IPasswordResetTokenGenerator
{
    private const int TokenBytes = 32; // 256 bits — mínimo exigido pelo SEG-A05.

    public string Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(TokenBytes);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}

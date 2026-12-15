using System.Security.Cryptography;
using Vivora.Infrastructure.Identity.Security;

namespace Vivora.UnitTests;

/// <summary>
/// SEG-A05 (HU-002): o token de atualização é um valor opaco de CSPRNG com entropia ≥ 256 bits
/// e só o seu hash é persistido. O gerador produz token base64url (sem padding) e um hash
/// SHA-256 determinístico usado para busca e revogação.
/// </summary>
public sealed class RefreshTokenGeneratorTests
{
    private readonly RefreshTokenGenerator _generator = new();

    [Fact]
    public void Deve_GerarTokenDeTresVinteSeisBits_QuandoGerarNovoToken()
    {
        var token = _generator.Generate();

        // base64url sem padding: 32 bytes (256 bits) → 43 caracteres, alfabeto [A-Za-z0-9-_].
        Assert.Equal(43, token.Length);
        Assert.Matches("^[A-Za-z0-9\\-_]{43}$", token);
        Assert.Equal(32, DecodificarBase64Url(token).Length);
    }

    [Fact]
    public void Deve_GerarTokensDistintos_QuandoGerarDoisTokensSeguidos()
    {
        Assert.NotEqual(_generator.Generate(), _generator.Generate());
    }

    [Fact]
    public void Deve_ProduzirHashDeterministico_QuandoMesmoTokenForHasheado()
    {
        var token = _generator.Generate();

        // SHA-256 → 64 caracteres hexadecimais; o mesmo token sempre produz o mesmo hash.
        Assert.Equal(64, _generator.Hash(token).Length);
        Assert.Equal(_generator.Hash(token), _generator.Hash(token));
        Assert.NotEqual(_generator.Hash(token), _generator.Hash(_generator.Generate()));
    }

    private static byte[] DecodificarBase64Url(string token) =>
        Convert.FromBase64String(token.Replace('-', '+').Replace('_', '/') + "=");
}

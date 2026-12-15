using Vivora.Infrastructure.Identity.Security;

namespace Vivora.UnitTests;

/// <summary>
/// AC1 / SEG-A01 (HU-002): o hash de senha é BCrypt com custo ≥ 11 (configurável), nunca em
/// claro. O hasher também sinaliza quando um hash guardado tem custo abaixo da política atual
/// (NeedsRehash), o que permite o upgrade no login (SEG-A02, mesma transação).
/// </summary>
public sealed class BcryptPasswordHasherTests
{
    [Fact]
    public void Deve_VerificarSenha_QuandoHashForGeradoDaMesmaSenha()
    {
        var hasher = new BcryptPasswordHasher(workFactor: 11);
        var hash = hasher.Hash("senha-forte-123");

        Assert.True(hasher.Verify("senha-forte-123", hash));
        Assert.False(hasher.Verify("senha-errada-123", hash));
    }

    [Fact]
    public void Deve_UsarCustoDaPolitica_QuandoGerarHash()
    {
        var hasher = new BcryptPasswordHasher(workFactor: 11);
        var hash = hasher.Hash("senha-forte-123");

        // O formato BCrypt expõe o custo em claro ($2a$11$...); o CHECK do banco
        // (length >= 60) é a rede de segurança contra seed mal formado.
        Assert.Contains("$11$", hash);
        Assert.True(hash.Length >= 60);
    }

    [Fact]
    public void Deve_DetectarNecessidadeDeRehash_QuandoCustoDoHashForMenorQueAPolitica()
    {
        var politica = new BcryptPasswordHasher(workFactor: 11);
        var hashAntigo = BCrypt.Net.BCrypt.HashPassword("senha-forte-123", 10);

        Assert.True(politica.NeedsRehash(hashAntigo));
        Assert.False(politica.NeedsRehash(politica.Hash("senha-forte-123")));
    }
}

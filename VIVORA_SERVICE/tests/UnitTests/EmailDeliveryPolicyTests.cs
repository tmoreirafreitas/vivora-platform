using Vivora.Application.Notifications.Policies;

namespace Vivora.UnitTests;

/// <summary>
/// Política de entrega do canal de e-mail (ADR-0009 item 4 — retentativa e backoff
/// LIMITADOS): escada de espera, teto de tentativas e validação fail-fast dos parâmetros
/// (padrão SEG-A03). Relógio não entra aqui — a escada é dada pura.
/// </summary>
public sealed class EmailDeliveryPolicyTests
{
    private static EmailDeliveryPolicy Politica() => new(
        maxAttempts: 5,
        backoffDelays: new[]
        {
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15),
            TimeSpan.FromMinutes(60),
        });

    [Theory]
    [InlineData(1, 1)]  // primeira retentativa: degrau 1 da escada
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 60)]
    [InlineData(9, 60)] // escada curta: o último degrau se repete até o teto
    public void Deve_SeguirAEscadaDeBackoff_Quando_TentativasFalhadasAvancam(int tentativasFalhadas, int minutosEsperados)
    {
        Assert.Equal(TimeSpan.FromMinutes(minutosEsperados), Politica().NextDelay(tentativasFalhadas));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]  // quinto envio falhou: o teto (5) fecha a notificação em failed
    [InlineData(6, true)]
    public void Deve_EncerrarComoFalha_Quando_TetoDeTentativasForAtingido(int tentativas, bool esperado)
    {
        Assert.Equal(esperado, Politica().IsPermanentlyFailed(tentativas));
    }

    [Fact]
    public void Deve_RecusarPolitica_Quando_ParametrosForemInvalidos()
    {
        var escada = new[] { TimeSpan.FromMinutes(1) };

        Assert.Throws<InvalidOperationException>(() => new EmailDeliveryPolicy(0, escada));
        Assert.Throws<InvalidOperationException>(() =>
            new EmailDeliveryPolicy(EmailDeliveryPolicy.TetoTentativasMaximo + 1, escada));
        Assert.Throws<InvalidOperationException>(() => new EmailDeliveryPolicy(5, Array.Empty<TimeSpan>()));
        Assert.Throws<InvalidOperationException>(() =>
            new EmailDeliveryPolicy(5, new[] { TimeSpan.Zero }));
        Assert.Throws<InvalidOperationException>(() =>
            new EmailDeliveryPolicy(5, new[] { TimeSpan.FromMinutes(-1) }));
    }

    [Fact]
    public void Deve_RecusarEspera_Quando_NaoHouver_TentativaFalhadaAnterior()
    {
        Assert.Throws<InvalidOperationException>(() => Politica().NextDelay(0));
    }
}

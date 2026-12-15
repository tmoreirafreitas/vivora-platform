using Vivora.Domain.Identity;
using Vivora.Domain.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// Premissa III (domínio rico) — Identity: as entidades protegem as próprias invariantes
/// na criação (fábrica) e nas transições (rotação, consumo, revogação). Violação por
/// argumento inválido é erro de programação e sai como <see cref="InvariantViolationException"/>
/// (base b do ADR-0008); as condições previsíveis são consultadas por método de consulta
/// (<c>IsExpiredAt</c>, <c>IsAvailableAt</c>) e viram <c>Result</c> no caso de uso.
/// </summary>
public sealed class IdentityDomainTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private const string Hash = "$2a$11$exemploexemploexemploexemploexemploexemploexemploexc";

    private static User CriarUsuario() => User.Create(UserId, "maria@exemplo.com", Hash, "Maria Oliveira");

    private static RefreshToken CriarRefreshAtivo() =>
        RefreshToken.Create(Guid.CreateVersion7(), UserId, "hash-ativo", Agora, Agora.AddDays(30));

    private static PasswordResetToken CriarTokenRecuperacao() =>
        PasswordResetToken.Create(Guid.CreateVersion7(), UserId, "hash-reset", Agora, Agora.AddMinutes(30));

    // ---- User -------------------------------------------------------------

    [Fact]
    public void Deve_NormalizarEmail_QuandoCriarUsuarioComMaiusculasEEspacos()
    {
        var user = User.Create(UserId, "  Maria@Exemplo.COM ", Hash, "Maria Oliveira");

        Assert.Equal("maria@exemplo.com", user.Email);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeUsuario_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            User.Create(Guid.Empty, "maria@exemplo.com", Hash, "Maria Oliveira"));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeUsuario_QuandoEmailForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            User.Create(UserId, "   ", Hash, "Maria Oliveira"));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeUsuario_QuandoHashForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            User.Create(UserId, "maria@exemplo.com", " ", "Maria Oliveira"));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeUsuario_QuandoNomeForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            User.Create(UserId, "maria@exemplo.com", Hash, ""));
    }

    [Fact]
    public void Deve_TrocarHashDaSenha_QuandoChangePasswordHashChamado()
    {
        var user = CriarUsuario();

        user.ChangePasswordHash("$2a$11$novohashnovohashnovohashnovohashnovohashnovohashno");

        Assert.Equal("$2a$11$novohashnovohashnovohashnovohashnovohashnovohashno", user.PasswordHash);
    }

    [Fact]
    public void Deve_RejeitarTrocaDeHash_QuandoNovoHashForVazio()
    {
        var user = CriarUsuario();

        Assert.Throws<InvariantViolationException>(() => user.ChangePasswordHash(" "));
        Assert.Equal(Hash, user.PasswordHash);
    }

    // ---- Patient / Professional (âncoras de papel) -------------------------

    [Fact]
    public void Deve_CriarPatientComIdDoUsuario_QuandoCreateChamado()
    {
        var patient = Patient.Create(UserId);

        Assert.Equal(UserId, patient.Id);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDePatient_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Patient.Create(Guid.Empty));
    }

    [Fact]
    public void Deve_CriarProfessionalComFusoPadrao_QuandoTimezoneOmitido()
    {
        var professional = Professional.Create(UserId);

        Assert.Equal(UserId, professional.Id);
        Assert.Equal(Professional.DefaultTimezone, professional.Timezone);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeProfessional_QuandoTimezoneForVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Professional.Create(UserId, " "));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeProfessional_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Professional.Create(Guid.Empty));
    }

    [Fact]
    public void Deve_CriarAdminComIdDoUsuario_QuandoCreateChamado()
    {
        var admin = Admin.Create(UserId);

        Assert.Equal(UserId, admin.Id);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeAdmin_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() => Admin.Create(Guid.Empty));
    }

    // ---- RefreshToken ------------------------------------------------------

    [Fact]
    public void Deve_CriarRefreshTokenAtivo_QuandoJanelaValida()
    {
        var token = CriarRefreshAtivo();

        Assert.False(token.IsRevoked);
        Assert.False(token.IsExpiredAt(Agora.AddDays(1)));
        Assert.True(token.IsExpiredAt(Agora.AddDays(30)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRefreshToken_QuandoExpiracaoNaoPosteriorAEmissao()
    {
        Assert.Throws<InvariantViolationException>(() =>
            RefreshToken.Create(Guid.CreateVersion7(), UserId, "hash", Agora, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRefreshToken_QuandoIdentidadeVazia()
    {
        Assert.Throws<InvariantViolationException>(() =>
            RefreshToken.Create(Guid.Empty, UserId, "hash", Agora, Agora.AddDays(1)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRefreshToken_QuandoUsuarioVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            RefreshToken.Create(Guid.CreateVersion7(), Guid.Empty, "hash", Agora, Agora.AddDays(1)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRefreshToken_QuandoHashVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            RefreshToken.Create(Guid.CreateVersion7(), UserId, " ", Agora, Agora.AddDays(1)));
    }

    [Fact]
    public void Deve_RevogarToken_QuandoRevokeAtChamado()
    {
        var token = CriarRefreshAtivo();

        token.RevokeAt(Agora.AddMinutes(5));

        Assert.True(token.IsRevoked);
        Assert.Equal(Agora.AddMinutes(5), token.RevokedAt);
    }

    [Fact]
    public void Deve_ManterPrimeiraRevogacao_QuandoRevokeAtChamadoDuasVezes()
    {
        var token = CriarRefreshAtivo();

        token.RevokeAt(Agora.AddMinutes(5));
        token.RevokeAt(Agora.AddMinutes(9));

        Assert.Equal(Agora.AddMinutes(5), token.RevokedAt);
    }

    [Fact]
    public void Deve_RotarApontandoParaSubstituto_QuandoRotateToChamado()
    {
        var apresentado = CriarRefreshAtivo();
        var substituto = CriarRefreshAtivo();

        apresentado.RotateTo(substituto, Agora.AddMinutes(1));

        Assert.True(apresentado.IsRevoked);
        Assert.Equal(Agora.AddMinutes(1), apresentado.RevokedAt);
        Assert.Equal(substituto.Id, apresentado.ReplacedById);
    }

    [Fact]
    public void Deve_RejeitarRotacao_QuandoTokenJaRevogado()
    {
        var apresentado = CriarRefreshAtivo();
        apresentado.RevokeAt(Agora);

        Assert.Throws<InvariantViolationException>(() =>
            apresentado.RotateTo(CriarRefreshAtivo(), Agora.AddMinutes(1)));
    }

    [Fact]
    public void Deve_RejeitarRotacao_QuandoTokenExpirado()
    {
        var apresentado = CriarRefreshAtivo();

        Assert.Throws<InvariantViolationException>(() =>
            apresentado.RotateTo(CriarRefreshAtivo(), Agora.AddDays(31)));
    }

    [Fact]
    public void Deve_RejeitarRotacao_QuandoSubstitutoEhEleMesmo()
    {
        var apresentado = CriarRefreshAtivo();

        Assert.Throws<InvariantViolationException>(() =>
            apresentado.RotateTo(apresentado, Agora.AddMinutes(1)));
    }

    [Fact]
    public void Deve_RejeitarRotacao_QuandoSubstitutoEhDeOutroUsuario()
    {
        var apresentado = CriarRefreshAtivo();
        var substitutoDeOutro = RefreshToken.Create(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "hash-outro", Agora, Agora.AddDays(30));

        Assert.Throws<InvariantViolationException>(() =>
            apresentado.RotateTo(substitutoDeOutro, Agora.AddMinutes(1)));
    }

    // ---- PasswordResetToken ------------------------------------------------

    [Fact]
    public void Deve_CriarTokenDisponivel_QuandoAbertoEDentroDaJanela()
    {
        var token = CriarTokenRecuperacao();

        Assert.True(token.IsAvailableAt(Agora.AddMinutes(10)));
        Assert.False(token.IsAvailableAt(Agora.AddMinutes(30)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeTokenRecuperacao_QuandoExpiracaoNaoPosteriorACriacao()
    {
        Assert.Throws<InvariantViolationException>(() =>
            PasswordResetToken.Create(Guid.CreateVersion7(), UserId, "hash", Agora, Agora.AddMinutes(-1)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeTokenRecuperacao_QuandoIdentidadeVazia()
    {
        Assert.Throws<InvariantViolationException>(() =>
            PasswordResetToken.Create(Guid.Empty, UserId, "hash", Agora, Agora.AddMinutes(1)));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeTokenRecuperacao_QuandoHashVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            PasswordResetToken.Create(Guid.CreateVersion7(), UserId, " ", Agora, Agora.AddMinutes(1)));
    }

    [Fact]
    public void Deve_ConsumirToken_QuandoConsumeAtChamado()
    {
        var token = CriarTokenRecuperacao();

        token.ConsumeAt(Agora.AddMinutes(3));

        Assert.Equal(Agora.AddMinutes(3), token.UsedAt);
        Assert.False(token.IsAvailableAt(Agora.AddMinutes(4)));
    }

    [Fact]
    public void Deve_RejeitarConsumo_QuandoTokenJaConsumido()
    {
        var token = CriarTokenRecuperacao();
        token.ConsumeAt(Agora.AddMinutes(3));

        Assert.Throws<InvariantViolationException>(() => token.ConsumeAt(Agora.AddMinutes(4)));
    }

    [Fact]
    public void Deve_RejeitarConsumo_QuandoTokenExpirado()
    {
        var token = CriarTokenRecuperacao();

        Assert.Throws<InvariantViolationException>(() => token.ConsumeAt(Agora.AddMinutes(31)));
        Assert.Null(token.UsedAt);
    }

    [Fact]
    public void Deve_InvalidarTokenAberto_QuandoInvalidateAtChamado()
    {
        var token = CriarTokenRecuperacao();

        token.InvalidateAt(Agora.AddMinutes(1));
        token.InvalidateAt(Agora.AddMinutes(2));

        Assert.Equal(Agora.AddMinutes(1), token.UsedAt);
    }
}

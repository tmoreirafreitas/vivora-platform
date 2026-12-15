using Vivora.Domain.Catalog;
using Vivora.Domain.Kernel;
using Vivora.Domain.Profiles;

namespace Vivora.UnitTests;

/// <summary>
/// Premissa III (domínio rico) — Catalog e Profiles: as entidades protegem as próprias
/// invariantes na criação (fábrica). O credenciamento nasce <c>pending</c> com conselho e
/// registro válidos; a especialidade de referência exige código e nome.
/// </summary>
public sealed class ProfilesDomainTests
{
    private static readonly Guid ProfessionalId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    // ---- Specialty (catálogo de referência) --------------------------------

    [Fact]
    public void Deve_CriarEspecialidade_QuandoIdentidadeCodigoENomeValidos()
    {
        var specialty = Specialty.Create(
            Guid.CreateVersion7(), "cardiology", "Cardiologia", true, Agora);

        Assert.Equal("cardiology", specialty.Code);
        Assert.Equal("Cardiologia", specialty.Name);
        Assert.True(specialty.Active);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeEspecialidade_QuandoCodigoForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            Specialty.Create(Guid.CreateVersion7(), " ", "Cardiologia", true, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeEspecialidade_QuandoNomeForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            Specialty.Create(Guid.CreateVersion7(), "cardiology", "", true, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeEspecialidade_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            Specialty.Create(Guid.Empty, "cardiology", "Cardiologia", true, Agora));
    }

    // ---- ProfessionalCredentialing ------------------------------------------

    [Fact]
    public void Deve_CriarCredenciamentoPendente_QuandoConselhoERegistroValidos()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);

        Assert.Equal(ProfessionalId, credentialing.ProfessionalId);
        Assert.Equal(CredentialingStatus.Pending, credentialing.Status);
        Assert.Equal(Agora, credentialing.SubmittedAt);
    }

    [Fact]
    public void Deve_ApararConselhoERegistro_QuandoCreateChamadoComEspacos()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "  CRM ", " 123456 ", Agora);

        Assert.Equal("CRM", credentialing.CouncilName);
        Assert.Equal("123456", credentialing.CouncilRegistration);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeCredenciamento_QuandoConselhoEmBranco()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalCredentialing.Create(ProfessionalId, " ", "123456", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeCredenciamento_QuandoRegistroEmBranco()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalCredentialing.Create(ProfessionalId, "CRM", "", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeCredenciamento_QuandoProfissionalIdVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalCredentialing.Create(Guid.Empty, "CRM", "123456", Agora));
    }

    // ---- CredentialingSubmission --------------------------------------------

    [Fact]
    public void Deve_CriarEnvioDeCredenciamento_QuandoIdentidadeEProfissionalValidos()
    {
        var envioId = Guid.CreateVersion7();

        var envio = CredentialingSubmission.Create(envioId, ProfessionalId, Agora);

        Assert.Equal(envioId, envio.Id);
        Assert.Equal(ProfessionalId, envio.ProfessionalId);
        Assert.Equal(Agora, envio.SubmittedAt);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeEnvio_QuandoProfissionalIdVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingSubmission.Create(Guid.CreateVersion7(), Guid.Empty, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeEnvio_QuandoIdForVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingSubmission.Create(Guid.Empty, ProfessionalId, Agora));
    }

    // ---- ProfessionalSpecialty ----------------------------------------------

    [Fact]
    public void Deve_CriarVinculoComEspecialidade_QuandoIdsValidos()
    {
        var specialtyId = Guid.CreateVersion7();

        var vinculo = ProfessionalSpecialty.Create(ProfessionalId, specialtyId);

        Assert.Equal(ProfessionalId, vinculo.ProfessionalId);
        Assert.Equal(specialtyId, vinculo.SpecialtyId);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeVinculo_QuandoEspecialidadeVazia()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalSpecialty.Create(ProfessionalId, Guid.Empty));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeVinculo_QuandoProfissionalVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalSpecialty.Create(Guid.Empty, Guid.CreateVersion7()));
    }

    // ---- ProfessionalLocation (local único de atendimento) -------------------

    [Fact]
    public void Deve_CriarLocalDeAtendimento_QuandoCidadeInformada()
    {
        var locationId = Guid.CreateVersion7();

        var location = ProfessionalLocation.Create(
            locationId, ProfessionalId, "Rua das Flores, 100", "Campo Grande", "Centro", Agora);

        Assert.Equal(locationId, location.Id);
        Assert.Equal(ProfessionalId, location.ProfessionalId);
        Assert.Equal("Rua das Flores, 100", location.Address);
        Assert.Equal("Campo Grande", location.City);
        Assert.Equal("Centro", location.Region);
        Assert.Equal(Agora, location.CreatedAt);
        Assert.Equal(Agora, location.UpdatedAt);
    }

    [Fact]
    public void Deve_ApararTextosENularOpcionais_QuandoEnderecoERegiaoEstiveremEmBranco()
    {
        var location = ProfessionalLocation.Create(
            Guid.CreateVersion7(), ProfessionalId, "  ", "  Campo Grande ", null, Agora);

        Assert.Null(location.Address);
        Assert.Equal("Campo Grande", location.City);
        Assert.Null(location.Region);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeLocal_QuandoCidadeEmBranco()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalLocation.Create(
                Guid.CreateVersion7(), ProfessionalId, null, "   ", null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeLocal_QuandoIdentidadeVazia()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalLocation.Create(
                Guid.Empty, ProfessionalId, null, "Campo Grande", null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeLocal_QuandoProfissionalVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            ProfessionalLocation.Create(
                Guid.CreateVersion7(), Guid.Empty, null, "Campo Grande", null, Agora));
    }

    [Fact]
    public void Deve_AtualizarLocalDeAtendimento_QuandoNovoLocalInformado()
    {
        var location = ProfessionalLocation.Create(
            Guid.CreateVersion7(), ProfessionalId, "Rua A, 10", "Campo Grande", "Centro", Agora);
        var depois = Agora.AddDays(1);

        location.Update("Av. Afonso Pena, 2000", "Dourados", null, depois);

        Assert.Equal("Av. Afonso Pena, 2000", location.Address);
        Assert.Equal("Dourados", location.City);
        Assert.Null(location.Region);
        Assert.Equal(Agora, location.CreatedAt);
        Assert.Equal(depois, location.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarAtualizacaoDeLocal_QuandoCidadeEmBranco()
    {
        var location = ProfessionalLocation.Create(
            Guid.CreateVersion7(), ProfessionalId, null, "Campo Grande", null, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            location.Update(null, " ", null, Agora.AddDays(1)));
        Assert.Equal("Campo Grande", location.City);
    }

    // ---- Transições do credenciamento (HU-005: análise do administrador) -----

    [Fact]
    public void Deve_AprovarCredenciamentoPendente_QuandoApproveChamado()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        var depois = Agora.AddDays(1);

        credentialing.Approve(depois);

        Assert.Equal(CredentialingStatus.Approved, credentialing.Status);
        Assert.Equal(depois, credentialing.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarCredenciamentoPendente_QuandoRejectChamado()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        var depois = Agora.AddDays(1);

        credentialing.Reject(depois);

        Assert.Equal(CredentialingStatus.Rejected, credentialing.Status);
        Assert.Equal(depois, credentialing.UpdatedAt);
    }

    [Fact]
    public void Deve_NaoAprovarCredenciamentoJaAprovado_QuandoApproveChamadoNovamente()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Approve(Agora.AddDays(1));

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Approve(Agora.AddDays(2)));
        Assert.Equal(CredentialingStatus.Approved, credentialing.Status);
    }

    [Fact]
    public void Deve_NaoRejeitarCredenciamentoJaRejeitado_QuandoRejectChamadoNovamente()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Reject(Agora.AddDays(1));

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Reject(Agora.AddDays(2)));
        Assert.Equal(CredentialingStatus.Rejected, credentialing.Status);
    }

    [Fact]
    public void Deve_ReenviarCredenciamentoRejeitado_QuandoResubmitChamadoComDadosCorrigidos()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Reject(Agora.AddDays(1));
        var reenvio = Agora.AddDays(2);

        credentialing.Resubmit("  CRM-MS ", " 654321-MS ", reenvio);

        Assert.Equal(CredentialingStatus.Pending, credentialing.Status);
        Assert.Equal("CRM-MS", credentialing.CouncilName);
        Assert.Equal("654321-MS", credentialing.CouncilRegistration);
        Assert.Equal(reenvio, credentialing.SubmittedAt);
        Assert.Equal(reenvio, credentialing.UpdatedAt);
    }

    [Fact]
    public void Deve_NaoReenviarCredenciamentoPendente_QuandoResubmitChamado()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Resubmit("CRM-MS", "654321-MS", Agora.AddDays(1)));
        Assert.Equal(CredentialingStatus.Pending, credentialing.Status);
    }

    [Fact]
    public void Deve_NaoReenviarCredenciamentoAprovado_QuandoResubmitChamado()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Approve(Agora.AddDays(1));

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Resubmit("CRM-MS", "654321-MS", Agora.AddDays(2)));
        Assert.Equal(CredentialingStatus.Approved, credentialing.Status);
    }

    [Fact]
    public void Deve_RejeitarReenvio_QuandoConselhoEmBranco()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Reject(Agora.AddDays(1));

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Resubmit(" ", "654321-MS", Agora.AddDays(2)));
        Assert.Equal(CredentialingStatus.Rejected, credentialing.Status);
        Assert.Equal("CRM", credentialing.CouncilName);
    }

    [Fact]
    public void Deve_RejeitarReenvio_QuandoRegistroEmBranco()
    {
        var credentialing = ProfessionalCredentialing.Create(ProfessionalId, "CRM", "123456", Agora);
        credentialing.Reject(Agora.AddDays(1));

        Assert.Throws<InvariantViolationException>(() =>
            credentialing.Resubmit("CRM-MS", "", Agora.AddDays(2)));
        Assert.Equal(CredentialingStatus.Rejected, credentialing.Status);
        Assert.Equal("123456", credentialing.CouncilRegistration);
    }

    // ---- CredentialingReview (análise append-only, HU-005) ------------------

    private static readonly Guid AdminId = Guid.CreateVersion7();

    [Fact]
    public void Deve_CriarRevisaoDeAprovacao_QuandoAdminEProfissionalIdentificados()
    {
        var reviewId = Guid.CreateVersion7();

        var review = CredentialingReview.Create(
            reviewId, ProfessionalId, AdminId, CredentialingDecision.Approved, null, Agora);

        Assert.Equal(reviewId, review.Id);
        Assert.Equal(ProfessionalId, review.ProfessionalId);
        Assert.Equal(AdminId, review.ReviewerAdminId);
        Assert.Equal(CredentialingDecision.Approved, review.Decision);
        Assert.Null(review.Reason);
        Assert.Equal(Agora, review.DecidedAt);
    }

    [Fact]
    public void Deve_CriarRevisaoDeRejeicaoComMotivoAparado_QuandoMotivoInformado()
    {
        var review = CredentialingReview.Create(
            Guid.CreateVersion7(), ProfessionalId, AdminId,
            CredentialingDecision.Rejected, "  Registro ilegível no conselho.  ", Agora);

        Assert.Equal(CredentialingDecision.Rejected, review.Decision);
        Assert.Equal("Registro ilegível no conselho.", review.Reason);
    }

    [Fact]
    public void Deve_IgnorarMotivo_QuandoDecisaoForAprovacao()
    {
        var review = CredentialingReview.Create(
            Guid.CreateVersion7(), ProfessionalId, AdminId,
            CredentialingDecision.Approved, "parecer qualquer", Agora);

        Assert.Null(review.Reason);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisaoDeRejeicao_QuandoMotivoEmBranco()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.CreateVersion7(), ProfessionalId, AdminId,
                CredentialingDecision.Rejected, "   ", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisaoDeRejeicao_QuandoMotivoExcedeLimite()
    {
        var motivoLongo = new string('a', CredentialingReview.MaxReasonLength + 1);

        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.CreateVersion7(), ProfessionalId, AdminId,
                CredentialingDecision.Rejected, motivoLongo, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisao_QuandoDecisaoDesconhecida()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.CreateVersion7(), ProfessionalId, AdminId, "banana", null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisao_QuandoAdminVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.CreateVersion7(), ProfessionalId, Guid.Empty,
                CredentialingDecision.Approved, null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisao_QuandoProfissionalVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.CreateVersion7(), Guid.Empty, AdminId,
                CredentialingDecision.Approved, null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeRevisao_QuandoIdVazio()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CredentialingReview.Create(
                Guid.Empty, ProfessionalId, AdminId,
                CredentialingDecision.Approved, null, Agora));
    }
}

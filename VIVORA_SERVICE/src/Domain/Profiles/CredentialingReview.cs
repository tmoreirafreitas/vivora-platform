using Vivora.Domain.Kernel;

namespace Vivora.Domain.Profiles;

/// <summary>
/// Análise de credenciamento (DER §1.8): linha de histórico append-only por ato do
/// administrador — aprovar ou rejeitar um envio, com autor e, na rejeição, o motivo. Nunca
/// se edita nem se apaga uma análise: a correção do cadastro é um novo envio
/// (<see cref="ProfessionalCredentialing.Resubmit"/>) e uma nova análise sobre ele. A
/// rejeição sem motivo é recusada aqui e pelo CHECK do banco
/// (ck_credentialing_reviews_rejection_reason); a aprovação ignora o motivo — o motivo é
/// comunicação ao profissional sobre o que corrigir, não parecer da aprovação.
/// </summary>
public sealed class CredentialingReview
{
    /// <summary>Teto do motivo da rejeição (HU-005): a borda valida o mesmo limite.</summary>
    public const int MaxReasonLength = 500;

    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    /// <summary>FK para professionals(id) — o credenciamento analisado.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>FK para admins(id) — só conta de administrador registra análise (HU-005 AC6).</summary>
    public Guid ReviewerAdminId { get; private set; }

    /// <summary>approved ou rejected (<see cref="CredentialingDecision"/>).</summary>
    public string Decision { get; private set; } = string.Empty;

    /// <summary>Motivo exigido ao profissional na rejeição; nulo na aprovação.</summary>
    public string? Reason { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private CredentialingReview()
    {
    }

    /// <summary>
    /// Fábrica da análise: exige identidade, profissional e administrador identificados e
    /// decisão conhecida. Rejeição exige motivo aparado não vazio dentro do teto; aprovação
    /// grava motivo nulo mesmo se um for passado. Argumento inválido é erro de programação —
    /// a borda já validou formato e o caso de uso já conferiu o estado — e sai como violação
    /// de invariante (base b do ADR-0008).
    /// </summary>
    public static CredentialingReview Create(
        Guid id,
        Guid professionalId,
        Guid reviewerAdminId,
        string decision,
        string? reason,
        DateTimeOffset decidedAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("A análise de credenciamento precisa de identidade não vazia.");

        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("A análise de credenciamento precisa do profissional identificado.");

        if (reviewerAdminId == Guid.Empty)
            throw new InvariantViolationException("A análise de credenciamento precisa do administrador identificado.");

        if (decision is not (CredentialingDecision.Approved or CredentialingDecision.Rejected))
            throw new InvariantViolationException("A análise de credenciamento precisa de decisão conhecida (approved ou rejected).");

        string? motivo = null;
        if (decision == CredentialingDecision.Rejected)
        {
            motivo = (reason ?? string.Empty).Trim();
            if (motivo.Length == 0)
                throw new InvariantViolationException("A rejeição de credenciamento precisa do motivo informado ao profissional.");

            if (motivo.Length > MaxReasonLength)
                throw new InvariantViolationException("O motivo da rejeição excede o tamanho máximo.");
        }

        return new CredentialingReview
        {
            Id = id,
            ProfessionalId = professionalId,
            ReviewerAdminId = reviewerAdminId,
            Decision = decision,
            Reason = motivo,
            DecidedAt = decidedAt,
        };
    }
}

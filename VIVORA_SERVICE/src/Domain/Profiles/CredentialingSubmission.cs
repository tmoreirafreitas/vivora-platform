using Vivora.Domain.Kernel;

namespace Vivora.Domain.Profiles;

/// <summary>
/// Envio de credenciamento (DER §1.7): linha de histórico append-only por ato de submissão —
/// o cadastro inicial grava o primeiro envio; reenvios (HU-005) acrescentam linhas. Um envio
/// por instante: ux_credentialing_submissions_once (professional_id, submitted_at).
/// </summary>
public sealed class CredentialingSubmission
{
    /// <summary>v7 ordenado no tempo gerado pela aplicação (Guid.CreateVersion7); o DEFAULT do banco é gen_random_uuid() como rede de segurança.</summary>
    public Guid Id { get; private set; }

    /// <summary>FK para professionals(id) — âncora de Identity, lida por contrato entre módulos (ADR-0001 R1/R7).</summary>
    public Guid ProfessionalId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private CredentialingSubmission()
    {
    }

    /// <summary>Fábrica do envio: exige identidade do envio e do profissional.</summary>
    public static CredentialingSubmission Create(Guid id, Guid professionalId, DateTimeOffset submittedAt)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O envio de credenciamento precisa de identidade não vazia.");

        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O envio de credenciamento precisa do profissional identificado.");

        return new CredentialingSubmission
        {
            Id = id,
            ProfessionalId = professionalId,
            SubmittedAt = submittedAt,
        };
    }
}

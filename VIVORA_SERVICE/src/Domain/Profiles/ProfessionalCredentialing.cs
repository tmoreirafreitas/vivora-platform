using Vivora.Domain.Kernel;

namespace Vivora.Domain.Profiles;

/// <summary>
/// Credenciamento do profissional (DER §1.4): o conjunto que o administrador valida — nome do
/// conselho, registro e situação do cadastro. 1:1 com professionals por construção (a PK é a
/// FK). O motivo da rejeição NÃO mora aqui: mora em credentialing_reviews.reason (HU-005) —
/// manter cópia da última rejeição seria regra duplicada. Sem unicidade de (conselho, registro)
/// nesta HU: decisão do usuário em 2026-12-10 (pendência P2 do DER segue aberta).
/// O nascimento é só pela fábrica, que protege conselho e registro não vazios (aparados) e
/// faz o credenciamento nascer sempre <c>pending</c>. As transições de status são
/// comportamentos desta entidade (HU-005): aprovar e rejeitar só valem de <c>pending</c>
/// (ato do administrador, registrado em <see cref="CredentialingReview"/>), e reenviar só
/// vale de <c>rejected</c> — o caso de uso confere o estado antes e responde com Result;
/// chamar a transição com o estado errado é erro de programação.
/// </summary>
public sealed class ProfessionalCredentialing
{
    /// <summary>Mesmo id do profissional correspondente (PK compartilhada — 1:1 por construção).</summary>
    public Guid ProfessionalId { get; private set; }

    public string CouncilName { get; private set; } = string.Empty;

    public string CouncilRegistration { get; private set; } = string.Empty;

    public string Status { get; private set; } = CredentialingStatus.Pending;

    /// <summary>Início do ciclo de análise vigente; reenvio atualiza (HU-005).</summary>
    public DateTimeOffset SubmittedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private ProfessionalCredentialing()
    {
    }

    /// <summary>
    /// Fábrica do credenciamento submetido: exige profissional identificado e conselho e
    /// registro não vazios (aparados nas bordas, como o cadastro sempre fez). Argumento
    /// inválido é erro de programação — a borda já exigiu não vazio — e sai como violação
    /// de invariante (base b do ADR-0008).
    /// </summary>
    public static ProfessionalCredentialing Create(
        Guid professionalId, string councilName, string councilRegistration, DateTimeOffset submittedAt)
    {
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O credenciamento precisa do profissional identificado.");

        var council = (councilName ?? string.Empty).Trim();
        if (council.Length == 0)
            throw new InvariantViolationException("O credenciamento precisa do nome do conselho.");

        var registration = (councilRegistration ?? string.Empty).Trim();
        if (registration.Length == 0)
            throw new InvariantViolationException("O credenciamento precisa do registro no conselho.");

        return new ProfessionalCredentialing
        {
            ProfessionalId = professionalId,
            CouncilName = council,
            CouncilRegistration = registration,
            Status = CredentialingStatus.Pending,
            SubmittedAt = submittedAt,
        };
    }

    /// <summary>
    /// Aprova o cadastro em análise: só de <c>pending</c>. A publicação do perfil na busca é
    /// derivada deste status (R09) — aprovar não escreve em nenhum outro lugar.
    /// </summary>
    public void Approve(DateTimeOffset decidedAt)
    {
        EnsurePending();
        Status = CredentialingStatus.Approved;
        UpdatedAt = decidedAt;
    }

    /// <summary>
    /// Rejeita o cadastro em análise: só de <c>pending</c>. O motivo ao profissional não mora
    /// aqui — é registrado na análise (<see cref="CredentialingReview"/>) pelo caso de uso.
    /// </summary>
    public void Reject(DateTimeOffset decidedAt)
    {
        EnsurePending();
        Status = CredentialingStatus.Rejected;
        UpdatedAt = decidedAt;
    }

    /// <summary>
    /// Reenvia o cadastro rejeitado com conselho e registro corrigidos: só de <c>rejected</c>.
    /// Volta a <c>pending</c> e o novo envio abre um novo ciclo de análise (o histórico de
    /// envios é do caso de uso, que grava a linha append-only na mesma transação).
    /// </summary>
    public void Resubmit(string councilName, string councilRegistration, DateTimeOffset submittedAt)
    {
        if (Status != CredentialingStatus.Rejected)
            throw new InvariantViolationException("Só um credenciamento rejeitado pode ser reenviado para nova análise.");

        var council = (councilName ?? string.Empty).Trim();
        if (council.Length == 0)
            throw new InvariantViolationException("O credenciamento precisa do nome do conselho.");

        var registration = (councilRegistration ?? string.Empty).Trim();
        if (registration.Length == 0)
            throw new InvariantViolationException("O credenciamento precisa do registro no conselho.");

        CouncilName = council;
        CouncilRegistration = registration;
        Status = CredentialingStatus.Pending;
        SubmittedAt = submittedAt;
        UpdatedAt = submittedAt;
    }

    /// <summary>
    /// Guarda das transições do administrador: analisar duas vezes o mesmo ciclo é erro de
    /// programação — o caso de uso responde antes com o resultado tipado.
    /// </summary>
    private void EnsurePending()
    {
        if (Status != CredentialingStatus.Pending)
            throw new InvariantViolationException("Só um credenciamento pendente pode ser analisado pelo administrador.");
    }
}

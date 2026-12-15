using Vivora.Domain.Kernel;

namespace Vivora.Domain.Clinical;

/// <summary>
/// Registro de atendimento (DER §3.1): o texto livre que o profissional escreve sobre uma
/// consulta realizada — o que foi avaliado, combinado e conduzido. Nasce da consulta
/// concluída (HU-009 → HU-012 AC1), é único por consulta no banco
/// (<c>ux_clinical_notes_appointment</c>) e só a versão atual existe: a edição do autor
/// atualiza o conteúdo no lugar, sem histórico de versões (HU-012 AC3). É dado clínico
/// sensível (LGPD): nunca entra em log (Premissa VI) e o acesso é autorizado pelo vínculo
/// de atendimento no caso de uso, nunca aqui.
/// </summary>
public sealed class ClinicalNote
{
    /// <summary>Teto defensivo do texto livre (decisão HU-012): nota clínica cabe sem apertar payload.</summary>
    public const int MaxContentLength = 10_000;

    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    /// <summary>Autor do registro (HU-012 AC5): é quem responde pela autoria na leitura do prontuário.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Consulta realizada que origina o registro; um registro por consulta.</summary>
    public Guid AppointmentId { get; private set; }

    /// <summary>Texto livre já aparado (trim na fábrica e na edição); nunca em branco no banco.</summary>
    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private ClinicalNote()
    {
    }

    /// <summary>
    /// Fábrica do registro de atendimento: paciente, autor e consulta identificados e
    /// distintos, conteúdo não branco dentro do teto — o texto sai aparado e os instantes
    /// normalizados para UTC.
    /// </summary>
    public static ClinicalNote Create(
        Guid id, Guid patientId, Guid professionalId, Guid appointmentId, string content, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O registro de atendimento precisa de identidade não vazia.");
        if (patientId == Guid.Empty)
            throw new InvariantViolationException("O registro de atendimento precisa do paciente identificado.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O registro de atendimento precisa do profissional identificado.");
        if (appointmentId == Guid.Empty)
            throw new InvariantViolationException("O registro de atendimento precisa da consulta de origem identificada.");
        if (patientId == professionalId)
            throw new InvariantViolationException("Paciente e autor de um registro de atendimento precisam ser contas distintas.");

        var instante = now.ToUniversalTime();
        return new ClinicalNote
        {
            Id = id,
            PatientId = patientId,
            ProfessionalId = professionalId,
            AppointmentId = appointmentId,
            Content = ValidarConteudo(content),
            CreatedAt = instante,
            UpdatedAt = instante,
        };
    }

    /// <summary>
    /// Edita o conteúdo em nome do autor (HU-012 AC3): só quem registrou edita — a guarda é
    /// defesa de invariante; o fluxo esperado pré-confere e responde o 404 do caso de uso.
    /// A versão anterior não sobrevive: a leitura comum passa a ver a mais recente.
    /// </summary>
    public void UpdateContent(Guid authorId, string content, DateTimeOffset now)
    {
        if (authorId != ProfessionalId)
            throw new InvariantViolationException("Só o autor do registro pode editá-lo.");

        Content = ValidarConteudo(content);
        UpdatedAt = now.ToUniversalTime();
    }

    private static string ValidarConteudo(string content)
    {
        var aparado = content?.Trim() ?? string.Empty;
        if (aparado.Length == 0)
            throw new InvariantViolationException("O registro de atendimento precisa de conteúdo.");
        if (aparado.Length > MaxContentLength)
            throw new InvariantViolationException(
                $"O registro de atendimento excede o máximo de {MaxContentLength} caracteres.");

        return aparado;
    }
}

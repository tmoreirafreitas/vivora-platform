using Vivora.Domain.Kernel;

namespace Vivora.Domain.Clinical;

/// <summary>
/// Pedido de exames (DER §3.2): o que o profissional pede para investigar no acompanhamento
/// de um paciente que atende — exame(s) em texto livre e instruções opcionais, sem catálogo
/// de exames (HU-014). Pode nascer a qualquer momento do vínculo, avulso ou vinculado a um
/// atendimento realizado (HU-015 AC4) — o vínculo nasce com o pedido e não muda na edição;
/// entra no prontuário ao lado dos registros de atendimento, identificado
/// pelo autor e pela data. Só a versão atual existe: a edição do autor substitui os textos
/// no lugar. É dado clínico sensível (LGPD): nunca entra em log (Premissa VI) e o acesso é
/// autorizado pelo vínculo de atendimento no caso de uso, nunca aqui.
/// </summary>
public sealed class ExamRequest
{
    /// <summary>Teto do texto de exames (decisão HU-014): cabe uma lista longa de exames.</summary>
    public const int MaxExamsLength = 2_000;

    /// <summary>Teto das instruções (decisão HU-014): cabe um preparo detalhado.</summary>
    public const int MaxInstructionsLength = 4_000;

    public Guid Id { get; private set; }

    public Guid PatientId { get; private set; }

    /// <summary>Autor do pedido (HU-014 AC1): identificado na leitura do prontuário.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Atendimento de origem (HU-015 AC4); nulo no pedido avulso.</summary>
    public Guid? AppointmentId { get; private set; }

    /// <summary>Exame(s) pedidos, já aparados; nunca em branco no banco.</summary>
    public string ExamsText { get; private set; } = string.Empty;

    /// <summary>Instruções ao paciente, aparadas; nulas quando ausentes ou em branco.</summary>
    public string? InstructionsText { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    // EF Core materializa pelo construtor parameterless.
    private ExamRequest()
    {
    }

    /// <summary>
    /// Fábrica do pedido de exames: paciente e autor identificados e distintos, exames não
    /// brancos e textos dentro dos tetos — saem aparados e os instantes normalizados para UTC.
    /// </summary>
    public static ExamRequest Create(
        Guid id, Guid patientId, Guid professionalId, string examsText, string? instructionsText, DateTimeOffset now)
    {
        if (id == Guid.Empty)
            throw new InvariantViolationException("O pedido de exames precisa de identidade não vazia.");
        if (patientId == Guid.Empty)
            throw new InvariantViolationException("O pedido de exames precisa do paciente identificado.");
        if (professionalId == Guid.Empty)
            throw new InvariantViolationException("O pedido de exames precisa do profissional identificado.");
        if (patientId == professionalId)
            throw new InvariantViolationException("Paciente e autor de um pedido de exames precisam ser contas distintas.");

        var instante = now.ToUniversalTime();
        return new ExamRequest
        {
            Id = id,
            PatientId = patientId,
            ProfessionalId = professionalId,
            ExamsText = ValidarExames(examsText),
            InstructionsText = ValidarInstrucoes(instructionsText),
            CreatedAt = instante,
            UpdatedAt = instante,
        };
    }

    /// <summary>
    /// Fábrica do pedido vinculado a um atendimento (HU-015 AC4): as mesmas invariantes do
    /// pedido avulso, mais a consulta de origem identificada. Que a consulta seja realizada e
    /// do mesmo par é regra cross-agregado — conferida pelo caso de uso, nunca aqui.
    /// </summary>
    public static ExamRequest CreateForAppointment(
        Guid id, Guid patientId, Guid professionalId, Guid appointmentId,
        string examsText, string? instructionsText, DateTimeOffset now)
    {
        if (appointmentId == Guid.Empty)
            throw new InvariantViolationException("O pedido vinculado a um atendimento precisa da consulta identificada.");

        var pedido = Create(id, patientId, professionalId, examsText, instructionsText, now);
        pedido.AppointmentId = appointmentId;
        return pedido;
    }

    /// <summary>
    /// Edita exames e instruções em nome do autor (HU-014): só quem pediu edita — a guarda é
    /// defesa de invariante; o fluxo esperado pré-confere e responde o 404 do caso de uso.
    /// </summary>
    public void UpdateContent(Guid authorId, string examsText, string? instructionsText, DateTimeOffset now)
    {
        if (authorId != ProfessionalId)
            throw new InvariantViolationException("Só o autor do pedido de exames pode editá-lo.");

        ExamsText = ValidarExames(examsText);
        InstructionsText = ValidarInstrucoes(instructionsText);
        UpdatedAt = now.ToUniversalTime();
    }

    /// <summary>Exames aparados dentro do teto; nulo ou em branco é inválido.</summary>
    public static bool IsValidExams(string? examsText)
    {
        var aparado = examsText?.Trim() ?? string.Empty;
        return aparado.Length > 0 && aparado.Length <= MaxExamsLength;
    }

    /// <summary>Instruções aparadas dentro do teto; ausentes são válidas.</summary>
    public static bool IsValidInstructions(string? instructionsText) =>
        (instructionsText?.Trim().Length ?? 0) <= MaxInstructionsLength;

    private static string ValidarExames(string examsText)
    {
        if (!IsValidExams(examsText))
            throw new InvariantViolationException(
                $"O pedido de exames precisa dos exames, com até {MaxExamsLength} caracteres.");

        return examsText.Trim();
    }

    private static string? ValidarInstrucoes(string? instructionsText)
    {
        if (!IsValidInstructions(instructionsText))
            throw new InvariantViolationException(
                $"As instruções do pedido de exames excedem o máximo de {MaxInstructionsLength} caracteres.");

        var aparado = instructionsText?.Trim();
        return string.IsNullOrEmpty(aparado) ? null : aparado;
    }
}

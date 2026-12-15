using Vivora.Domain.Clinical;
using Vivora.Domain.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// HU-014 — Clinical (domínio rico): o pedido de exames nasce para um paciente com autor
/// identificado, exames em texto livre obrigatório (até 2.000) e instruções opcionais (até
/// 4.000), ambos aparados (DER §3.2); só o autor edita, e a edição substitui no lugar.
/// </summary>
public sealed class ExamRequestDomainTests
{
    private static readonly Guid PatientId = Guid.CreateVersion7();
    private static readonly Guid ProfessionalId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Deve_NascerComTextosAparados_QuandoIdentidadesEExamesValidos()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            "  Hemograma completo; glicemia de jejum.  ", "  Jejum de 8 horas.  ", Agora);

        Assert.Equal(PatientId, pedido.PatientId);
        Assert.Equal(ProfessionalId, pedido.ProfessionalId);
        Assert.Equal("Hemograma completo; glicemia de jejum.", pedido.ExamsText);
        Assert.Equal("Jejum de 8 horas.", pedido.InstructionsText);
        Assert.Equal(Agora, pedido.CreatedAt);
        Assert.Equal(Agora, pedido.UpdatedAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_GuardarInstrucoesNulas_QuandoInstrucoesAusentesOuEmBranco(string? instrucoes)
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", instrucoes, Agora);

        Assert.Null(pedido.InstructionsText);
    }

    [Fact]
    public void Deve_NormalizarInstantesParaUtc_QuandoCriadoComOffsetDeFuso()
    {
        var agoraComOffset = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(-3));

        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", null, agoraComOffset);

        Assert.Equal(TimeSpan.Zero, pedido.CreatedAt.Offset);
        Assert.Equal(Agora, pedido.CreatedAt);
    }

    [Fact]
    public void Deve_NascerSemConsultaDeOrigem_QuandoCriadoAvulso()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", null, Agora);

        Assert.Null(pedido.AppointmentId);
    }

    [Fact]
    public void Deve_GuardarConsultaDeOrigem_QuandoCriadoParaUmAtendimento()
    {
        var consultaId = Guid.CreateVersion7();

        var pedido = ExamRequest.CreateForAppointment(
            Guid.CreateVersion7(), PatientId, ProfessionalId, consultaId, "  Hemograma.  ", null, Agora);

        Assert.Equal(consultaId, pedido.AppointmentId);
        Assert.Equal("Hemograma.", pedido.ExamsText);
        Assert.Equal(PatientId, pedido.PatientId);
    }

    [Fact]
    public void Deve_RejeitarCriacaoParaAtendimento_QuandoConsultaDeOrigemVazia()
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.CreateForAppointment(
            Guid.CreateVersion7(), PatientId, ProfessionalId, Guid.Empty, "Hemograma.", null, Agora));
    }

    [Fact]
    public void Deve_PreservarConsultaDeOrigem_QuandoAutorEditaOPedido()
    {
        var consultaId = Guid.CreateVersion7();
        var pedido = ExamRequest.CreateForAppointment(
            Guid.CreateVersion7(), PatientId, ProfessionalId, consultaId, "Hemograma.", null, Agora);

        pedido.UpdateContent(ProfessionalId, "Glicemia.", null, Agora.AddHours(1));

        Assert.Equal(consultaId, pedido.AppointmentId);
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoAlgumaIdentidadeEstaVazia()
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.Empty, PatientId, ProfessionalId, "Hemograma.", null, Agora));
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), Guid.Empty, ProfessionalId, "Hemograma.", null, Agora));
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, Guid.Empty, "Hemograma.", null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoPacienteEAutorSaoAMesmaConta()
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, PatientId, "Hemograma.", null, Agora));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_RejeitarCriacao_QuandoExamesEmBranco(string? exames)
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, exames!, null, Agora));
    }

    [Fact]
    public void Deve_AceitarExamesEInstrucoesNoLimite_QuandoTextosNoTetoExato()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            new string('e', ExamRequest.MaxExamsLength),
            new string('i', ExamRequest.MaxInstructionsLength), Agora);

        Assert.Equal(2_000, pedido.ExamsText.Length);
        Assert.Equal(4_000, pedido.InstructionsText!.Length);
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoExamesExcedemOTeto()
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            new string('e', ExamRequest.MaxExamsLength + 1), null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoInstrucoesExcedemOTeto()
    {
        Assert.Throws<InvariantViolationException>(() => ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.",
            new string('i', ExamRequest.MaxInstructionsLength + 1), Agora));
    }

    [Fact]
    public void Deve_SubstituirTextosNoLugar_QuandoAutorEdita()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", "Jejum.", Agora);
        var depois = Agora.AddHours(2);

        pedido.UpdateContent(ProfessionalId, "  Hemograma e TSH.  ", "   ", depois);

        Assert.Equal("Hemograma e TSH.", pedido.ExamsText);
        Assert.Null(pedido.InstructionsText);
        Assert.Equal(Agora, pedido.CreatedAt);
        Assert.Equal(depois, pedido.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarEdicao_QuandoQuemEditaNaoEOAutor()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", null, Agora);

        Assert.Throws<InvariantViolationException>(() => pedido.UpdateContent(
            Guid.CreateVersion7(), "Outro texto.", null, Agora));
        Assert.Equal("Hemograma.", pedido.ExamsText);
    }

    [Fact]
    public void Deve_RejeitarEdicao_QuandoExamesFicamEmBranco()
    {
        var pedido = ExamRequest.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, "Hemograma.", null, Agora);

        Assert.Throws<InvariantViolationException>(() => pedido.UpdateContent(
            ProfessionalId, "  ", null, Agora));
    }
}

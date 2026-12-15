using Vivora.Domain.Clinical;
using Vivora.Domain.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// HU-012 — Clinical (domínio rico): o registro de atendimento nasce da consulta realizada,
/// com autor, paciente e conteúdo aparado (DER §3.1); só o autor edita, e a edição atualiza o
/// conteúdo no lugar — só a versão atual existe (histórico de versões fora de escopo).
/// </summary>
public sealed class ClinicalNoteDomainTests
{
    private static readonly Guid PatientId = Guid.CreateVersion7();
    private static readonly Guid ProfessionalId = Guid.CreateVersion7();
    private static readonly Guid AppointmentId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Deve_NascerComConteudoAparado_QuandoIdentidadesEConteudoValidos()
    {
        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId,
            "  Paciente avaliado; conduta mantida e retorno combinado.  ", Agora);

        Assert.Equal(PatientId, registro.PatientId);
        Assert.Equal(ProfessionalId, registro.ProfessionalId);
        Assert.Equal(AppointmentId, registro.AppointmentId);
        Assert.Equal("Paciente avaliado; conduta mantida e retorno combinado.", registro.Content);
        Assert.Equal(Agora, registro.CreatedAt);
        Assert.Equal(Agora, registro.UpdatedAt);
    }

    [Fact]
    public void Deve_NormalizarInstantesParaUtc_QuandoCriadoComOffsetDeFuso()
    {
        var agoraComOffset = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(-3));

        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, "Texto válido.", agoraComOffset);

        Assert.Equal(TimeSpan.Zero, registro.CreatedAt.Offset);
        Assert.Equal(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero), registro.CreatedAt);
        Assert.Equal(TimeSpan.Zero, registro.UpdatedAt.Offset);
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoAlgumaIdentidadeEstaVazia()
    {
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.Empty, PatientId, ProfessionalId, AppointmentId, "Texto válido.", Agora));
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), Guid.Empty, ProfessionalId, AppointmentId, "Texto válido.", Agora));
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, Guid.Empty, AppointmentId, "Texto válido.", Agora));
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, Guid.Empty, "Texto válido.", Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoPacienteEProfissionalSaoAMesmaConta()
    {
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, PatientId, AppointmentId, "Texto válido.", Agora));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n ")]
    public void Deve_RejeitarCriacao_QuandoConteudoEmBranco(string conteudo)
    {
        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, conteudo, Agora));
    }

    [Fact]
    public void Deve_AceitarCriacaoNoLimiteMaximoDeConteudo_QuandoTemExatamenteOMaximo()
    {
        var conteudo = new string('a', ClinicalNote.MaxContentLength);

        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, conteudo, Agora);

        Assert.Equal(ClinicalNote.MaxContentLength, registro.Content.Length);
    }

    [Fact]
    public void Deve_RejeitarCriacao_QuandoConteudoAcimaDoMaximo()
    {
        var conteudo = new string('a', ClinicalNote.MaxContentLength + 1);

        Assert.Throws<InvariantViolationException>(() => ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, conteudo, Agora));
    }

    [Fact]
    public void Deve_AtualizarConteudoEADataDeAtualizacao_QuandoAutorEdita()
    {
        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, "Texto original.", Agora);
        var editadoEm = Agora.AddHours(2);

        registro.UpdateContent(ProfessionalId, "  Texto corrigido pelo autor.  ", editadoEm);

        Assert.Equal("Texto corrigido pelo autor.", registro.Content);
        Assert.Equal(Agora, registro.CreatedAt);
        Assert.Equal(editadoEm, registro.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarEdicao_QuandoAutorNaoEQuemRegistrou()
    {
        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, "Texto original.", Agora);

        Assert.Throws<InvariantViolationException>(
            () => registro.UpdateContent(Guid.CreateVersion7(), "Texto de outro.", Agora.AddHours(1)));
        Assert.Equal("Texto original.", registro.Content);
        Assert.Equal(Agora, registro.UpdatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Deve_RejeitarEdicao_QuandoConteudoEmBranco(string conteudo)
    {
        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, "Texto original.", Agora);

        Assert.Throws<InvariantViolationException>(
            () => registro.UpdateContent(ProfessionalId, conteudo, Agora.AddHours(1)));
        Assert.Equal("Texto original.", registro.Content);
    }

    [Fact]
    public void Deve_RejeitarEdicao_QuandoConteudoAcimaDoMaximo()
    {
        var registro = ClinicalNote.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, AppointmentId, "Texto original.", Agora);
        var conteudo = new string('a', ClinicalNote.MaxContentLength + 1);

        Assert.Throws<InvariantViolationException>(
            () => registro.UpdateContent(ProfessionalId, conteudo, Agora.AddHours(1)));
        Assert.Equal("Texto original.", registro.Content);
    }
}

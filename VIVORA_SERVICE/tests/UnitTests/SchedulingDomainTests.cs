using Vivora.Domain.Kernel;
using Vivora.Domain.Scheduling;

namespace Vivora.UnitTests;

/// <summary>
/// HU-008 — Scheduling (domínio rico): a consulta nasce agendada com o intervalo absoluto e a
/// duração congelada no ato (ADR-0006 item 2), normalizada para UTC, e só existe com paciente e
/// profissional distintos e identificados; o vínculo de atendimento nasce do par paciente–profissional
/// (DER §2.5) sem estado próprio — é permanente por construção (sem status, sem edição).
/// </summary>
public sealed class SchedulingDomainTests
{
    private static readonly Guid PatientId = Guid.CreateVersion7();
    private static readonly Guid ProfessionalId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Inicio = new(2026, 12, 14, 11, 0, 0, TimeSpan.Zero);

    // ---- Appointment ----------------------------------------------------------------

    [Fact]
    public void Deve_NascerAgendada_QuandoIntervaloEDuracaoCongeladaValidos()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);

        Assert.Equal(PatientId, consulta.PatientId);
        Assert.Equal(ProfessionalId, consulta.ProfessionalId);
        Assert.Equal(Inicio, consulta.StartsAt);
        Assert.Equal(Inicio.AddMinutes(30), consulta.EndsAt);
        Assert.Equal(30, consulta.DurationMinutes);
        Assert.Equal(AppointmentStatus.Scheduled, consulta.Status);
        Assert.Null(consulta.CancelledByUserId);
        Assert.Null(consulta.CancelledAt);
        Assert.Null(consulta.CompletedAt);
        Assert.Equal(Agora, consulta.CreatedAt);
        Assert.Equal(Agora, consulta.UpdatedAt);
    }

    [Fact]
    public void Deve_NormalizarIntervaloParaUtc_QuandoCriadaComOffsetDeFuso()
    {
        var inicioComOffset = new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.FromHours(-3));

        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            inicioComOffset, inicioComOffset.AddMinutes(45), durationMinutes: 45, Agora);

        Assert.Equal(TimeSpan.Zero, consulta.StartsAt.Offset);
        Assert.Equal(new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.Zero), consulta.StartsAt);
        Assert.Equal(TimeSpan.Zero, consulta.EndsAt.Offset);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeConsulta_QuandoFimNaoPosteriorAoInicio()
    {
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio, durationMinutes: 30, Agora));
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(-30), durationMinutes: 30, Agora));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(29)]
    [InlineData(31)]
    public void Deve_RejeitarCriacaoDeConsulta_QuandoDuracaoNaoCongelaOIntervalo(int duracao)
    {
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), duracao, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeConsulta_QuandoIdentificadoresVaziosOuIguais()
    {
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.Empty, PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), 30, Agora));
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), Guid.Empty, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), 30, Agora));
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), PatientId, Guid.Empty,
            Inicio, Inicio.AddMinutes(30), 30, Agora));
        Assert.Throws<InvariantViolationException>(() => Appointment.Create(
            Guid.CreateVersion7(), PatientId, PatientId,
            Inicio, Inicio.AddMinutes(30), 30, Agora));
    }

    [Fact]
    public void Deve_SobreporIntervaloParcial_QuandoConsultaCruzarAConsultaExistente()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), 30, Agora);

        Assert.True(consulta.Overlaps(Inicio.AddMinutes(-15), Inicio.AddMinutes(15)));
        Assert.True(consulta.Overlaps(Inicio.AddMinutes(15), Inicio.AddMinutes(45)));
        Assert.True(consulta.Overlaps(Inicio.AddMinutes(-30), Inicio.AddMinutes(60)));
        Assert.True(consulta.Overlaps(Inicio, Inicio.AddMinutes(30)));
    }

    [Fact]
    public void Deve_NaoSobreporIntervaloEncostado_QuandoPeriodoTocarNaBordaDaConsulta()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), 30, Agora);

        // Intervalo semiaberto [início, fim): terminar às 11:00 e começar às 11:00 não é conflito
        // (a mesma semântica do tstzrange '[)' do DER §5).
        Assert.False(consulta.Overlaps(Inicio.AddMinutes(-30), Inicio));
        Assert.False(consulta.Overlaps(Inicio.AddMinutes(30), Inicio.AddMinutes(60)));
    }

    // ---- Cancel / Complete (HU-009) ---------------------------------------------------

    [Fact]
    public void Deve_CancelarConsultaAgendada_QuandoProfissionalCancela() =>
        CancelarEConferir(PatientId, ProfessionalId, cancelledBy: ProfessionalId);

    [Fact]
    public void Deve_CancelarConsultaAgendada_QuandoPacienteCancela() =>
        CancelarEConferir(PatientId, ProfessionalId, cancelledBy: PatientId);

    private static void CancelarEConferir(Guid patientId, Guid professionalId, Guid cancelledBy)
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), patientId, professionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);

        consulta.Cancel(cancelledBy, Agora.AddHours(2));

        Assert.Equal(AppointmentStatus.Cancelled, consulta.Status);
        Assert.Equal(cancelledBy, consulta.CancelledByUserId);
        Assert.Equal(Agora.AddHours(2), consulta.CancelledAt);
        Assert.Equal(Agora.AddHours(2), consulta.UpdatedAt);
        Assert.Null(consulta.CompletedAt);
        Assert.Equal(Agora, consulta.CreatedAt);
    }

    [Fact]
    public void Deve_NormalizarCancelamentoParaUtc_QuandoAgoraTemOffsetDeFuso()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        var agoraComOffset = new DateTimeOffset(2026, 12, 11, 9, 0, 0, TimeSpan.FromHours(-3));

        consulta.Cancel(ProfessionalId, agoraComOffset);

        Assert.Equal(new DateTimeOffset(2026, 12, 11, 12, 0, 0, TimeSpan.Zero), consulta.CancelledAt);
        Assert.Equal(TimeSpan.Zero, consulta.CancelledAt!.Value.Offset);
        Assert.Equal(consulta.CancelledAt, consulta.UpdatedAt);
    }

    [Fact]
    public void Deve_RejeitarCancelamento_QuandoAutorNaoForParteDaConsulta()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Cancel(Guid.CreateVersion7(), Agora));
        Assert.Throws<InvariantViolationException>(() =>
            consulta.Cancel(Guid.Empty, Agora));
    }

    [Fact]
    public void Deve_RejeitarCancelamento_QuandoConsultaJaEstiverCancelada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.Cancel(ProfessionalId, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Cancel(ProfessionalId, Agora.AddMinutes(5)));
    }

    [Fact]
    public void Deve_RejeitarCancelamento_QuandoConsultaJaEstiverRealizada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.MarkAsCompleted(Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Cancel(ProfessionalId, Agora.AddMinutes(5)));
    }

    [Fact]
    public void Deve_MarcarConsultaComoRealizada_QuandoConsultaAgendada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);

        consulta.MarkAsCompleted(Agora.AddHours(3));

        Assert.Equal(AppointmentStatus.Completed, consulta.Status);
        Assert.Equal(Agora.AddHours(3), consulta.CompletedAt);
        Assert.Equal(Agora.AddHours(3), consulta.UpdatedAt);
        Assert.Null(consulta.CancelledByUserId);
        Assert.Null(consulta.CancelledAt);
        Assert.Equal(Agora, consulta.CreatedAt);
    }

    [Fact]
    public void Deve_RejeitarRealizacao_QuandoConsultaJaEstiverCancelada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.Cancel(ProfessionalId, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.MarkAsCompleted(Agora.AddMinutes(5)));
    }

    [Fact]
    public void Deve_RejeitarRealizacao_QuandoConsultaJaEstiverRealizada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.MarkAsCompleted(Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.MarkAsCompleted(Agora.AddMinutes(5)));
    }

    // ---- Reschedule (HU-010) ----------------------------------------------------------

    [Fact]
    public void Deve_RemarcarConsultaAgendada_QuandoPacienteMoveParaOutroHorario()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        var idOriginal = consulta.Id;
        var novoInicio = Inicio.AddDays(2).AddHours(1);

        consulta.Reschedule(novoInicio, novoInicio.AddMinutes(45), durationMinutes: 45, Agora.AddHours(2));

        Assert.Equal(idOriginal, consulta.Id);
        Assert.Equal(PatientId, consulta.PatientId);
        Assert.Equal(ProfessionalId, consulta.ProfessionalId);
        Assert.Equal(novoInicio, consulta.StartsAt);
        Assert.Equal(novoInicio.AddMinutes(45), consulta.EndsAt);
        Assert.Equal(45, consulta.DurationMinutes);
        Assert.Equal(AppointmentStatus.Scheduled, consulta.Status);
        Assert.Null(consulta.CancelledByUserId);
        Assert.Null(consulta.CancelledAt);
        Assert.Null(consulta.CompletedAt);
        Assert.Equal(Agora, consulta.CreatedAt);
        Assert.Equal(Agora.AddHours(2), consulta.UpdatedAt);
    }

    [Fact]
    public void Deve_NormalizarRemarcacaoParaUtc_QuandoInicioTemOffsetDeFuso()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        var novoInicioComOffset = new DateTimeOffset(2026, 12, 16, 8, 0, 0, TimeSpan.FromHours(-3));

        consulta.Reschedule(
            novoInicioComOffset, novoInicioComOffset.AddMinutes(30), durationMinutes: 30, Agora);

        Assert.Equal(new DateTimeOffset(2026, 12, 16, 11, 0, 0, TimeSpan.Zero), consulta.StartsAt);
        Assert.Equal(TimeSpan.Zero, consulta.StartsAt.Offset);
        Assert.Equal(TimeSpan.Zero, consulta.EndsAt.Offset);
    }

    [Fact]
    public void Deve_RejeitarRemarcacao_QuandoConsultaJaEstiverCancelada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.Cancel(PatientId, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Reschedule(Inicio.AddDays(1), Inicio.AddDays(1).AddMinutes(30), 30, Agora.AddMinutes(5)));
    }

    [Fact]
    public void Deve_RejeitarRemarcacao_QuandoConsultaJaEstiverRealizada()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);
        consulta.MarkAsCompleted(Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Reschedule(Inicio.AddDays(1), Inicio.AddDays(1).AddMinutes(30), 30, Agora.AddMinutes(5)));
    }

    [Fact]
    public void Deve_RejeitarRemarcacao_QuandoIntervaloOuDuracaoIncoerentes()
    {
        var consulta = Appointment.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId,
            Inicio, Inicio.AddMinutes(30), durationMinutes: 30, Agora);

        Assert.Throws<InvariantViolationException>(() =>
            consulta.Reschedule(Inicio.AddDays(1), Inicio.AddDays(1), 30, Agora));
        Assert.Throws<InvariantViolationException>(() =>
            consulta.Reschedule(Inicio.AddDays(1), Inicio.AddDays(1).AddMinutes(30), 45, Agora));
        Assert.Throws<InvariantViolationException>(() =>
            consulta.Reschedule(Inicio.AddDays(1), Inicio.AddDays(1).AddMinutes(30), 0, Agora));
    }

    // ---- CareLink -------------------------------------------------------------------

    [Fact]
    public void Deve_NascerComParEInstante_QuandoVinculoForCriadoNoAgendamento()
    {
        var vinculo = CareLink.Create(
            Guid.CreateVersion7(), PatientId, ProfessionalId, Agora);

        Assert.Equal(PatientId, vinculo.PatientId);
        Assert.Equal(ProfessionalId, vinculo.ProfessionalId);
        Assert.Equal(Agora, vinculo.CreatedAt);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeVinculo_QuandoIdentificadoresVaziosOuIguais()
    {
        Assert.Throws<InvariantViolationException>(() =>
            CareLink.Create(Guid.Empty, PatientId, ProfessionalId, Agora));
        Assert.Throws<InvariantViolationException>(() =>
            CareLink.Create(Guid.CreateVersion7(), Guid.Empty, ProfessionalId, Agora));
        Assert.Throws<InvariantViolationException>(() =>
            CareLink.Create(Guid.CreateVersion7(), PatientId, Guid.Empty, Agora));
        Assert.Throws<InvariantViolationException>(() =>
            CareLink.Create(Guid.CreateVersion7(), PatientId, PatientId, Agora));
    }
}

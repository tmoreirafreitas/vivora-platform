using Vivora.Domain.Availability;
using Vivora.Domain.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// HU-007 — Availability (domínio rico): as entidades protegem as próprias invariantes
/// (duração na faixa física do DER, grade com dia ISO e faixa não vazia, exceção com tipo
/// válido e intervalo não vazio) e a calculadora de horários livres recorta a grade pela
/// duração, subtrai exceções e consultas e interpreta tudo no fuso do profissional
/// (ADR-0006) — cálculo na leitura, sem tabela de slots.
/// </summary>
public sealed class AvailabilityDomainTests
{
    private static readonly Guid ProfessionalId = Guid.CreateVersion7();
    private static readonly DateTimeOffset Agora = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    // 2026-12-14 é segunda-feira; 2026-12-13 é domingo.
    private static readonly DateTimeOffset JanelaSegundaInicio = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset JanelaSegundaFim = new(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);

    // ---- AvailabilitySettings ------------------------------------------------

    [Fact]
    public void Deve_CriarConfiguracao_QuandoDuracaoDentroDaFaixa()
    {
        var settings = AvailabilitySettings.Create(ProfessionalId, 30, Agora);

        Assert.Equal(ProfessionalId, settings.ProfessionalId);
        Assert.Equal(30, settings.AppointmentDurationMinutes);
        Assert.Equal(Agora, settings.CreatedAt);
        Assert.Equal(Agora, settings.UpdatedAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30)]
    [InlineData(481)]
    public void Deve_RejeitarCriacaoDeConfiguracao_QuandoDuracaoForaDeUmA480(int duracao)
    {
        Assert.Throws<InvariantViolationException>(() =>
            AvailabilitySettings.Create(ProfessionalId, duracao, Agora));
    }

    [Fact]
    public void Deve_TrocarDuracaoEMarcarAtualizacao_QuandoNovaDuracaoValida()
    {
        var settings = AvailabilitySettings.Create(ProfessionalId, 30, Agora);
        var depois = Agora.AddDays(1);

        settings.ChangeDuration(45, depois);

        Assert.Equal(45, settings.AppointmentDurationMinutes);
        Assert.Equal(depois, settings.UpdatedAt);
        Assert.Equal(Agora, settings.CreatedAt);
    }

    [Fact]
    public void Deve_ManterDuracaoAnterior_QuandoNovaDuracaoInvalida()
    {
        var settings = AvailabilitySettings.Create(ProfessionalId, 30, Agora);

        Assert.Throws<InvariantViolationException>(() => settings.ChangeDuration(0, Agora.AddDays(1)));
        Assert.Equal(30, settings.AppointmentDurationMinutes);
    }

    // ---- WeeklySchedule -------------------------------------------------------

    [Fact]
    public void Deve_CriarFaixa_QuandoDiaIsoEIntervaloValidos()
    {
        var faixa = WeeklySchedule.Create(
            Guid.CreateVersion7(), ProfessionalId, weekday: 1,
            new TimeOnly(8, 0), new TimeOnly(12, 0), Agora);

        Assert.Equal(ProfessionalId, faixa.ProfessionalId);
        Assert.Equal(1, faixa.Weekday);
        Assert.Equal(new TimeOnly(8, 0), faixa.StartTime);
        Assert.Equal(new TimeOnly(12, 0), faixa.EndTime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Deve_RejeitarCriacaoDeFaixa_QuandoDiaForaDeUmASete(int weekday)
    {
        Assert.Throws<InvariantViolationException>(() => WeeklySchedule.Create(
            Guid.CreateVersion7(), ProfessionalId, weekday,
            new TimeOnly(8, 0), new TimeOnly(9, 0), Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeFaixa_QuandoFimNaoPosteriorAoInicio()
    {
        Assert.Throws<InvariantViolationException>(() => WeeklySchedule.Create(
            Guid.CreateVersion7(), ProfessionalId, weekday: 2,
            new TimeOnly(9, 0), new TimeOnly(9, 0), Agora));
        Assert.Throws<InvariantViolationException>(() => WeeklySchedule.Create(
            Guid.CreateVersion7(), ProfessionalId, weekday: 2,
            new TimeOnly(10, 0), new TimeOnly(9, 0), Agora));
    }

    // ---- AvailabilityException ------------------------------------------------

    [Fact]
    public void Deve_CriarExcecao_QuandoTipoEIntervaloValidosEApararMotivo()
    {
        var inicio = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);
        var excecao = AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.DayOff,
            inicio, inicio.AddDays(1), "  Folga de família  ", Agora);

        Assert.Equal(AvailabilityExceptionType.DayOff, excecao.ExceptionType);
        Assert.Equal(inicio, excecao.StartsAt);
        Assert.Equal("Folga de família", excecao.Reason);
    }

    [Fact]
    public void Deve_TransformarMotivoEmBrancoEmNulo_QuandoCriarExcecao()
    {
        var inicio = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);

        var excecao = AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.Block,
            inicio, inicio.AddHours(2), "   ", Agora);

        Assert.Null(excecao.Reason);
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeExcecao_QuandoTipoDesconhecido()
    {
        var inicio = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);

        Assert.Throws<InvariantViolationException>(() => AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, "vacation",
            inicio, inicio.AddHours(2), null, Agora));
    }

    [Fact]
    public void Deve_RejeitarCriacaoDeExcecao_QuandoIntervaloVazioOuInvertido()
    {
        var inicio = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);

        Assert.Throws<InvariantViolationException>(() => AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.Holiday,
            inicio, inicio, null, Agora));
        Assert.Throws<InvariantViolationException>(() => AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.Holiday,
            inicio, inicio.AddHours(-1), null, Agora));
    }

    [Fact]
    public void Deve_DetectarSobreposicao_QuandoIntervalosSeCruzam()
    {
        var inicio = new DateTimeOffset(2026, 12, 20, 11, 0, 0, TimeSpan.Zero);
        var excecao = AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.DayOff,
            inicio, inicio.AddHours(4), null, Agora);

        Assert.True(excecao.Overlaps(inicio.AddHours(2), inicio.AddHours(3)));
        Assert.True(excecao.Overlaps(inicio.AddHours(-1), inicio.AddMinutes(30)));
        Assert.False(excecao.Overlaps(inicio.AddHours(4), inicio.AddHours(5)));
        Assert.False(excecao.Overlaps(inicio.AddHours(-2), inicio));
    }

    // ---- AvailableSlotsCalculator --------------------------------------------

    [Fact]
    public void Deve_GerarHorariosRecortadosPelaDuracao_QuandoGradeDaSegundaForExpandida()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0)],
            exceptions: [],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal(
            [Utc(14, 11, 0), Utc(14, 11, 30), Utc(14, 12, 0), Utc(14, 12, 30)],
            slots.Select(s => s.StartsAt).ToList());
        Assert.All(slots, slot => Assert.Equal(TimeSpan.FromMinutes(30), slot.EndsAt - slot.StartsAt));
    }

    [Fact]
    public void Deve_DescartarRestoMenorQueDuracao_QuandoFaixaNaoFechaMultiploExato()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 9, 10)],
            exceptions: [],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal([Utc(14, 11, 0), Utc(14, 11, 30)], slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_MapearDomingoComoSete_QuandoExpandirGradeSemanal()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 60,
            schedule: [Faixa(weekday: 7, 9, 0, 10, 0)],
            exceptions: [],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero),
            windowEnd: new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal([Utc(13, 12, 0)], slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_ExcluirHorariosSobreExcecao_QuandoHouverBloqueioPontual()
    {
        var excecao = AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.Block,
            Utc(14, 12, 0), Utc(14, 13, 0), null, Agora);

        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0)],
            exceptions: [excecao],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal([Utc(14, 11, 0), Utc(14, 11, 30)], slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_ExcluirHorariosSobreConsulta_QuandoPeriodoOcupadoSobreporParcialmente()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0)],
            exceptions: [],
            busyPeriods: [(Utc(14, 11, 15), Utc(14, 11, 45))],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal([Utc(14, 12, 0), Utc(14, 12, 30)], slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_RespeitarLimitesDaJanela_QuandoHorarioComecaAntesOuTerminaDepois()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0)],
            exceptions: [],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: Utc(14, 11, 30),
            windowEnd: Utc(14, 12, 30));

        Assert.Equal([Utc(14, 11, 30), Utc(14, 12, 0)], slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_IgnorarHorarioEmHoraInvalidadeDeVerao_QuandoRelogioPularUmaHora()
    {
        // 2026-03-08 em America/New_York: 02:00→03:00 (spring forward); o horário das
        // 02:00 locais não existe e não pode virar slot.
        var novaYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 60,
            schedule: [Faixa(weekday: 7, 1, 0, 4, 0)],
            exceptions: [],
            busyPeriods: [],
            timezone: novaYork,
            windowStart: new DateTimeOffset(2026, 3, 8, 0, 0, 0, TimeSpan.Zero),
            windowEnd: new DateTimeOffset(2026, 3, 9, 0, 0, 0, TimeSpan.Zero));

        Assert.Equal(
            [
                new DateTimeOffset(2026, 3, 8, 6, 0, 0, TimeSpan.Zero),
                new DateTimeOffset(2026, 3, 8, 7, 0, 0, TimeSpan.Zero),
            ],
            slots.Select(s => s.StartsAt).ToList());
    }

    // ── caracterização da varredura (muitos períodos — rede do refactor linear) ───

    [Fact]
    public void Deve_ManterHorariosLivres_QuandoExcecoesParciaisSeAlternamComOsSlots()
    {
        var excecoes = new[]
        {
            Excecao(Utc(14, 11, 30), Utc(14, 12, 0)),
            Excecao(Utc(14, 12, 30), Utc(14, 13, 0)),
            Excecao(Utc(14, 13, 30), Utc(14, 14, 0)),
        };

        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 12, 0)],
            exceptions: excecoes,
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal(
            [Utc(14, 11, 0), Utc(14, 12, 0), Utc(14, 13, 0), Utc(14, 14, 0), Utc(14, 14, 30)],
            slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_IgnorarFaixaCobertaENormalizarOutra_QuandoExcecaoUnicaCobreAManha()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0), Faixa(weekday: 1, 14, 0, 16, 0)],
            exceptions: [Excecao(Utc(14, 11, 0), Utc(14, 13, 0))],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal(
            [Utc(14, 17, 0), Utc(14, 17, 30), Utc(14, 18, 0), Utc(14, 18, 30)],
            slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_ExcluirSlotsDeConsultasEncadeadas_QuandoPeriodosOcupadosSeTocam()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 12, 0)],
            exceptions: [],
            busyPeriods:
            [
                (Utc(14, 11, 0), Utc(14, 11, 30)),
                (Utc(14, 11, 30), Utc(14, 12, 0)),
                (Utc(14, 13, 0), Utc(14, 14, 0)),
            ],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal(
            [Utc(14, 12, 0), Utc(14, 12, 30), Utc(14, 14, 0), Utc(14, 14, 30)],
            slots.Select(s => s.StartsAt).ToList());
    }

    [Fact]
    public void Deve_IgnorarPeriodosForaDaJanela_QuandoExcecaoEConsultaEstiveremLonge()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 1, 8, 0, 10, 0)],
            exceptions: [Excecao(Utc(7, 3, 0), Utc(8, 3, 0))],
            busyPeriods: [(Utc(21, 11, 0), Utc(21, 12, 0))],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Equal(4, slots.Count);
    }

    [Fact]
    public void Deve_RetornarVazio_QuandoProfissionalNaoTemGradeNaJanela()
    {
        var slots = AvailableSlotsCalculator.Calculate(
            durationMinutes: 30,
            schedule: [Faixa(weekday: 3, 8, 0, 10, 0)],
            exceptions: [],
            busyPeriods: [],
            timezone: SaoPaulo,
            windowStart: JanelaSegundaInicio,
            windowEnd: JanelaSegundaFim);

        Assert.Empty(slots);
    }

    // ---- helpers --------------------------------------------------------------

    private static AvailabilityException Excecao(DateTimeOffset inicio, DateTimeOffset fim) =>
        AvailabilityException.Create(
            Guid.CreateVersion7(), ProfessionalId, AvailabilityExceptionType.Block,
            inicio, fim, null, Agora);

    private static WeeklySchedule Faixa(int weekday, int inicioHora, int inicioMinuto, int fimHora, int fimMinuto) =>
        WeeklySchedule.Create(
            Guid.CreateVersion7(), ProfessionalId, weekday,
            new TimeOnly(inicioHora, inicioMinuto), new TimeOnly(fimHora, fimMinuto), Agora);

    private static DateTimeOffset Utc(int dia, int hora, int minuto) =>
        new(2026, 12, dia, hora, minuto, 0, TimeSpan.Zero);
}

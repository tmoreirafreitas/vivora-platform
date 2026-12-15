namespace Vivora.Domain.Availability;

/// <summary>
/// Calcula os horários livres na leitura (ADR-0006 item 4): expande a grade semanal sobre a
/// janela pedida, recorta cada faixa pela duração do atendimento, interpreta o relógio local
/// no fuso IANA do profissional e subtrai exceções pontuais e consultas de pé. Não há tabela
/// de slots materializada — "livre" é derivação pura da intenção persistida. O resto menor
/// que a duração ao fim de uma faixa é descartado (não vira horário parcial), e um instante
/// local que não existe (salto de horário de verão) nunca vira horário.
/// </summary>
/// <remarks>
/// A subtração é uma varredura linear: exceções e consultas chegam ordenadas pelo início e
/// cada lista é percorrida uma única vez, com ponteiro avançado pelos períodos já encerrados
/// — os horários nascem em ordem cronológica, então nenhum período é revisitado por slot.
/// Uma faixa totalmente coberta por um único período é saltada inteira, sem gerar slot algum.
/// O trabalho total é proporcional aos horários da janela (limitada pelo horizonte) mais os
/// períodos que a cruzam — nunca ao produto dos dois.
/// </remarks>
public static class AvailableSlotsCalculator
{
    public static IReadOnlyList<AvailableSlot> Calculate(
        int durationMinutes,
        IReadOnlyList<WeeklySchedule> schedule,
        IReadOnlyList<AvailabilityException> exceptions,
        IReadOnlyList<(DateTimeOffset StartsAt, DateTimeOffset EndsAt)> busyPeriods,
        TimeZoneInfo timezone,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd)
    {
        if (durationMinutes <= 0 || windowEnd <= windowStart)
            return [];

        var duration = TimeSpan.FromMinutes(durationMinutes);
        var exceptionSweep = new PeriodSweep(
            exceptions.OrderBy(e => e.StartsAt).Select(e => (e.StartsAt, e.EndsAt)).ToList());
        var busySweep = new PeriodSweep(busyPeriods.OrderBy(b => b.StartsAt).ToList());
        var firstDate = TimeZoneInfo.ConvertTime(windowStart, timezone).Date;
        var lastDate = TimeZoneInfo.ConvertTime(windowEnd, timezone).Date;
        var slots = new List<AvailableSlot>();

        for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
        {
            foreach (var range in RangesOf(schedule, date))
                CollectRangeSlots(range, date, duration, timezone, exceptionSweep, busySweep, windowStart, windowEnd, slots);
        }

        return slots.OrderBy(slot => slot.StartsAt).ToList();
    }

    /// <summary>Faixas do dia já em ordem de relógio; o dia ISO-8601 vem do calendário (1 = segunda … 7 = domingo).</summary>
    private static IEnumerable<WeeklySchedule> RangesOf(IReadOnlyList<WeeklySchedule> schedule, DateTime date)
    {
        var weekday = ((int)date.DayOfWeek + 6) % 7 + 1;
        return schedule
            .Where(range => range.Weekday == weekday)
            .OrderBy(range => range.StartTime);
    }

    private static void CollectRangeSlots(
        WeeklySchedule range,
        DateTime date,
        TimeSpan duration,
        TimeZoneInfo timezone,
        PeriodSweep exceptions,
        PeriodSweep busyPeriods,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        List<AvailableSlot> slots)
    {
        if (IsFullyCovered(range, date, timezone, exceptions, busyPeriods))
            return;

        var rangeEnd = date.Add(range.EndTime.ToTimeSpan());
        for (var start = date.Add(range.StartTime.ToTimeSpan()); start + duration <= rangeEnd; start += duration)
        {
            var slot = ToSlot(start, duration, timezone);
            if (slot is not null && IsFree(slot, exceptions, busyPeriods, windowStart, windowEnd))
                slots.Add(slot);
        }
    }

    /// <summary>Faixa inteira dentro de um único período (exceção ou consulta): nenhum slot dela nasce.</summary>
    private static bool IsFullyCovered(
        WeeklySchedule range,
        DateTime date,
        TimeZoneInfo timezone,
        PeriodSweep exceptions,
        PeriodSweep busyPeriods)
    {
        var startUtc = LocalToUtc(date.Add(range.StartTime.ToTimeSpan()), timezone);
        var endUtc = LocalToUtc(date.Add(range.EndTime.ToTimeSpan()), timezone);
        return startUtc is not null && endUtc is not null &&
               (exceptions.Covers(startUtc.Value, endUtc.Value) ||
                busyPeriods.Covers(startUtc.Value, endUtc.Value));
    }

    /// <summary>Converte o relógio local ao instante UTC; o início inexistente (salto de verão) não vira instante.</summary>
    private static DateTimeOffset? LocalToUtc(DateTime local, TimeZoneInfo timezone) =>
        timezone.IsInvalidTime(local)
            ? null
            : new DateTimeOffset(
                TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), timezone));

    private static AvailableSlot? ToSlot(DateTime localStart, TimeSpan duration, TimeZoneInfo timezone)
    {
        var startsAt = LocalToUtc(localStart, timezone);
        return startsAt is null ? null : new AvailableSlot(startsAt.Value, startsAt.Value.Add(duration));
    }

    /// <summary>Dentro da janela [início, fim] e sem sobrepor exceção ou consulta de pé (varredura linear).</summary>
    private static bool IsFree(
        AvailableSlot slot,
        PeriodSweep exceptions,
        PeriodSweep busyPeriods,
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd) =>
        slot.StartsAt >= windowStart &&
        slot.EndsAt <= windowEnd &&
        !exceptions.Blocks(slot.StartsAt, slot.EndsAt) &&
        !busyPeriods.Blocks(slot.StartsAt, slot.EndsAt);

    /// <summary>
    /// Ponteiro sobre períodos ordenados pelo início: avança além dos já encerrados em
    /// relação ao slot corrente (os horários são gerados em ordem, então o ponteiro nunca
    /// volta) e confere só os que começam antes do fim do slot.
    /// </summary>
    private sealed class PeriodSweep(IReadOnlyList<(DateTimeOffset StartsAt, DateTimeOffset EndsAt)> periods)
    {
        private int _index;

        public bool Blocks(DateTimeOffset slotStart, DateTimeOffset slotEnd)
        {
            while (_index < periods.Count && periods[_index].EndsAt <= slotStart)
                _index++;

            for (var i = _index; i < periods.Count && periods[i].StartsAt < slotEnd; i++)
            {
                if (slotStart < periods[i].EndsAt)
                    return true;
            }

            return false;
        }

        /// <summary>Algum período contém [start, end] inteiramente — usado uma vez por faixa, sobre listas já limitadas pela janela.</summary>
        public bool Covers(DateTimeOffset start, DateTimeOffset end) =>
            periods.Any(period => period.StartsAt <= start && period.EndsAt >= end);
    }
}

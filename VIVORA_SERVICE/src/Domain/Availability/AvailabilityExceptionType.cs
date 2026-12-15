namespace Vivora.Domain.Availability;

/// <summary>
/// Tipo da exceção pontual de disponibilidade (DER §2.3): coluna text com CHECK de valores —
/// nunca ENUM nativo do Postgres (ADR-0004). Feriado é marcação manual do profissional, nunca
/// automático por região (fora de escopo da HU-007).
/// </summary>
public static class AvailabilityExceptionType
{
    public const string DayOff = "day_off";

    public const string Holiday = "holiday";

    public const string Block = "block";

    /// <summary>Os três tipos aceitos no banco e na borda.</summary>
    public static readonly IReadOnlyList<string> All = [DayOff, Holiday, Block];

    public static bool IsValid(string? type) => type is not null && All.Contains(type);
}

namespace Vivora.Domain.Scheduling;

/// <summary>
/// Valores persistidos de <c>appointments.status</c> (DER §2.4): texto simples com CHECK no banco,
/// nunca enum nativo. <see cref="Scheduled"/> é a única consulta "de pé" — cancelada ou realizada
/// deixa de ocupar horário (a coluna gerada <c>active_range</c> esvazia, ADR-0005/DER §5.2).
/// </summary>
public static class AppointmentStatus
{
    public const string Scheduled = "scheduled";

    public const string Cancelled = "cancelled";

    public const string Completed = "completed";

    public static bool IsValid(string? status) =>
        status is Scheduled or Cancelled or Completed;
}

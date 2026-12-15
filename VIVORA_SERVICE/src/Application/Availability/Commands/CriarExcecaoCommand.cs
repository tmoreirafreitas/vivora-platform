namespace Vivora.Application.Availability.Commands;

/// <summary>
/// Criar um bloqueio pontual (HU-007 AC2): o período chega em relógio local do profissional
/// (sem offset) e o caso de uso converte para UTC no timezone da âncora — o banco só guarda
/// instantes absolutos (DER §2.3). Dia inteiro é [00:00 do dia, 00:00 do dia seguinte).
/// </summary>
/// <param name="ProfessionalId">Profissional dono, do sub do JWT.</param>
/// <param name="Tipo">Um dos valores de <c>AvailabilityExceptionType</c>.</param>
/// <param name="InicioLocal">Relógio local do início do bloqueio.</param>
/// <param name="FimLocal">Relógio local do fim do bloqueio (posterior ao início).</param>
/// <param name="Motivo">Texto opcional para o próprio profissional.</param>
public sealed record CriarExcecaoCommand(
    Guid ProfessionalId,
    string Tipo,
    DateTime InicioLocal,
    DateTime FimLocal,
    string? Motivo);

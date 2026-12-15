namespace Vivora.Api.Availability.Requests;

/// <summary>
/// Pedido de criar um bloqueio pontual (HU-007 AC2): tipo e período em relógio local do
/// profissional (sem offset — a conversão para UTC é do caso de uso, no timezone da
/// âncora). Dia inteiro é [00:00 do dia, 00:00 do dia seguinte); vários dias, um único
/// intervalo. O motivo é opcional, texto para o próprio profissional.
/// </summary>
/// <param name="Tipo">day_off, holiday ou block.</param>
/// <param name="InicioLocal">Relógio local do início, ex.: "2026-12-21T00:00:00".</param>
/// <param name="FimLocal">Relógio local do fim, posterior ao início.</param>
/// <param name="Motivo">Texto opcional; em branco é ignorado.</param>
public sealed record CriarExcecaoRequest(
    string? Tipo,
    DateTime? InicioLocal,
    DateTime? FimLocal,
    string? Motivo);

namespace Vivora.Application.Availability.Responses;

/// <summary>Uma faixa da grade como o dono a lê e edita (relógio local, "HH:mm" na borda).</summary>
/// <param name="Id">Identidade da faixa.</param>
/// <param name="DiaSemana">Dia ISO-8601 (1 = segunda … 7 = domingo).</param>
/// <param name="Inicio">Relógio local de início.</param>
/// <param name="Fim">Relógio local de fim.</param>
public sealed record FaixaResumo(Guid Id, int DiaSemana, TimeOnly Inicio, TimeOnly Fim);

/// <summary>Um bloqueio pontual como o dono o lê (instantes absolutos UTC; exibição no fuso é da tela).</summary>
/// <param name="Id">Identidade da exceção.</param>
/// <param name="Tipo">Um dos valores de <c>AvailabilityExceptionType</c>.</param>
/// <param name="Inicio">Início absoluto (UTC) do bloqueio.</param>
/// <param name="Fim">Fim absoluto (UTC) do bloqueio.</param>
/// <param name="Motivo">Texto opcional do profissional, quando informado.</param>
public sealed record ExcecaoResumo(Guid Id, string Tipo, DateTimeOffset Inicio, DateTimeOffset Fim, string? Motivo);

/// <summary>
/// A disponibilidade editável do profissional autenticado (HU-007): duração vigente (a
/// ambiente de 30 minutos quando ele nunca configurou), o fuso IANA em que grade e
/// bloqueios são interpretados — somente leitura nesta entrega — e as faixas da grade. Os
/// bloqueios pontuais ficam na listagem paginada própria (Premissa V).
/// </summary>
/// <param name="DuracaoMinutos">Duração padrão do atendimento, em minutos.</param>
/// <param name="Fuso">Timezone IANA do profissional.</param>
/// <param name="Faixas">Grade semanal, ordenada por dia e relógio.</param>
public sealed record MinhaDisponibilidadeResumo(
    int DuracaoMinutos,
    string Fuso,
    IReadOnlyList<FaixaResumo> Faixas);

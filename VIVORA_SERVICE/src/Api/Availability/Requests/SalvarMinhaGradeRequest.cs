namespace Vivora.Api.Availability.Requests;

/// <summary>
/// Uma faixa pretendida da grade (HU-007 AC1): dia ISO-8601 e relógios locais "HH:mm" no
/// fuso do profissional — a borda valida o formato (FluentValidation) e converte a
/// relógio; a sobreposição com as demais faixas é regra do caso de uso.
/// </summary>
/// <param name="DiaSemana">Dia ISO-8601 (1 = segunda … 7 = domingo).</param>
/// <param name="Inicio">Relógio local de início, "HH:mm".</param>
/// <param name="Fim">Relógio local de fim, "HH:mm", posterior ao início.</param>
public sealed record FaixaGradeRequest(int DiaSemana, string? Inicio, string? Fim);

/// <summary>
/// Pedido de salvar a própria grade inteira (HU-007 AC1/AC5): duração padrão em minutos e
/// o conjunto final de faixas (substituir é o contrato, não um delta). Lista vazia
/// significa semana sem atendimento. O dono nunca vem do pedido: é o sub do JWT.
/// </summary>
/// <param name="DuracaoMinutos">Duração padrão do atendimento (1–480).</param>
/// <param name="Faixas">Conjunto final de faixas; pode ser vazio.</param>
public sealed record SalvarMinhaGradeRequest(
    int DuracaoMinutos,
    IReadOnlyList<FaixaGradeRequest>? Faixas);

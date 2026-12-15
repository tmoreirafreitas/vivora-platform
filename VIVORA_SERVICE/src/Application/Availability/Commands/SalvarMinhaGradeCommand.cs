namespace Vivora.Application.Availability.Commands;

/// <summary>
/// Uma faixa pretendida da grade no salvamento: dia ISO-8601 e relógios locais já
/// convertidos pela borda. A sobreposição entre faixas e o encaixe da duração são regra do
/// conjunto, verificada no caso de uso.
/// </summary>
/// <param name="DiaSemana">Dia ISO-8601 (1 = segunda … 7 = domingo).</param>
/// <param name="Inicio">Relógio local de início da faixa.</param>
/// <param name="Fim">Relógio local de fim da faixa.</param>
public sealed record FaixaGradeCommand(int DiaSemana, TimeOnly Inicio, TimeOnly Fim);

/// <summary>
/// Salvar a própria grade inteira (HU-007 AC1/AC5): a duração padrão e o conjunto completo
/// de faixas — substituir é o contrato, não um delta. O dono nunca vem do pedido: é o sub
/// do JWT extraído pela borda.
/// </summary>
/// <param name="ProfessionalId">Profissional dono, do access JWT.</param>
/// <param name="DuracaoMinutos">Duração padrão do atendimento, em minutos (1–480).</param>
/// <param name="Faixas">Conjunto final de faixas; vazio significa semana sem atendimento.</param>
public sealed record SalvarMinhaGradeCommand(
    Guid ProfessionalId,
    int DuracaoMinutos,
    IReadOnlyList<FaixaGradeCommand> Faixas);

namespace Vivora.Application.Scheduling.Commands;

/// <summary>
/// Comando de agendar consulta (HU-008): o paciente dono da sessão, o profissional escolhido e o
/// instante inicial absoluto do horário livre. O fim não viaja no comando — nasce da duração
/// vigente congelada no ato, nunca de valor enviado pelo cliente.
/// </summary>
/// <param name="PatientId">Paciente autenticado (sub do JWT — nunca vem do corpo).</param>
/// <param name="ProfessionalId">Profissional dono do horário livre.</param>
/// <param name="StartsAt">Início absoluto (UTC) do horário escolhido na tela.</param>
public sealed record AgendarConsultaCommand(Guid PatientId, Guid ProfessionalId, DateTimeOffset StartsAt);

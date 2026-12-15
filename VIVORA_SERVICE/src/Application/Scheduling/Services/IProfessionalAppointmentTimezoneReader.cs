namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Contrato consumidor de Scheduling (ADR-0001 R2): o fuso IANA do profissional no qual a data
/// da consulta é formatada nas comunicações (HU-011) — a consulta guarda o instante em UTC e o
/// destinatário lê o horário de parede do lugar do atendimento. A implementação delega ao leitor
/// de disponibilidade, dono da âncora. Nulo apenas quando a âncora não existe (invariante do
/// cadastro); o consumidor cai para UTC nesse caso impossível.
/// </summary>
public interface IProfessionalAppointmentTimezoneReader
{
    Task<TimeZoneInfo?> GetTimezoneAsync(Guid professionalId, CancellationToken cancellationToken);
}

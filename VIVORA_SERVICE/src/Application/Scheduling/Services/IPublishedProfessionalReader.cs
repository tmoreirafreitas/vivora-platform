namespace Vivora.Application.Scheduling.Services;

/// <summary>
/// Contrato consumidor de Scheduling (ADR-0001 R2): o profissional está publicado?
/// (credenciamento aprovado + perfil completo — a política única R09 de Profiles, nunca
/// recalculada aqui). É o portão do agendamento: não publicado responde o mesmo 404 do
/// inexistente, sem revelar cadastro ou situação. A implementação é do dono dos dados (Profiles).
/// </summary>
public interface IPublishedProfessionalReader
{
    Task<bool> IsPublishedAsync(Guid professionalId, CancellationToken cancellationToken);
}

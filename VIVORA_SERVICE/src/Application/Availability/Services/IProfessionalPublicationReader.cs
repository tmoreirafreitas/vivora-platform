namespace Vivora.Application.Availability.Services;

/// <summary>
/// Contrato consumidor de Availability (ADR-0001 R2): o profissional está publicado?
/// (credenciamento aprovado + perfil completo — a política única R09 de Profiles, nunca
/// recalculada aqui). É o portão dos horários livres públicos: não publicado responde o
/// mesmo 404 do inexistente. A implementação é do dono dos dados (Profiles), na
/// Infrastructure.
/// </summary>
public interface IProfessionalPublicationReader
{
    Task<bool> IsPublishedAsync(Guid professionalId, CancellationToken cancellationToken);
}

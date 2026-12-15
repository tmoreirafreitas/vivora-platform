namespace Vivora.Application.Clinical.Commands;

/// <summary>
/// Criar o pedido de exames (HU-014 AC1): o autor vem do sub do JWT e o paciente do caminho —
/// nunca do corpo; exames e instruções são o texto livre recebido.
/// </summary>
/// <param name="ProfessionalId">Autor do pedido (sub do JWT).</param>
/// <param name="PatientId">Paciente titular do prontuário.</param>
/// <param name="Exams">Exame(s) pedidos em texto livre.</param>
/// <param name="Instructions">Instruções opcionais ao paciente.</param>
/// <param name="AppointmentId">Atendimento realizado do par ao qual o pedido se vincula (HU-015 AC4); nulo no avulso.</param>
public sealed record CriarPedidoExamesCommand(
    Guid ProfessionalId, Guid PatientId, string? Exams, string? Instructions, Guid? AppointmentId = null);

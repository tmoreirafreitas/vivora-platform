namespace Vivora.Application.Clinical.Commands;

/// <summary>
/// Editar o pedido de exames (HU-014): o autor vem do sub do JWT; paciente e pedido, do
/// caminho; exames e instruções novos substituem os atuais no lugar.
/// </summary>
/// <param name="ProfessionalId">Quem edita (sub do JWT) — precisa ser o autor.</param>
/// <param name="PatientId">Paciente titular do prontuário.</param>
/// <param name="ExamRequestId">Pedido a editar.</param>
/// <param name="Exams">Exame(s) pedidos em texto livre.</param>
/// <param name="Instructions">Instruções opcionais ao paciente.</param>
public sealed record EditarPedidoExamesCommand(
    Guid ProfessionalId, Guid PatientId, Guid ExamRequestId, string? Exams, string? Instructions);

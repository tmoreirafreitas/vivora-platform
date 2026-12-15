namespace Vivora.Application.Clinical.Responses;

/// <summary>O que um item do prontuário é: registro de atendimento ou pedido de exames.</summary>
public enum ProntuarioItemTipo
{
    /// <summary>Registro de atendimento de uma consulta realizada (HU-012).</summary>
    Registro,

    /// <summary>Pedido de exames feito ao paciente (HU-014).</summary>
    PedidoExames,
}

using Vivora.Application.Clinical.Policies;

namespace Vivora.UnitTests;

/// <summary>
/// HU-014 — limites dos textos do pedido de exames no caso de uso: a defesa atrás da
/// validação da borda devolve um erro tipado por campo (exames e instruções), nunca exceção.
/// </summary>
public sealed class PedidoExamesTextosPolicyTests
{
    [Fact]
    public void Deve_AprovarSemErros_QuandoExamesPresentesEInstrucoesAusentes()
    {
        Assert.Empty(PedidoExamesTextosPolicy.Validar("Hemograma.", null));
    }

    [Fact]
    public void Deve_ApontarOsDoisCampos_QuandoExamesEmBrancoEInstrucoesAcimaDoTeto()
    {
        var erros = PedidoExamesTextosPolicy.Validar("   ", new string('i', 4_001));

        Assert.Equal(["exames-invalidos", "instrucoes-invalidas"], erros.Select(erro => erro.Code));
        Assert.Equal(["exames", "instrucoes"], erros.Select(erro => erro.Field));
    }

    [Fact]
    public void Deve_ApontarExames_QuandoExamesAcimaDoTeto()
    {
        var erro = Assert.Single(PedidoExamesTextosPolicy.Validar(new string('e', 2_001), "Jejum."));

        Assert.Equal("exames", erro.Field);
    }
}

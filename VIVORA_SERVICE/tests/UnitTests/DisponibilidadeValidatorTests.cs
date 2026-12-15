using Vivora.Api.Availability.Requests;
using Vivora.Api.Availability.Validators;

namespace Vivora.UnitTests;

/// <summary>
/// HU-007 — a validação na borda da disponibilidade: duração em 1–480, dia ISO 1–7,
/// relógios "HH:mm" estritos com fim posterior ao início e teto defensivo de faixas; e o
/// bloqueio com tipo da lista do DER, período presente e motivo limitado. A sobreposição
/// de faixas, o encaixe da duração e os conflitos de período são regras dos casos de uso.
/// </summary>
public sealed class DisponibilidadeValidatorTests
{
    private readonly SalvarMinhaGradeValidator _gradeValidator = new();
    private readonly CriarExcecaoValidator _excecaoValidator = new();

    private static SalvarMinhaGradeRequest GradeValida() => new(
        30,
        [new FaixaGradeRequest(1, "08:00", "12:00"), new FaixaGradeRequest(1, "14:00", "18:00")]);

    private static CriarExcecaoRequest ExcecaoValida() => new(
        "day_off",
        new DateTime(2026, 12, 21, 0, 0, 0),
        new DateTime(2026, 12, 22, 0, 0, 0),
        "Folga de família");

    // ── SalvarMinhaGradeValidator ────────────────────────────────────────────────

    [Fact]
    public void Deve_AceitarGrade_QuandoDuracaoEFaixasValidas()
    {
        var resultado = _gradeValidator.Validate(GradeValida());

        Assert.True(resultado.IsValid);
        Assert.Empty(resultado.Errors);
    }

    [Fact]
    public void Deve_AceitarGradeVazia_QuandoSemanaSemAtendimento()
    {
        var resultado = _gradeValidator.Validate(GradeValida() with { Faixas = [] });

        Assert.True(resultado.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(481)]
    public void Deve_RejeitarDuracao_QuandoForaDeUmA480(int duracao)
    {
        var resultado = _gradeValidator.Validate(GradeValida() with { DuracaoMinutos = duracao });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "DuracaoMinutos");
    }

    [Fact]
    public void Deve_RejeitarFaixas_QuandoListaForNula()
    {
        var resultado = _gradeValidator.Validate(GradeValida() with { Faixas = null });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Faixas");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Deve_RejeitarDia_QuandoForaDeUmASete(int diaSemana)
    {
        var pedido = GradeValida() with
        {
            Faixas = [new FaixaGradeRequest(diaSemana, "08:00", "09:00")],
        };

        var resultado = _gradeValidator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName.Contains("DiaSemana"));
    }

    [Theory]
    [InlineData("8:00")]
    [InlineData("24:00")]
    [InlineData("08:60")]
    [InlineData("oito")]
    [InlineData(null)]
    public void Deve_RejeitarHorario_QuandoNaoForHHmmValido(string? inicio)
    {
        var pedido = GradeValida() with
        {
            Faixas = [new FaixaGradeRequest(1, inicio, "12:00")],
        };

        var resultado = _gradeValidator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName.Contains("Inicio"));
    }

    [Fact]
    public void Deve_RejeitarFaixa_QuandoFimNaoPosteriorAoInicio()
    {
        var pedido = GradeValida() with
        {
            Faixas = [new FaixaGradeRequest(1, "09:00", "09:00")],
        };

        var resultado = _gradeValidator.Validate(pedido);

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName.Contains("Fim"));
    }

    // ── CriarExcecaoValidator ────────────────────────────────────────────────────

    [Fact]
    public void Deve_AceitarExcecao_QuandoTipoEPeriodoValidos()
    {
        var resultado = _excecaoValidator.Validate(ExcecaoValida());

        Assert.True(resultado.IsValid);
        Assert.Empty(resultado.Errors);
    }

    [Theory]
    [InlineData("vacation")]
    [InlineData("")]
    [InlineData(null)]
    public void Deve_RejeitarTipo_QuandoForaDaListaDoProduto(string? tipo)
    {
        var resultado = _excecaoValidator.Validate(ExcecaoValida() with { Tipo = tipo });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "Tipo");
    }

    [Fact]
    public void Deve_RejeitarExcecao_QuandoFimNaoPosteriorAoInicio()
    {
        var resultado = _excecaoValidator.Validate(ExcecaoValida() with
        {
            InicioLocal = new DateTime(2026, 12, 21, 9, 0, 0),
            FimLocal = new DateTime(2026, 12, 21, 9, 0, 0),
        });

        Assert.False(resultado.IsValid);
        Assert.Contains(resultado.Errors, erro => erro.PropertyName == "FimLocal");
    }

    [Fact]
    public void Deve_AceitarMotivoAusente_RejeitarMotivoLongoDemais()
    {
        var semMotivo = _excecaoValidator.Validate(ExcecaoValida() with { Motivo = null });
        var longo = _excecaoValidator.Validate(
            ExcecaoValida() with { Motivo = new string('x', 501) });

        Assert.True(semMotivo.IsValid);
        Assert.False(longo.IsValid);
        Assert.Contains(longo.Errors, erro => erro.PropertyName == "Motivo");
    }
}

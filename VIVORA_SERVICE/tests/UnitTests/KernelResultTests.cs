using Vivora.Domain.Kernel;

namespace Vivora.UnitTests;

/// <summary>
/// ADR-0008 (regras 1–6): o `Result` canônico é o único mecanismo de resultado do sistema —
/// sem `bool Success` solto, sem null como sinal de falha, erros tipados com código estável,
/// mensagem pt-BR e campo. As asserções incidem sobre o próprio Result (regra 8), nunca sobre
/// exceção capturada: condição previsível de negócio é resultado, não exceção (Premissa X).
/// </summary>
public sealed class KernelResultTests
{
    private static readonly AppError Duplicado = new(
        ErrorClass.Conflict,
        "email-duplicado",
        "Este e-mail já está em uso. Tente entrar ou recuperar o acesso.",
        Field: "email");

    [Fact]
    public void Deve_CarregarValor_Quando_OperacaoTerminarComSucesso()
    {
        Result<string> success = Result<string>.Ok("valor");

        Assert.True(success.IsSuccess);
        Assert.Equal("valor", success.Value);
        Assert.Empty(success.Errors);
    }

    [Fact]
    public void Deve_CarregarTodosOsErrosTipados_Quando_OperacaoFalhar()
    {
        Result<string> failure = Result<string>.Fail(Duplicado);

        Assert.False(failure.IsSuccess);
        Assert.Single(failure.Errors);
        Assert.Equal("email-duplicado", failure.Errors[0].Code);
        Assert.Equal("Este e-mail já está em uso. Tente entrar ou recuperar o acesso.", failure.Errors[0].Message);
        Assert.Equal("email", failure.Errors[0].Field);
        Assert.Equal(ErrorClass.Conflict, failure.Errors[0].Class);
    }

    [Fact]
    public void Deve_DevolverResultSemPayload_Quando_OperacaoNaoTiverValorRetornado()
    {
        // Regra 1 do ADR-0008: operações sem valor devolvido usam `Result` (sem payload).
        Result ok = Result.Ok();
        Result fail = Result.Fail(Duplicado);

        Assert.True(ok.IsSuccess);
        Assert.False(fail.IsSuccess);
        Assert.Equal("email-duplicado", fail.Errors[0].Code);
    }

    [Fact]
    public void Deve_AcumularErros_Quando_VariasCondicoesForemInvalidas()
    {
        var second = new AppError(ErrorClass.Validation, "senha-fraca", "Senha fraca.", "password");

        Result failure = Result.Fail(Duplicado, second);

        Assert.Equal(2, failure.Errors.Count);
        Assert.Contains(failure.Errors, erro => erro.Code == "email-duplicado");
        Assert.Contains(failure.Errors, erro => erro.Code == "senha-fraca");
    }

    [Theory]
    [InlineData(ErrorClass.Validation, 400)]
    [InlineData(ErrorClass.BusinessRule, 422)]
    [InlineData(ErrorClass.Conflict, 409)]
    [InlineData(ErrorClass.NotFound, 404)]
    [InlineData(ErrorClass.Unauthenticated, 401)]
    [InlineData(ErrorClass.Forbidden, 403)]
    [InlineData(ErrorClass.Throttled, 429)]
    public void Deve_MapearCadaClasseDeErroParaOStatusCodeFixado_QuandoConvertidoNaBorda(ErrorClass classe, int esperado)
    {
        // Tabela de status do ADR-0008 regra 6 — a classe do erro carrega o status;
        // nenhum endpoint escolhe status manualmente.
        Assert.Equal(esperado, classe.HttpStatus());
    }

    [Fact]
    public void Deve_MapearPara500_QuandoClasseDeErroForDesconhecida()
    {
        Assert.Equal(500, ((ErrorClass)999).HttpStatus());
    }

    [Fact]
    public void Deve_DevolverErroSemCampo_QuandoErroNaoSeRefereAUmCampo()
    {
        var semCampo = new AppError(ErrorClass.Unauthenticated, "credenciais-invalidas", "Credenciais inválidas.");

        Assert.Null(semCampo.Field);
    }

    [Fact]
    public void Deve_LancarViolacaoDeInvariante_Quando_ValueForLidoEmResultEmFalha()
    {
        // Ler o valor no caminho de falha é erro de programação (base b do ADR-0008),
        // não condição previsível de negócio — o Result denuncia com a base autorizada.
        var failure = Result<string>.Fail(Duplicado);

        Assert.Throws<InvariantViolationException>(() => failure.Value);
    }
}
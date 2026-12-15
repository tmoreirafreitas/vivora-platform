namespace Vivora.Domain.Kernel;

/// <summary>
/// Resultado sem valor devolvido (ADR-0008 regra 1): operações de negócio que só podem
/// ter sucesso ou falha devolvem este tipo — nunca `bool Success` solto, nunca null ou
/// coleção vazia como sinal de falha. É o único mecanismo de resultado do sistema junto
/// de <see cref="Result{T}"/>; um segundo tipo viola a forma única (teste de arquitetura).
/// </summary>
public readonly struct Result
{
    private readonly AppError[] _errors;

    private Result(bool isSuccess, AppError[] errors)
    {
        IsSuccess = isSuccess;
        _errors = errors;
    }

    /// <summary>True quando a operação terminou sem erros de negócio.</summary>
    public bool IsSuccess { get; }

    /// <summary>True quando a operação terminou com erros de negócio.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>Coleção de erros tipados; vazia no sucesso.</summary>
    public IReadOnlyList<AppError> Errors => _errors;

    public static Result Ok() => new(true, []);

    public static Result Fail(params AppError[] errors) => new(false, errors);

    public static Result Fail(AppError error) => new(false, [error]);
}

/// <summary>
/// Resultado com valor (ADR-0008 regras 1–3): casos de uso compõem e devolvem este tipo —
/// no sucesso carrega o valor, na falha a coleção de erros tipados. Ler <see cref="Value"/>
/// no caminho de falha é erro de programação e lança <see cref="InvariantViolationException"/>.
/// </summary>
/// <typeparam name="T">Tipo do valor de sucesso.</typeparam>
public readonly struct Result<T>
{
    private readonly T? _value;
    private readonly AppError[] _errors;

    private Result(bool isSuccess, T? value, AppError[] errors)
    {
        IsSuccess = isSuccess;
        _value = value;
        _errors = errors;
    }

    /// <summary>True quando a operação terminou sem erros de negócio.</summary>
    public bool IsSuccess { get; }

    /// <summary>True quando a operação terminou com erros de negócio.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>Coleção de erros tipados; vazia no sucesso.</summary>
    public IReadOnlyList<AppError> Errors => _errors;

    /// <summary>Valor de sucesso — só deve ser lido quando <see cref="IsSuccess"/> for true.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvariantViolationException(
            "Value lido em um Result em falha — erro de programação, não de negócio.");

    public static Result<T> Ok(T value) => new(true, value, []);

    public static Result<T> Fail(params AppError[] errors) => new(false, default, errors);

    public static Result<T> Fail(AppError error) => new(false, default, [error]);
}
namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Extraction reports failure by value, never by exception. A missing optional tag on one service
/// must degrade that service, not abort parsing of the whole module.
/// </summary>
/// <typeparam name="T">What a successful extraction produces.</typeparam>
public sealed class ExtractionResult<T>
{
    private ExtractionResult(bool isOk, T? value, string? error)
    {
        IsOk = isOk;
        Value = value;
        Error = error;
    }

    /// <summary>Whether extraction succeeded. When true, <see cref="Value"/> is set.</summary>
    public bool IsOk { get; }

    /// <summary>The extracted value, or default when <see cref="IsOk"/> is false.</summary>
    public T? Value { get; }

    /// <summary>Why extraction failed, or null when it succeeded.</summary>
    public string? Error { get; }

    /// <summary>Creates a successful result.</summary>
    /// <param name="value">The extracted value.</param>
    /// <returns>A result carrying <paramref name="value"/>.</returns>
    public static ExtractionResult<T> Ok(T value) => new(true, value, null);

    /// <summary>Creates a failed result.</summary>
    /// <param name="error">Why extraction failed, worded for display.</param>
    /// <returns>A result carrying <paramref name="error"/> and no value.</returns>
    public static ExtractionResult<T> Fail(string error) => new(false, default, error);
}

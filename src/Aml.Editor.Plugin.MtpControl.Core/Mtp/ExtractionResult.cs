namespace Aml.Editor.Plugin.MtpControl.Core.Mtp;

/// <summary>
/// Extraction reports failure by value, never by exception. A missing optional tag on one service
/// must degrade that service, not abort parsing of the whole module.
/// </summary>
public sealed class ExtractionResult<T>
{
    private ExtractionResult(bool isOk, T? value, string? error)
    {
        IsOk = isOk;
        Value = value;
        Error = error;
    }

    public bool IsOk { get; }

    public T? Value { get; }

    public string? Error { get; }

    public static ExtractionResult<T> Ok(T value) => new(true, value, null);

    public static ExtractionResult<T> Fail(string error) => new(false, default, error);
}

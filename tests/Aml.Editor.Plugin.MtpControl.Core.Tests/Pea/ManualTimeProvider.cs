namespace Aml.Editor.Plugin.MtpControl.Core.Tests.Pea;

/// <summary>A TimeProvider whose clock only moves when the test moves it — so staleness is
/// tested by advancing time, never by waiting on a real timer.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;
}

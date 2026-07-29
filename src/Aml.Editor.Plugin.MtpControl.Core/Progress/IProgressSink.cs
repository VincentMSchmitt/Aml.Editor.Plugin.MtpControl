namespace Aml.Editor.Plugin.MtpControl.Core.Progress;

/// <summary>Lets a long-running operation push a status line into whatever is showing progress.</summary>
public interface IProgressSink
{
    void Report(string status);
}

namespace Aml.Editor.Plugin.MtpControl.Core.Progress;

/// <summary>Lets a long-running operation push a status line into whatever is showing progress.</summary>
public interface IProgressSink
{
    /// <summary>Replaces the status line currently on show.</summary>
    /// <param name="status">The new line, worded for the user.</param>
    void Report(string status);
}

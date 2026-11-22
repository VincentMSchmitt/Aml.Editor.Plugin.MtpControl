using Aml.Editor.Plugin.MtpControl.Commands;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One toggle in the operation-mode or source-mode row (e.g. "Off"/"Oper"/"Auto").</summary>
/// <param name="label">The toggle's caption.</param>
/// <param name="select">Writes this mode to the PEA when the toggle is clicked.</param>
public sealed class ModeOptionViewModel(string label, AsyncRelayCommand select) : ViewModelBase
{
    private bool _isActive;

    /// <summary>The toggle's caption.</summary>
    public string Label { get; } = label;

    /// <summary>Writes this mode to the PEA.</summary>
    public AsyncRelayCommand Select { get; } = select;

    /// <summary>Whether this is the mode the PEA currently reports as active.</summary>
    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value);
    }
}

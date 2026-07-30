using Aml.Editor.Plugin.MtpControl.Commands;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One toggle in the operation-mode or source-mode row (e.g. "Off"/"Oper"/"Auto").</summary>
public sealed class ModeOptionViewModel(string label, AsyncRelayCommand select) : ViewModelBase
{
    private bool _isActive;

    public string Label { get; } = label;

    public AsyncRelayCommand Select { get; } = select;

    public bool IsActive
    {
        get => _isActive;
        set => SetField(ref _isActive, value);
    }
}

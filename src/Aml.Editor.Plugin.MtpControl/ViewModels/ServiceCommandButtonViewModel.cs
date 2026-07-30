using Aml.Editor.Plugin.MtpControl.Commands;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One command button in the detail panel's command row.</summary>
public sealed class ServiceCommandButtonViewModel(string label, ServiceCommand serviceCommand, AsyncRelayCommand command)
    : ViewModelBase
{
    private string? _disabledReasonText;

    public string Label { get; } = label;

    public ServiceCommand ServiceCommand { get; } = serviceCommand;

    public AsyncRelayCommand Command { get; } = command;

    public string? DisabledReasonText
    {
        get => _disabledReasonText;
        set => SetField(ref _disabledReasonText, value);
    }
}

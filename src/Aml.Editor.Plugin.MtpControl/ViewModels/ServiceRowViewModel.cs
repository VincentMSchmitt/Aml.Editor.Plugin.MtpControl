using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;
using Aml.Editor.Plugin.MtpControl.Core.ServiceState;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>
/// One row of the service list. All display rules live in
/// <see cref="ServiceRowProjection"/>; this type only raises change notifications over the result,
/// which is what keeps spec §3 testable from the Core suite.
/// </summary>
public sealed class ServiceRowViewModel : ViewModelBase
{
    private ServiceRowView _view;
    private bool _isExpanded;

    public ServiceRowViewModel(ServiceModel service, ServiceSnapshot snapshot)
    {
        RefId = service.RefId;
        DisplayName = service.DisplayName;
        _view = ServiceRowProjection.Project(service, snapshot);
    }

    public string RefId { get; }
    public string DisplayName { get; }

    public string StateText => _view.StateText;
    public StateCategory Category => _view.Category;
    public bool IsStale => _view.IsStale;
    public string OperationBadge => _view.Operation.Label;
    public bool OperationBadgeAccented => _view.Operation.IsAccented;
    public string SourceBadge => _view.Source.Label;
    /// <summary>The settled half of the procedure reading. Rendered next to
    /// <see cref="RequestedProcedureText"/>, which carries the arrow and the pending palette
    /// (spec §3.5).</summary>
    public string CurrentProcedureText => _view.CurrentProcedureText;

    /// <summary>Empty unless a change is pending, in which case it reads <c>→ Name</c>.</summary>
    public string RequestedProcedureText => _view.RequestedProcedureText;

    public bool HasPendingProcedure => _view.HasPendingProcedure;

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    public void UpdateSnapshot(ServiceModel service, ServiceSnapshot snapshot)
    {
        _view = ServiceRowProjection.Project(service, snapshot);
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(Category));
        OnPropertyChanged(nameof(IsStale));
        OnPropertyChanged(nameof(OperationBadge));
        OnPropertyChanged(nameof(OperationBadgeAccented));
        OnPropertyChanged(nameof(SourceBadge));
        OnPropertyChanged(nameof(CurrentProcedureText));
        OnPropertyChanged(nameof(RequestedProcedureText));
        OnPropertyChanged(nameof(HasPendingProcedure));
    }
}

using Aml.Editor.Plugin.MtpControl.Commands;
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
    private readonly Func<ServiceRowViewModel, string?> _selectInTreeUnavailableReason;

    /// <summary>Creates a row over one service's model and its first snapshot.</summary>
    /// <param name="service">The service's static model.</param>
    /// <param name="snapshot">Its current live readings.</param>
    /// <param name="selectInTree">Shows this service in the editor's AML tree.</param>
    /// <param name="selectInTreeUnavailableReason">Explains why that is unavailable, for a tooltip.</param>
    public ServiceRowViewModel(
        ServiceModel service,
        ServiceSnapshot snapshot,
        Action<ServiceRowViewModel> selectInTree,
        Func<ServiceRowViewModel, string?> selectInTreeUnavailableReason)
    {
        // Guarded here rather than at first use: both delegates are only ever invoked from a click
        // or a CanExecute query, so a null would otherwise surface as an NRE long after the
        // construction site that got it wrong.
        ArgumentNullException.ThrowIfNull(selectInTree);
        ArgumentNullException.ThrowIfNull(selectInTreeUnavailableReason);

        RefId = service.RefId;
        DisplayName = service.DisplayName;
        _selectInTreeUnavailableReason = selectInTreeUnavailableReason;
        SelectInTreeCommand = new RelayCommand(
            () => selectInTree(this),
            () => _selectInTreeUnavailableReason(this) is null);
        _view = ServiceRowProjection.Project(service, snapshot);
    }

    /// <summary>"Show in AML tree" (spec 2026-08-15 §4.2). Disabled exactly when
    /// <see cref="SelectInTreeUnavailableReason"/> has something to say.</summary>
    public RelayCommand SelectInTreeCommand { get; }

    /// <summary>Why the jump cannot be made, or null when it can. Bound to the menu item's tooltip,
    /// which is why it is a sentence rather than a code.</summary>
    public string? SelectInTreeUnavailableReason => _selectInTreeUnavailableReason(this);

    /// <summary>The service's reference id, unique within the MTP.</summary>
    public string RefId { get; }
    /// <summary>The service's name as shown on the row.</summary>
    public string DisplayName { get; }

    /// <summary>The state's display name, suffixed "(stale)" when data has stopped.</summary>
    public string StateText => _view.StateText;
    /// <summary>The coarse grouping that drives the status dot's colour.</summary>
    public StateCategory Category => _view.Category;
    /// <summary>Whether the row should be dimmed because its data is no longer live.</summary>
    public bool IsStale => _view.IsStale;
    /// <summary>The operation-mode badge's caption.</summary>
    public string OperationBadge => _view.Operation.Label;
    /// <summary>Whether the operation badge uses the accent palette.</summary>
    public bool OperationBadgeAccented => _view.Operation.IsAccented;
    /// <summary>The source-mode badge's caption.</summary>
    public string SourceBadge => _view.Source.Label;
    /// <summary>The settled half of the procedure reading. Rendered next to
    /// <see cref="RequestedProcedureText"/>, which carries the arrow and the pending palette
    /// (spec §3.5).</summary>
    public string CurrentProcedureText => _view.CurrentProcedureText;

    /// <summary>Empty unless a change is pending, in which case it reads <c>→ Name</c>.</summary>
    public string RequestedProcedureText => _view.RequestedProcedureText;

    /// <summary>Whether this row's detail pane is open.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    /// <summary>Re-projects the row against a newer reading.</summary>
    /// <param name="service">The service's static model.</param>
    /// <param name="snapshot">Its latest live readings.</param>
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

        // Rows are updated in place for a RefId the panel already has (PeaPanelViewModel only
        // *creates* rows for new ids), so a document swap that keeps the same service ids would
        // otherwise leave the previous verdict standing. RelayCommand raises only its own
        // CanExecuteChanged — CommandManager will not requery it for us.
        OnPropertyChanged(nameof(SelectInTreeUnavailableReason));
        SelectInTreeCommand.RaiseCanExecuteChanged();
    }
}

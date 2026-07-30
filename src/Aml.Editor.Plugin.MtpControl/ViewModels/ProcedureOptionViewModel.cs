using Aml.Editor.Plugin.MtpControl.Commands;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One entry in the procedure dropdown. Selecting it writes immediately — no separate
/// apply step, matching the mode toggles' immediate-write UX.</summary>
public sealed class ProcedureOptionViewModel(string name, int procedureId, AsyncRelayCommand select)
{
    public string Name { get; } = name;

    public int ProcedureId { get; } = procedureId;

    public AsyncRelayCommand Select { get; } = select;
}

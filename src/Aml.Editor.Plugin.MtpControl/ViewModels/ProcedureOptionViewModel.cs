using Aml.Editor.Plugin.MtpControl.Commands;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>One entry in the procedure dropdown. Selecting it writes immediately — no separate
/// apply step, matching the mode toggles' immediate-write UX.</summary>
/// <param name="name">The procedure's display name.</param>
/// <param name="procedureId">The id written to request it.</param>
/// <param name="select">Requests this procedure when the entry is chosen.</param>
public sealed class ProcedureOptionViewModel(string name, int procedureId, AsyncRelayCommand select)
{
    /// <summary>The procedure's display name.</summary>
    public string Name { get; } = name;

    /// <summary>The id written to <c>ProcedureReq</c> to request this procedure.</summary>
    public int ProcedureId { get; } = procedureId;

    /// <summary>Requests this procedure.</summary>
    public AsyncRelayCommand Select { get; } = select;
}

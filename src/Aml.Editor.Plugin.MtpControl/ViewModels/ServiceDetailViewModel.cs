using Aml.Editor.Plugin.MtpControl.Core.Mtp;
using Aml.Editor.Plugin.MtpControl.Core.Pea;

namespace Aml.Editor.Plugin.MtpControl.ViewModels;

/// <summary>The expanded detail for the selected service: procedure, operation mode, source mode
/// and their channel indicators (parent spec §7.1's mock).</summary>
public sealed class ServiceDetailViewModel
{
    public ServiceDetailViewModel(ServiceModel service, ServiceSnapshot snapshot)
    {
        DisplayName = service.DisplayName;
        StateText = snapshot.State?.DisplayName ?? "—";

        var procedureName = snapshot.Procedure.CurrentId is { } currentId
            ? service.Procedures.FirstOrDefault(p => p.ProcedureId == currentId)?.Name
            : null;
        ProcedureText =
            $"cur {AsText(snapshot.Procedure.CurrentId)} / req {AsText(snapshot.Procedure.RequestedId)}"
            + (procedureName is null ? string.Empty : $"   {procedureName}");

        OperationModeText = Describe(snapshot.OperationMode, ("Off", "Off"), ("Operator", "Oper"), ("Automatic", "Auto"));
        SourceModeText = Describe(snapshot.SourceMode, ("Int", "Int"), ("Ext", "Ext"));

        OperationChannelText = $"channel: {snapshot.OperationMode.Channel?.DisplayName ?? "—"}";
        SourceChannelText = $"src: {snapshot.SourceMode.Channel?.DisplayName ?? "—"}";
    }

    public string DisplayName { get; }

    public string StateText { get; }

    public string ProcedureText { get; }

    public string OperationModeText { get; }

    public string SourceModeText { get; }

    public string OperationChannelText { get; }

    public string SourceChannelText { get; }

    private static string AsText(int? value) => value?.ToString() ?? "—";

    /// <summary><paramref name="options"/> pairs the underlying value name (matched against
    /// <see cref="ModeSnapshot.Active"/>) with its display label, since the mock abbreviates
    /// "Operator"/"Automatic" to "Oper"/"Auto".</summary>
    private static string Describe(ModeSnapshot mode, params (string Value, string Label)[] options) =>
        string.Join(" | ", options.Select(o => o.Value == mode.Active ? $"({o.Label})" : o.Label));
}

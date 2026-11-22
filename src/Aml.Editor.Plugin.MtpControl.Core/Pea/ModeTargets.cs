namespace Aml.Editor.Plugin.MtpControl.Core.Pea;

/// <summary>Which operation-mode Op flag to write (StateOffOp/StateOpOp/StateAutOp).</summary>
public enum OperationModeTarget
{
    /// <summary>Write <c>StateOffOp</c> — take the service out of service.</summary>
    Off,

    /// <summary>Write <c>StateOpOp</c> — hand control to the operator.</summary>
    Operator,

    /// <summary>Write <c>StateAutOp</c> — hand control to the automation system.</summary>
    Automatic
}

/// <summary>Which source-mode Op flag to write (SrcIntOp/SrcExtOp).</summary>
public enum SourceModeTarget
{
    /// <summary>Write <c>SrcIntOp</c> — commands come from the PEA's own HMI.</summary>
    Internal,

    /// <summary>Write <c>SrcExtOp</c> — commands come from outside, including this panel.</summary>
    External
}

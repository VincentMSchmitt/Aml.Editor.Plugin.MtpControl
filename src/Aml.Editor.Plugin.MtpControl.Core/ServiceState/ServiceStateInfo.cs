namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// A decoded <c>StateCur</c> reading. <see cref="From"/> never throws and never guesses: a bit
/// pattern the standard does not define becomes <see cref="StateCategory.Unknown"/>, which the
/// panel renders as grey with controls disabled rather than as a confident state.
/// </summary>
public readonly record struct ServiceStateInfo(
    ServiceStateValue Value, StateCategory Category, string DisplayName)
{
    public static ServiceStateInfo From(uint raw)
    {
        var value = (ServiceStateValue)raw;

        var category = value switch
        {
            ServiceStateValue.Idle or ServiceStateValue.Stopped or ServiceStateValue.Completed
                => StateCategory.Idle,

            ServiceStateValue.Starting or ServiceStateValue.Execute or ServiceStateValue.Completing
                or ServiceStateValue.Resuming or ServiceStateValue.Unholding
                or ServiceStateValue.Resetting or ServiceStateValue.Stopping
                or ServiceStateValue.Pausing or ServiceStateValue.Holding
                => StateCategory.Active,

            ServiceStateValue.Paused or ServiceStateValue.Held
                => StateCategory.PausedOrHeld,

            ServiceStateValue.Aborting or ServiceStateValue.Aborted
                => StateCategory.Error,

            _ => StateCategory.Unknown
        };

        var displayName = category == StateCategory.Unknown
            ? $"Unknown (0x{raw:X})"
            : value.ToString();

        return new ServiceStateInfo(value, category, displayName);
    }
}

namespace Aml.Editor.Plugin.MtpControl.Core.ServiceState;

/// <summary>
/// A decoded <c>StateCur</c> reading. <see cref="From"/> never throws and never guesses: a bit
/// pattern the standard does not define becomes <see cref="StateCategory.Unknown"/>, which the
/// panel renders as grey with controls disabled rather than as a confident state.
/// </summary>
public readonly record struct ServiceStateInfo(
    ServiceStateValue Value, StateCategory Category, string DisplayName)
{
    /// <summary>Decodes a raw <c>StateCur</c> reading.</summary>
    /// <param name="raw">The value read from the PEA.</param>
    /// <returns>
    /// The decoded state. An undefined bit pattern yields <see cref="StateCategory.Unknown"/> and a
    /// display name that shows the raw hex, rather than a confident but wrong state.
    /// </returns>
    public static ServiceStateInfo From(uint raw)
    {
        var value = (ServiceStateValue)raw;
        var category = CategoryOf(value);

        var displayName = category == StateCategory.Unknown
            ? $"Unknown (0x{raw:X})"
            : value.ToString();

        return new ServiceStateInfo(value, category, displayName);
    }

    /// <summary>Groups a state into the category that drives its status colour.</summary>
    /// <param name="value">The decoded state.</param>
    /// <returns>Its category; <see cref="StateCategory.Unknown"/> for anything undefined.</returns>
    public static StateCategory CategoryOf(ServiceStateValue value) => value switch
    {
        ServiceStateValue.Idle
        or ServiceStateValue.Completed
            => StateCategory.Idle,

        ServiceStateValue.Starting
        or ServiceStateValue.Execute
        or ServiceStateValue.Completing
        or ServiceStateValue.Resuming
        or ServiceStateValue.Unholding
        or ServiceStateValue.Resetting
            => StateCategory.Active,

        ServiceStateValue.Paused
        or ServiceStateValue.Held
        or ServiceStateValue.Pausing
        or ServiceStateValue.Holding
            => StateCategory.PausedOrHeld,

        ServiceStateValue.Aborting
        or ServiceStateValue.Aborted
        or ServiceStateValue.Stopping
        or ServiceStateValue.Stopped
            => StateCategory.Error,

        _ => StateCategory.Unknown
    };
}

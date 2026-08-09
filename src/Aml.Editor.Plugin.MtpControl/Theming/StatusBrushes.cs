using System.Windows;
using System.Windows.Media;
using ControlzEx.Theming;

namespace Aml.Editor.Plugin.MtpControl.Theming;

/// <summary>
/// The panel's semantic colours, defined once per theme. Hues come from the AML Editor's own
/// palette (References/AML Foundation/Aml.Editor.Skins/Themes/); each theme takes the member of the
/// editor's hue family that clears its contrast floor — 3.0 for dots and other graphics, 4.5 for
/// text. Holding one value across both themes, as the editor's own files do, fails: Color_046 amber
/// measures 1.94 on white and Color_049 green measures 3.31 on #181818.
///
/// Neutrals are deliberately absent. They come from MahApps.Brushes.* via DynamicResource, which is
/// what makes the panel follow the host. So does the accent.
/// </summary>
internal static class StatusBrushes
{
    internal const string StateIdle = "State.Idle.Brush";
    internal const string StateActive = "State.Active.Brush";
    internal const string StatePausedOrHeld = "State.PausedOrHeld.Brush";
    internal const string StateError = "State.Error.Brush";
    internal const string StateUnknown = "State.Unknown.Brush";
    internal const string Pending = "Pending.Brush";

    internal const string ArmedBackground = "Armed.Background.Brush";
    internal const string ArmedBorder = "Armed.Border.Brush";
    internal const string ArmedForeground = "Armed.Foreground.Brush";

    internal const string ErrorBackground = "Error.Background.Brush";
    internal const string ErrorBorder = "Error.Border.Brush";
    internal const string ErrorForeground = "Error.Foreground.Brush";

    internal const string ChannelFreeBackground = "Channel.Free.Background.Brush";
    internal const string ChannelFreeBorder = "Channel.Free.Border.Brush";
    internal const string ChannelFreeForeground = "Channel.Free.Foreground.Brush";

    internal const string ChannelLockedBackground = "Channel.Locked.Background.Brush";
    internal const string ChannelLockedBorder = "Channel.Locked.Border.Brush";
    internal const string ChannelLockedForeground = "Channel.Locked.Foreground.Brush";

    // ---- state-machine boxes (spec §4.5) --------------------------------------------------
    // These five groups exist because the machine's boxes are the one surface where text sits on
    // a *coloured or theme-dependent* fill and still has to clear 4.5. MahApps' neutrals cannot
    // serve: they are single values held across both themes, and no single grey clears 4.5 against
    // both #FFFFFF and #252525 (the two bounds cross at L≈0.18 vs L≈0.26). The accent cannot serve
    // either — it is whatever the host picked, so its ratio is unmeasurable by definition.

    /// <summary>An in-scope command the PEA is refusing right now. Muted, but the command word
    /// stays legible: §4.5 keeps it deliberately.</summary>
    internal const string RefusedForeground = "Refused.Foreground.Brush";
    internal const string RefusedBorder = "Refused.Border.Brush";

    /// <summary>A state nothing leads to from the active state, while the command surface is live.
    /// Muted relative to Monitor's neutral state name, which stays at full strength.</summary>
    internal const string UnreachableForeground = "Unreachable.Foreground.Brush";

    /// <summary>A permitted, non-disruptive command. The editor's cyan family rather than the host
    /// accent: Accent-on-Accent4 measures ≈2.5, and an unmeasurable colour cannot be held to
    /// §5.4's floors.</summary>
    internal const string CommandBackground = "Command.Background.Brush";
    internal const string CommandBorder = "Command.Border.Brush";
    internal const string CommandForeground = "Command.Foreground.Brush";

    /// <summary>The non-transient state an enabled command settles into (§4.5) — a faint dotted
    /// outline answering "where do I end up" without a label.</summary>
    internal const string RestingBorder = "Resting.Border.Brush";
    internal const string RestingForeground = "Resting.Foreground.Brush";

    /// <summary>The active box when its category is Idle or Unknown — the one category with no
    /// composite of its own. Same Color_007/005/002 neutral surface as the locked chip, keyed
    /// separately so restyling a chip cannot silently move a state box.</summary>
    internal const string StateNeutralBackground = "State.Neutral.Background.Brush";
    internal const string StateNeutralForeground = "State.Neutral.Foreground.Brush";

    internal static void ApplyTo(ResourceDictionary resources, Theme theme)
    {
        var dark = theme.BaseColorScheme == ThemeManager.BaseColorDark;

        // dots and other graphics — 3.0 floor, so they stay bright enough to read as colour
        resources[StateIdle] = Brush("#858585");                       // Color_003, both themes
        resources[StateActive] = Brush(dark ? "#3FBF8C" : "#049567");
        resources[StatePausedOrHeld] = Brush(dark ? "#FCA910" : "#B57602");
        resources[StateError] = Brush(dark ? "#F55E7F" : "#D0284C");
        resources[StateUnknown] = Brush("#858585");                    // stroke only; dot unfilled

        // text — 4.5 floor, which is why Pending is darker than the held dot of the same hue
        resources[Pending] = Brush(dark ? "#FCA910" : "#8D4902");

        resources[ArmedBackground] = Brush(dark ? "#3A1607" : "#FEEDE4");
        resources[ArmedBorder] = Brush(dark ? "#7A2E0B" : "#F5B99C");
        resources[ArmedForeground] = Brush(dark ? "#FF8A4C" : "#8D2E00");

        // light foreground is a darkened Color_028: the editor's own Color_028-on-Color_030
        // pairing measures 3.58, under the 4.5 needed for text
        resources[ErrorBackground] = Brush(dark ? "#3D1119" : "#FFCAD5");
        resources[ErrorBorder] = Brush(dark ? "#7A2437" : "#F09BAC");
        resources[ErrorForeground] = Brush(dark ? "#F55E7F" : "#A31D3C");

        resources[ChannelFreeBackground] = Brush(dark ? "#0E2A20" : "#E4F3ED");
        resources[ChannelFreeBorder] = Brush(dark ? "#245944" : "#A8D4C2");
        resources[ChannelFreeForeground] = Brush(dark ? "#3FBF8C" : "#037A54");

        // the neutral ramp inverts, so the same editor index is the right role in both themes
        resources[ChannelLockedBackground] = Brush(dark ? "#333333" : "#F4F4F4");  // Color_007
        resources[ChannelLockedBorder] = Brush(dark ? "#565656" : "#D7D7D7");      // Color_005
        resources[ChannelLockedForeground] = Brush(dark ? "#BABABA" : "#565656");  // Color_002

        // ---- state-machine boxes ----------------------------------------------------------
        // Every ratio below is measured against the surface the mark actually sits on: the box
        // fill for anything inside a filled box, MahApps.Brushes.ThemeBackground (#FFFFFF light /
        // #252525 dark) for anything on the unfilled ones.

        // 6.69 / 6.30 as text; the border 3.45 / 4.68 as a graphic
        resources[RefusedForeground] = Brush(dark ? "#A6A6A6" : "#5C5C5C");
        resources[RefusedBorder] = Brush(dark ? "#8E8E8E" : "#8A8A8A");

        // 4.81 / 4.80 — muted, but still text, so still 4.5. The mockup's #AEB6BD measures 1.93
        // and is a light-theme-only drawing; "muted" here means lighter than Monitor's
        // MahApps.Brushes.Text (≈21) and darker than illegible, not the literal hex.
        resources[UnreachableForeground] = Brush(dark ? "#909090" : "#727272");

        // light: Color_035-family fg on a derived pale cyan, border Color_023 — 5.67 text,
        // 3.69 border on its own fill (4.18 against the panel).
        // dark: derived from the Color_024 hue, parallel to Channel.Free's #0E2A20 — 8.06 / 4.80.
        resources[CommandBackground] = Brush(dark ? "#0E2A33" : "#E1F4FB");
        resources[CommandBorder] = Brush(dark ? "#3E9CBE" : "#0086AF");
        resources[CommandForeground] = Brush(dark ? "#74C9E8" : "#00668A");

        // dotted outline 3.47 / 5.08 as a graphic; its state name 5.62 / 7.76 as text
        resources[RestingBorder] = Brush(dark ? "#4C9EC0" : "#3F93B5");
        resources[RestingForeground] = Brush(dark ? "#74C3E0" : "#10708F");

        // 6.67 / 6.51 — the same pairing Channel.Locked is measured at in §5.4
        resources[StateNeutralBackground] = Brush(dark ? "#333333" : "#F4F4F4");  // Color_007
        resources[StateNeutralForeground] = Brush(dark ? "#BABABA" : "#565656");  // Color_002
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}

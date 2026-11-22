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

    /// <summary>The version flair's yellow: a file read on a weaker footing — its version inferred from the
    /// structure, or forced by the user. Its own triplet rather than <see cref="ArmedBackground"/>'s orange,
    /// which means "commands reach the plant" and must not be diluted.</summary>
    internal const string CautionBackground = "Caution.Background.Brush";
    internal const string CautionBorder = "Caution.Border.Brush";
    internal const string CautionForeground = "Caution.Foreground.Brush";

    internal const string ChannelLockedBackground = "Channel.Locked.Background.Brush";
    internal const string ChannelLockedBorder = "Channel.Locked.Border.Brush";
    internal const string ChannelLockedForeground = "Channel.Locked.Foreground.Brush";

    // ---- state-machine boxes (spec §4.5) --------------------------------------------------
    // These three groups exist because the machine's boxes are the one surface where text sits on
    // a *coloured or theme-dependent* fill and still has to clear 4.5. MahApps' neutrals cannot
    // serve: they are single values held across both themes, and no single grey clears 4.5 against
    // both #FFFFFF and #252525 (the two bounds cross at L≈0.18 vs L≈0.26). The accent cannot serve
    // either — it is whatever the host picked, so its ratio is unmeasurable by definition.
    //
    // Command boxes and their resting-destination boxes are not among these: they take no group of
    // their own, they borrow the Channel.Free / Armed / Error / State.Neutral groups above and the
    // State.* dot brushes, keyed by the category of the state the command leads to (spec: the
    // control-mode state-machine colour pass) — so a command reads in the colour of the dot it is
    // heading toward rather than a fixed colour tied to its kind.

    /// <summary>An in-scope command the PEA is refusing right now. Muted, but the command word
    /// stays legible: §4.5 keeps it deliberately.</summary>
    internal const string RefusedForeground = "Refused.Foreground.Brush";
    internal const string RefusedBorder = "Refused.Border.Brush";

    /// <summary>A state nothing leads to from the active state, while the command surface is live.
    /// Muted relative to Monitor's neutral state name, which stays at full strength.</summary>
    internal const string UnreachableForeground = "Unreachable.Foreground.Brush";

    /// <summary>The active box when its category is Idle or Unknown — the one category with no
    /// composite of its own. Same Color_007/005/002 neutral surface as the locked chip, keyed
    /// separately so restyling a chip cannot silently move a state box.</summary>
    internal const string StateNeutralBackground = "State.Neutral.Background.Brush";
    internal const string StateNeutralForeground = "State.Neutral.Foreground.Brush";

    // ---- panel neutrals that MahApps cannot supply (spec §5.4) ----------------------------
    // §5.2's rule is that neutrals come from MahApps.Brushes.*, and it holds for surfaces —
    // Gray10 as a subtle fill is 1.07 against the panel, which is exactly what a subtle fill
    // should be. It does not hold for *marks*: MahApps' light ramp is built for chrome on a
    // white host, so its muted steps land far under both floors there while passing in dark
    // (Gray5 #B9B9B9 = 1.96 light / 7.81 dark; Gray7 #D8D8D9 = 1.42 light / 3.78 dark;
    // Gray3 #9D9D9D = 2.71 light / 5.65 dark). A mark that vanishes in one theme is the defect
    // §5.4 exists to prevent, so these two take editor indices and invert with the theme.

    /// <summary>Secondary label text: the four group labels of §2.3 and the collapsed row's
    /// procedure readout. Color_002 — 7.34 light / 7.90 dark against the panel.</summary>
    internal const string LabelMuted = "Label.Muted.Brush";

    /// <summary>A subtle outline or glyph: the expander caret, the mode-segment border, and the
    /// state-machine boxes that carry no command. Color_003 — 3.69 / 4.15, and the value the
    /// approved mockup strokes its state boxes with.</summary>
    internal const string OutlineSubtle = "Outline.Subtle.Brush";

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

        // the Pending amber as text (#8D4902 / #FCA910) on a tint of the same hue: text on fill measures
        // 6.09 light / 7.15 dark, over the 4.5 floor; the fill is 1.12 / 1.11 against the panel and the
        // border 1.59 / 2.29 — decorative separation, like the other chips' borders
        resources[CautionBackground] = Brush(dark ? "#3A2A07" : "#FFF1D6");
        resources[CautionBorder] = Brush(dark ? "#7A5512" : "#F2C77A");
        resources[CautionForeground] = Brush(dark ? "#FCA910" : "#8D4902");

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

        // 6.67 / 6.51 — the same pairing Channel.Locked is measured at in §5.4
        resources[StateNeutralBackground] = Brush(dark ? "#333333" : "#F4F4F4");  // Color_007
        resources[StateNeutralForeground] = Brush(dark ? "#BABABA" : "#565656");  // Color_002

        // ---- panel neutrals ---------------------------------------------------------------
        resources[LabelMuted] = Brush(dark ? "#BABABA" : "#565656");   // Color_002, 7.34 / 7.90
        resources[OutlineSubtle] = Brush("#858585");                   // Color_003, 3.69 / 4.15
    }

    private static SolidColorBrush Brush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }
}

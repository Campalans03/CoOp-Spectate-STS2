using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;

namespace SpectateMod.SpectateModCode;

/// <summary>
/// The words the mod puts on screen itself, from the <c>SPECTATEMOD-UI.*</c> entries in
/// <c>SpectateMod/localization/&lt;lang&gt;/settings_ui.json</c>. A language without them gets the English ones.
/// </summary>
public static class Texts
{
    public static string Get(string key)
    {
        return Safe.Run("read a text", () => LocString.GetIfExists("settings_ui", $"SPECTATEMOD-UI.{key}")?.GetRawText(), null)
               ?? key;
    }

    /// <summary>Filled in by hand, so a name with braces or brackets in it stays exactly as it is.</summary>
    public static string Get(string key, string name, string value)
    {
        return Get(key).Replace($"{{{name}}}", value);
    }

    /// <summary>The game's lettering for languages its usual font has no characters for, like Chinese.</summary>
    public static void UseLocaleFont(Control control)
    {
        Safe.Run("set the lettering for this language",
            () => control.ApplyLocaleFontSubstitution(FontType.Regular, "font"));
    }
}

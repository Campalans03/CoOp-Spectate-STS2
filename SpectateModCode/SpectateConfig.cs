using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace SpectateMod.SpectateModCode;

/// <summary>
/// User-facing options. BaseLib generates the settings UI from the public properties and persists them to
/// <c>user://mod_configs/SpectateMod.cfg</c>. Labels come from <c>SPECTATEMOD-*.title</c> entries in
/// <c>SpectateMod/localization/&lt;lang&gt;/settings_ui.json</c>, falling back to the property name.
/// <para>BaseLib only picks up <b>static</b> properties; instance ones are logged as ignored and never appear.</para>
/// </summary>
public class SpectateConfig : SimpleModConfig
{
    private static SpectateConfig? _instance;

    /// <summary>
    /// Created lazily on first access rather than in a static field initializer. ModConfig's constructor snapshots
    /// every option's current value as its default, and static field initializers run in declaration order — so an
    /// eagerly created instance would be built before the options below were assigned and would record every default
    /// as false/0. Going through the property guarantees the type is fully initialized first.
    /// </summary>
    public static SpectateConfig Instance => _instance ??= new SpectateConfig();

    [ConfigSection("Spectating")]
    public static bool AutoSpectateAfterEndTurn { get; set; } = true;

    public static bool ManualSpectateOnClick { get; set; } = true;

    /// <summary>Eye button next to each player's icon in the top-left party list.</summary>
    public static bool ShowSpectateButtons { get; set; } = true;

    /// <summary>
    /// Start watching a teammate the moment you die, without waiting for the end-of-turn switch. Prefers someone who
    /// is still taking their turn, but will settle for any teammate who is alive.
    /// </summary>
    public static bool AutoSpectateOnDeath { get; set; } = true;

    /// <summary>
    /// Preferred teammate for auto-spectate, as a 1-based position in slot order. 0 means "first eligible teammate".
    /// If the preferred teammate is dead or has already ended their turn, we fall back to another eligible one.
    /// </summary>
    [ConfigSlider(0.0, 3.0)]
    public static int PreferredTeammateSlot { get; set; }

    /// <summary>
    /// Small player boxes down the right edge of the screen, for the whole run: click one to spectate that player, click it
    /// again or click our own to come back.
    /// </summary>
    public static bool ShowHandPeekBar { get; set; } = true;

    /// <summary>
    /// While spectating, hold the right mouse button and drag to draw on the teammate's screen.
    /// The line wipes itself away a moment later.
    /// </summary>
    public static bool DrawOnClick { get; set; } = true;

    /// <summary>
    /// In combat, middle click a teammate (or the window button by their name) to watch them in a small window of their
    /// own while keeping our own board. One window per teammate, as many as we like.
    /// </summary>
    public static bool UseMiniWindows { get; set; } = true;

    [ConfigSection("Hotkeys")]
    public static bool EnableHotkeys { get; set; } = true;

    /// <summary>
    /// Held with every hotkey below. The game already uses the number keys on their own to pick cards, so the default
    /// keeps them apart with Ctrl; with None the hotkey wins and the game never sees that key.
    /// </summary>
    public static SpectateHotkeyModifier HotkeyModifier { get; set; } = SpectateHotkeyModifier.Ctrl;

    /// <summary>Spectate the player in that slot, counted the way the player boxes on the right are. Our own slot stops spectating.</summary>
    [ConfigDropdownOverrideLocalization("HOTKEY")]
    public static SpectateHotkey SpectatePlayer1Key { get; set; } = SpectateHotkey.Key1;

    [ConfigDropdownOverrideLocalization("HOTKEY")]
    public static SpectateHotkey SpectatePlayer2Key { get; set; } = SpectateHotkey.Key2;

    [ConfigDropdownOverrideLocalization("HOTKEY")]
    public static SpectateHotkey SpectatePlayer3Key { get; set; } = SpectateHotkey.Key3;

    [ConfigDropdownOverrideLocalization("HOTKEY")]
    public static SpectateHotkey SpectatePlayer4Key { get; set; } = SpectateHotkey.Key4;

    [ConfigDropdownOverrideLocalization("HOTKEY")]
    public static SpectateHotkey StopSpectatingKey { get; set; } = SpectateHotkey.Key0;

    [ConfigSection("What gets replaced")]
    public static bool ReplaceHand { get; set; } = true;

    public static bool ReplaceCombatUi { get; set; } = true;

    /// <summary>Show the watched player's relics in the top bar instead of ours.</summary>
    public static bool ReplaceRelics { get; set; } = true;

    /// <summary>Show the watched player's potions in the top bar instead of ours. Look only: they can't be used.</summary>
    public static bool ReplacePotions { get; set; } = true;

    /// <summary>Show the watched player's gold, hit points and portrait in the top bar instead of ours.</summary>
    public static bool ReplaceGoldAndHp { get; set; } = true;

    /// <summary>Show the watched player's deck on the top bar's deck button instead of ours, and open theirs from it.</summary>
    public static bool ReplaceDeck { get; set; } = true;

    /// <summary>Keep the watched player's health bar, and their pets', up all the time the way ours normally is.</summary>
    public static bool ReplaceHealthBars { get; set; } = true;

    /// <summary>Slide the watched player into our spot at the front of the board, and us back among the others.</summary>
    public static bool SwapCombatPositions { get; set; } = true;

    /// <summary>Show enemy attack intents with the damage the watched player would take, not us.</summary>
    public static bool IntentsForWatched { get; set; } = true;

    /// <summary>
    /// Show the enemy powers aimed at the watched player rather than at us, like The Insatiable's countdown, and the
    /// card a Thieving Hopper stole from them.
    /// </summary>
    public static bool EnemyPowersForWatched { get; set; } = true;

    public static bool MirrorHover { get; set; } = true;

    /// <summary>Let our own mouse lift the teammate's cards so we can read them without waiting for them to hover.</summary>
    public static bool InspectTeammateCards { get; set; } = true;

    public static bool ShowCardPlayVisuals { get; set; } = true;

    [ConfigSection("Indicators")]
    public static bool ShowSpectatingLabel { get; set; } = true;

    public static bool ShowSpectatingBorder { get; set; } = true;

    /// <summary>A small copy of our own energy orb next to the teammate's, so we can see what we have left.</summary>
    public static bool ShowOwnEnergy { get; set; } = true;

    /// <summary>
    /// The "View Upgrades" box the forge has, on the card reward screen and the combat piles too. Takes effect the
    /// next time one of them opens.
    /// </summary>
    [ConfigSection("Card views")]
    public static bool ViewUpgradesBox { get; set; } = true;

    /// <summary>
    /// Puts <see cref="ErrorReport" /> on the clipboard so a player can paste it into a bug report, and says so on the
    /// button for a moment, since nothing else on screen changes.
    /// </summary>
    [ConfigSection("Troubleshooting")]
    [ConfigHoverTip]
    [ConfigButton("CopyErrorReportButton")]
    public static void CopyErrorReport(NConfigButton button)
    {
        string report = ErrorReport.Build();
        DisplayServer.ClipboardSet(report);
        MainFile.Logger.Info($"Copied an error report to the clipboard ({report.Length} characters)");

        Label? label = button.GetNodeOrNull<Label>("Label");
        if (label == null)
        {
            return;
        }
        string original = label.Text;
        label.Text = copiedText;
        button.GetTree().CreateTimer(2.0).Timeout += () =>
        {
            if (GodotObject.IsInstanceValid(label) && label.Text == copiedText)
            {
                label.Text = original;
            }
        };
    }

    private static string copiedText =>
        LocString.GetIfExists("settings_ui", "SPECTATEMOD-COPY_ERROR_REPORT_COPIED.title")?.GetFormattedText()
        ?? "Copied!";
}

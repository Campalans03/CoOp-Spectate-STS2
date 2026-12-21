using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;

namespace SpectateMod.SpectateModCode;

/// <summary>
/// Which teammates we have in a mini window (<see cref="Ui.NSpectateWindow" />), and where each window goes. A window
/// stays open from room to room until it is closed, showing their side of the fight or the screen they have up, and folds
/// to its top bar when there is nothing to see. Watching somebody full screen puts them all away until we are back.
/// </summary>
public static class MiniWindows
{
    /// <summary>Where a window is, kept between sessions by the teammate's place in the party.</summary>
    public sealed class Layout
    {
        public Vector2 Position { get; set; }

        /// <summary>The same outside of a fight, where other things are in the way and every window is a big one.</summary>
        public Vector2 RunPosition { get; set; }

        /// <summary>How wide it is with only the hand in it.</summary>
        public float HandWidth { get; set; }

        /// <summary>How wide it is with the whole fight or one of their screens in it, which needs more room.</summary>
        public float FullWidth { get; set; }

        /// <summary>Whether it shows the whole fight, or only the hand.</summary>
        public bool FullView { get; set; }

        public bool Minimised { get; set; }
    }

    private const string layoutPath = "user://mod_configs/SpectateMod.windows.cfg";

    // The first time, side by side along the top: clear of the party list and its buttons, the enemies and the hand.
    private const float defaultWidth = 440f;
    private const float defaultFullWidth = 680f;
    private static readonly Vector2 firstPosition = new(494f, 160f);
    private const float defaultGap = 12f;
    private const int defaultColumns = 3;
    private const float defaultRowHeight = 260f;

    // Outside of a fight two fit side by side, between the party list and the player boxes, and a third goes below.
    private static readonly Vector2 firstRunPosition = new(484f, 160f);
    private const float defaultRunGap = 8f;
    private const float defaultRunRowHeight = 432f;

    private static readonly HashSet<ulong> open = new();
    private static readonly Dictionary<int, Layout> layouts = new();
    private static ConfigFile? _file;

    /// <summary>
    /// Whether a fight is going on. The combat itself stays around behind the rewards after it, when there is no hand
    /// left to show.
    /// </summary>
    public static bool IsFighting => SpectateController.State != null && CombatManager.Instance.IsInProgress;

    /// <summary>Whether windows can show the screens of teammates, and so have a use outside of a fight.</summary>
    public static bool ShowsScreens => MainFile.MirrorPatchesApplied;

    /// <summary>Whether the player is taking part in the fight we are in, so there is a hand to show.</summary>
    public static bool IsFightingWith(Player player)
    {
        return IsFighting && player.PlayerCombatState != null
                          && SpectateController.State?.Players.Contains(player) == true;
    }

    public static bool AnyOpen => SpectateConfig.UseMiniWindows && open.Count > 0;

    public static bool IsOpen(Player player)
    {
        return SpectateConfig.UseMiniWindows && open.Contains(player.NetId);
    }

    /// <summary>
    /// Whether a window for them makes sense: any teammate outside of a fight, whatever they are doing, and in one only
    /// those still in it.
    /// </summary>
    public static bool CanOpen(Player? player)
    {
        if (!SpectateConfig.UseMiniWindows || player == null || LocalContext.IsMe(player)
            || SpectateController.Run?.Players.Contains(player) != true)
        {
            return false;
        }
        return IsFighting ? IsFightingWith(player) && player.Creature is { IsAlive: true } : ShowsScreens;
    }

    /// <returns>Whether a window was opened or closed.</returns>
    public static bool Toggle(Player player)
    {
        if (IsOpen(player))
        {
            Close(player);
            return true;
        }
        if (!CanOpen(player))
        {
            return false;
        }
        // Asking for a window means wanting our own board back around it.
        SpectateController.Stop();
        open.Add(player.NetId);
        MainFile.Logger.Info($"Opened a mini window for {SpectateController.GetDisplayName(player)}");
        return true;
    }

    public static void Close(Player player)
    {
        open.Remove(player.NetId);
    }

    /// <summary>From the window to full screen. Nothing happens in the middle of playing a card of ours.</summary>
    public static void Expand(Player player)
    {
        if (!SpectateView.CanSwitchView || !SpectateController.CanSpectate(player))
        {
            return;
        }
        Close(player);
        SpectateController.Start(player, autoPicked: false);
    }

    public static void Clear()
    {
        open.Clear();
    }

    /// <summary>
    /// The place of a player's window. Everybody has their own from the start, so a new window opens beside the others
    /// rather than on top of them.
    /// </summary>
    public static Layout LayoutFor(Player player)
    {
        int place = Math.Max(0, SpectateController.Teammates().ToList().FindIndex(p => p.NetId == player.NetId));
        if (layouts.TryGetValue(place, out Layout? layout))
        {
            return layout;
        }
        layout = new Layout
        {
            Position = firstPosition + new Vector2(
                place % defaultColumns * (defaultWidth + defaultGap),
                place / defaultColumns * defaultRowHeight),
            RunPosition = firstRunPosition + new Vector2(
                (place % 3 == 2 ? 0.5f : place % 3) * (defaultFullWidth + defaultRunGap),
                place % 3 == 2 ? defaultRunRowHeight : 0f),
            HandWidth = defaultWidth,
            FullWidth = defaultFullWidth
        };
        Safe.Run("read where the mini windows were", () => Load(place, layout));
        return layouts[place] = layout;
    }

    private static void Load(int place, Layout layout)
    {
        if (_file == null)
        {
            _file = new ConfigFile();
            _file.Load(layoutPath);
        }
        string section = Section(place);
        if (!_file.HasSection(section))
        {
            return;
        }
        layout.Position = _file.GetValue(section, "position", layout.Position).AsVector2();
        layout.RunPosition = _file.GetValue(section, "run_position", layout.RunPosition).AsVector2();
        layout.HandWidth = _file.GetValue(section, "width", layout.HandWidth).AsSingle();
        layout.FullWidth = _file.GetValue(section, "full_width", layout.FullWidth).AsSingle();
        layout.FullView = _file.GetValue(section, "full_view", false).AsBool();
        layout.Minimised = _file.GetValue(section, "minimised", false).AsBool();
    }

    /// <summary>Called once a window is let go of, not while it is being dragged.</summary>
    public static void SaveLayouts()
    {
        Safe.Run("remember where the mini windows are", () =>
        {
            _file ??= new ConfigFile();
            foreach ((int place, Layout layout) in layouts)
            {
                string section = Section(place);
                _file.SetValue(section, "position", layout.Position);
                _file.SetValue(section, "run_position", layout.RunPosition);
                _file.SetValue(section, "width", layout.HandWidth);
                _file.SetValue(section, "full_width", layout.FullWidth);
                _file.SetValue(section, "full_view", layout.FullView);
                _file.SetValue(section, "minimised", layout.Minimised);
            }
            DirAccess.MakeDirRecursiveAbsolute(layoutPath.GetBaseDir());
            _file.Save(layoutPath);
        });
    }

    private static string Section(int place)
    {
        return "teammate" + (place + 1).ToString(CultureInfo.InvariantCulture);
    }
}

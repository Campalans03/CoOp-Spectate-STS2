using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpectateMod.SpectateModCode;

/// <summary>
/// Everything that touches the Fool, a character only the beta has. Nothing outside this class may name a Fool type:
/// the runtime fails a whole method the moment it needs a type the game lacks, which on the public game would take
/// the callers down with it. Here only the methods that really use one fail, and only when <see cref="Exists" /> says
/// the game has them, so the public game just skips all of it.
/// </summary>
public static class FoolCompat
{
    private static readonly bool Exists =
        typeof(NCombatUi).Assembly.GetType("MegaCrit.Sts2.Core.Nodes.Combat.NFoolCombatUi") != null;

    /// <summary>The Fool's Impaled arrows, applied by a player and only ever shown to them. Matched by name.</summary>
    public static bool IsImpaledByPlayer(PowerModel power)
    {
        return power.GetType().Name == "ImpaledPower" && power.Applier?.Player != null;
    }

    /// <summary>Whether the arrow panel is up on <paramref name="ui" />; false when the game has none.</summary>
    public static bool IsShown(NCombatUi ui)
    {
        return Exists && PanelShown(ui);
    }

    /// <summary>
    /// The arrow panel is bound to one player for good: left alone it keeps showing our arrows over the teammate's orb
    /// and piles, and never shows theirs. Like the star counter it only ever turns itself on, so start each player
    /// from hidden and let Initialize decide; for ourselves, put back whatever the game had.
    /// Returns the visibility to remember for our own panel.
    /// </summary>
    public static bool Rebind(NCombatUi ui, Player player, Player? local, bool localVisible)
    {
        return Exists ? RebindPanel(ui, player, local, localVisible) : localVisible;
    }

    private static bool PanelShown(NCombatUi ui)
    {
        NFoolCombatUi? panel = ui._foolCombatUi;
        return panel != null && GodotObject.IsInstanceValid(panel) && panel.Visible;
    }

    private static bool RebindPanel(NCombatUi ui, Player player, Player? local, bool localVisible)
    {
        NFoolCombatUi? panel = ui._foolCombatUi;
        if (panel == null || !GodotObject.IsInstanceValid(panel) || panel._player == player)
        {
            return localVisible;
        }
        if (panel._player == local)
        {
            localVisible = panel.Visible;
        }
        if (panel._player != null && panel._isListeningToCombatState)
        {
            panel._player.PlayerCombatState!.ArrowsChanged -= panel.UpdateArrows;
            panel._player.PlayerCombatState!.ArrowsChanged -= panel.RefreshVisibility;
            CombatManager.Instance.StateTracker.CombatStateChanged -= panel.OnSymbolsChanged;
            CombatManager.Instance.StateTracker.CombatStateChanged -= panel.RefreshVisibility;
            panel._isListeningToCombatState = false;
        }
        foreach (NFoolCombatSymbol symbol in panel._symbolContainer.GetChildren().OfType<NFoolCombatSymbol>().ToList())
        {
            symbol.Visible = false;
            panel._symbolContainer.RemoveChildSafely(symbol);
            symbol.QueueFreeSafely();
        }
        panel.Visible = player == local && localVisible;
        panel.Initialize(player);
        panel.SetMelodyAmounts();
        return localVisible;
    }
}

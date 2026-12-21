using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpectateMod.SpectateModCode;

/// <summary>
/// The few places where the public game (v0.107 to v0.112) and the beta (v0.113 to v0.115) differ, looked up at run
/// time so one build loads on both. Each helper tries the beta's shape, then the public one, and falls back to doing
/// nothing (null) when the game has neither, so one renamed member costs one feature instead of the whole mod.
/// </summary>
public static class GameCompat
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
                                     | BindingFlags.Static;

    // ---- Hook.ModifyDamage: the beta added one more reference parameter after the card source ----

    private static MethodInfo? _modifyDamage;
    private static bool _modifyDamageLooked;

    /// <summary>The damage after every modifier of <paramref name="target" />, or null when the hook can't be called.</summary>
    public static decimal? ModifyDamage(Player target, Creature dealer, decimal amount)
    {
        if (!_modifyDamageLooked)
        {
            _modifyDamageLooked = true;
            _modifyDamage = typeof(Hook).GetMethods(All)
                .Where(m => m.Name == "ModifyDamage" && m.GetParameters().Length is 10 or 11)
                .OrderByDescending(m => m.GetParameters().Length)
                .FirstOrDefault();
            if (_modifyDamage == null)
            {
                MainFile.Logger.Warn("Hook.ModifyDamage not found; attack intents keep the game's numbers.");
            }
        }
        if (_modifyDamage == null)
        {
            return null;
        }
        ParameterInfo[] ps = _modifyDamage.GetParameters();
        object?[] args = new object?[ps.Length];
        args[0] = target.RunState;
        args[1] = target.Creature.CombatState;
        args[2] = target.Creature;
        args[3] = dealer;
        args[4] = amount;
        args[5] = ValueProp.Move;
        // Card source, and on the beta the extra one: null for both. Then the hook type, preview mode and the out list.
        int extra = ps.Length - 10;
        args[6 + extra + 1] = ModifyDamageHookType.All;
        args[6 + extra + 2] = CardPreviewMode.None;
        object? result = _modifyDamage.Invoke(null, args);
        return result is decimal d ? d : null;
    }

    // ---- CardRewardAlternative: Hotkey (string) became Hotkeys (a list) ----

    /// <summary>The first hotkey of a card reward alternative, or an empty string.</summary>
    public static string FirstHotkey(object alternative)
    {
        Type type = alternative.GetType();
        object? value = (AccessTools.Property(type, "Hotkeys")?.GetValue(alternative)
                         ?? AccessTools.Field(type, "Hotkeys")?.GetValue(alternative))
                        ?? (AccessTools.Property(type, "Hotkey")?.GetValue(alternative)
                            ?? AccessTools.Field(type, "Hotkey")?.GetValue(alternative));
        return value switch
        {
            string s => s,
            IEnumerable e => e.Cast<object?>().Select(o => o?.ToString()).FirstOrDefault(s => s != null) ?? "",
            _ => ""
        };
    }

    // ---- MonsterModel: the health bar flag was IsHealthBarVisible, now IsInteractable ----

    /// <summary>False only for a monster the game says never gets a health bar.</summary>
    public static bool MonsterGetsHealthBar(object? monster)
    {
        if (monster == null)
        {
            return true;
        }
        Type type = monster.GetType();
        foreach (string name in new[] { "IsHealthBarVisible", "IsInteractable" })
        {
            PropertyInfo? property = AccessTools.Property(type, name);
            if (property?.PropertyType == typeof(bool))
            {
                return (bool)property.GetValue(monster)!;
            }
        }
        return true;
    }

    // ---- NExhaustVfx became NCardExhaustVfx ----

    private static MethodInfo? _exhaustCreate;
    private static bool _exhaustLooked;

    /// <summary>The burst of embers for a card going up in smoke, or null when the game has no such effect.</summary>
    public static Node? CreateExhaustVfx(NCard card)
    {
        if (!_exhaustLooked)
        {
            _exhaustLooked = true;
            foreach (string name in new[] { "NCardExhaustVfx", "NExhaustVfx" })
            {
                Type? type = typeof(NCard).Assembly.GetTypes().FirstOrDefault(t => t.Name == name);
                _exhaustCreate = type?.GetMethod("Create", All, null, new[] { typeof(NCard) }, null);
                if (_exhaustCreate != null)
                {
                    break;
                }
            }
            if (_exhaustCreate == null)
            {
                MainFile.Logger.Warn("Exhaust vfx not found; exhausted cards just fade.");
            }
        }
        return _exhaustCreate?.Invoke(null, new object[] { card }) as Node;
    }

    // ---- Merchant stock: MerchantRoom.Inventories became RunManager.MerchantSynchronizer.GetInventoryFor ----

    /// <summary>The player's stock in the shop, or null.</summary>
    public static MerchantInventory? ShopInventory(IRunState run, MerchantRoom room, Player player)
    {
        object? synchronizer = AccessTools.Property(typeof(RunManager), "MerchantSynchronizer")
            ?.GetValue(RunManager.Instance);
        MethodInfo? getFor = synchronizer?.GetType().GetMethod("GetInventoryFor", All);
        if (synchronizer != null && getFor != null)
        {
            return getFor.Invoke(synchronizer, new object[] { player }) as MerchantInventory;
        }
        if (AccessTools.Property(typeof(MerchantRoom), "Inventories")?.GetValue(room) is IList list)
        {
            int slot = run.GetPlayerSlotIndex(player);
            return slot >= 0 && slot < list.Count ? list[slot] as MerchantInventory : null;
        }
        return null;
    }

    // ---- MerchantInventory.AllEntries: an IEnumerable on the public game, a List on the beta ----

    private static readonly PropertyInfo? _allEntries = AccessTools.Property(typeof(MerchantInventory), "AllEntries");

    /// <summary>Everything in the shop, in the game's own order, or nothing when the game has no such list.</summary>
    public static IEnumerable<MerchantEntry> ShopEntries(MerchantInventory inventory)
    {
        return _allEntries?.GetValue(inventory) as IEnumerable<MerchantEntry> ?? Array.Empty<MerchantEntry>();
    }

    // ---- CharacterModel.AddDetailsTo: the beta added the pronouns the event guessed for the Fool ----

    private static readonly MethodInfo? _addDetailsTo = typeof(CharacterModel).GetMethods(All)
        .FirstOrDefault(m => m.Name == "AddDetailsTo" && m.GetParameters().Length is 1 or 2);

    /// <summary>Fills in what an event's text says about its owner's character, as NEventRoom does.</summary>
    public static void AddOwnerDetails(EventModel eventModel, LocString text)
    {
        if (_addDetailsTo == null || eventModel.Owner is not { } owner)
        {
            return;
        }
        object?[] args = _addDetailsTo.GetParameters().Length == 1
            ? new object?[] { text }
            : new[]
            {
                text,
                AccessTools.Property(typeof(EventModel), "FoolPronounGuess")?.GetValue(eventModel) ?? Type.Missing
            };
        _addDetailsTo.Invoke(owner.Character, args);
    }

    // ---- CardModel.UpgradeInternal: the beta added an optional "silent" flag ----

    private static readonly MethodInfo? _upgrade = typeof(CardModel).GetMethods(All)
        .FirstOrDefault(m => m.Name == "UpgradeInternal" && m.GetParameters().All(p => p.IsOptional));

    /// <summary>Upgrades a copy of a card made for show; leaves it as it is when the game can't be asked to.</summary>
    public static void Upgrade(CardModel card)
    {
        _upgrade?.Invoke(card, Enumerable.Repeat(Type.Missing, _upgrade.GetParameters().Length).ToArray());
    }
}

using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;
using SpectateMod.SpectateModCode.Ui;

namespace SpectateMod.SpectateModCode;

/// <summary>What a teammate is doing with a card right now, from the input the game syncs for every player.</summary>
/// <param name="Card">The card under their cursor or in their hand on the way to being played.</param>
/// <param name="Visual">Whether they are holding or aiming it.</param>
/// <param name="Cursor">Their cursor on our board, in global space.</param>
/// <param name="Aimed">
/// The creature they are aiming at. Handing it to the mirrored hand lets the card redraw its numbers against that
/// target, so a hit on something vulnerable reads as the damage it will really do rather than its printed value.
/// </param>
public readonly record struct RemotePlay(CardModel? Card, NSpectateHand.PlayVisual Visual, Vector2 Cursor, NCreature? Aimed)
{
    public bool IsTargeting => Visual == NSpectateHand.PlayVisual.Targeting;

    /// <param name="space">A control covering the whole screen; the cursor is synced relative to one.</param>
    public static RemotePlay Read(Player player, PeerInputSynchronizer sync, Control space)
    {
        // The synchronizer hands back a position relative to the control we pass in, so lift it to global space.
        Vector2 cursor = space.GetGlobalTransform() * sync.GetControlSpaceFocusPosition(player.NetId, space);
        CardModel? picked = RunManager.Instance.HoveredModelTracker?.GetHoveredModel(player.NetId) as CardModel;
        bool targeting = sync.GetIsTargeting(player.NetId);

        // NTargetManager only raises the targeting flag for cards that need a creature picked. A card that needs no
        // target never sets it, so a held mouse button on a picked card is the game dragging it along the cursor.
        NSpectateHand.PlayVisual visual = targeting
            ? NSpectateHand.PlayVisual.Targeting
            : picked != null && sync.GetMouseDown(player.NetId)
                ? NSpectateHand.PlayVisual.Dragging
                : NSpectateHand.PlayVisual.None;
        return new RemotePlay(picked, visual, cursor, targeting ? FindCreatureAt(cursor) : null);
    }

    private static NCreature? FindCreatureAt(Vector2 globalCursor)
    {
        return NCombatRoom.Instance?.CreatureNodes
            .FirstOrDefault(c => c.IsInteractable
                                 && GodotObject.IsInstanceValid(c.Hitbox)
                                 && c.Hitbox.GetGlobalRect().HasPoint(globalCursor));
    }
}

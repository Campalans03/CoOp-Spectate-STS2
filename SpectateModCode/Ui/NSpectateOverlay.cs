using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// The watched player's card play, mirrored into our own combat view: their targeting arrow and selection reticle,
/// and the card they are holding. The "Spectating" label and the red border are <see cref="NSpectateRunUi" />'s, since
/// they apply outside combat too.
/// </summary>
public partial class NSpectateOverlay : Control
{
    /// <summary>Above the combat scene so the arrow is never buried behind a creature.</summary>
    private const int arrowZIndex = 50;

    private NTargetingArrow? _arrow;
    private NSpectateHand? _hand;
    private NCreature? _reticleCreature;

    public static NSpectateOverlay Create(NSpectateHand? hand)
    {
        NSpectateOverlay node = new()
        {
            Name = "SpectateOverlay",
            MouseFilter = MouseFilterEnum.Ignore
        };
        node._hand = hand;
        node.SetAnchorsPreset(LayoutPreset.FullRect);
        return node;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Whoever is being spectated. The arrow lives under the target manager rather than under us, so it
        // is ours to show and hide.
        Player? target = SpectateView.VisualPlayer;
        PeerInputSynchronizer? sync = RunManager.Instance.InputSynchronizer;
        if (target == null || !SpectateConfig.ShowCardPlayVisuals || sync == null)
        {
            ClearTargeting();
            _hand?.SetPlayState(null, NSpectateHand.PlayVisual.None, Vector2.Zero, null);
            return;
        }

        RemotePlay play = RemotePlay.Read(target, sync, this);
        Vector2 cursor = play.Cursor;
        NCreature? aimed = play.Aimed;
        _hand?.SetPlayState(play.Card, play.Visual, cursor, aimed?.Entity);

        if (!play.IsTargeting)
        {
            ClearTargeting();
            return;
        }

        Vector2? origin = GetTargetingOrigin(target);
        NTargetingArrow? arrow = EnsureArrow();
        if (origin == null || arrow == null)
        {
            ClearTargeting();
            return;
        }

        // Drive the arrow by hand rather than through StartDrawingFrom: that helper hides the mouse cursor, which is
        // right when you are the one aiming and very wrong when you are only watching somebody else aim.
        arrow._followMouse = false;
        arrow._fromControl = null;
        arrow._fromPos = origin.Value;
        if (!arrow.Visible)
        {
            arrow._currentArrowPos = origin.Value;
            arrow.Visible = true;
        }
        arrow.UpdateDrawingTo(cursor);

        UpdateHoveredCreature(aimed, arrow);
    }

    /// <summary>
    /// The game's own arrow, parented where its own one lives so it inherits the same transform. It builds its
    /// segments in _Ready from preloaded combat textures, so a bare instance works.
    /// </summary>
    private NTargetingArrow? EnsureArrow()
    {
        if (_arrow != null && GodotObject.IsInstanceValid(_arrow))
        {
            return _arrow;
        }
        NTargetManager? manager = NRun.Instance?.GlobalUi?.TargetManager;
        if (manager == null)
        {
            return null;
        }
        _arrow = new NTargetingArrow
        {
            Name = "SpectateTargetingArrow",
            Visible = false,
            ZIndex = arrowZIndex
        };
        manager.AddChildSafely(_arrow);
        return _arrow;
    }

    /// <summary>The arrow starts at the mirrored card they picked up, or at their own creature if we can't find it.</summary>
    private Vector2? GetTargetingOrigin(Player target)
    {
        AbstractModel? selected = RunManager.Instance.HoveredModelTracker?.GetHoveredModel(target.NetId);
        if (selected is CardModel card && _hand != null)
        {
            Vector2? center = _hand.GetCardCenter(card);
            if (center != null)
            {
                return center.Value;
            }
        }

        NCreature? creature = NCombatRoom.Instance?.GetCreatureNode(target.Creature);
        return creature?.GetTopOfHitbox();
    }

    /// <summary>Mirrors the reticle and the arrow tint on whatever the teammate's cursor is over.</summary>
    private void UpdateHoveredCreature(NCreature? hit, NTargetingArrow arrow)
    {
        if (hit == _reticleCreature)
        {
            return;
        }
        HideReticle();
        _reticleCreature = hit;
        if (hit == null)
        {
            arrow.SetHighlightingOff();
            return;
        }
        hit.ShowSingleSelectReticle();
        // Same red-for-enemy / green-for-ally tint the game uses when you aim yourself.
        arrow.SetHighlightingOn(!hit.Entity.IsPlayer);
    }

    private void ClearTargeting()
    {
        if (_arrow != null && GodotObject.IsInstanceValid(_arrow) && _arrow.Visible)
        {
            // Deliberately not StopDrawing(): it would force our own mouse cursor back to visible.
            _arrow.Visible = false;
            _arrow._currentArrowPos = null;
            _arrow.SetHighlightingOff();
        }
        HideReticle();
    }

    private void HideReticle()
    {
        if (_reticleCreature != null && GodotObject.IsInstanceValid(_reticleCreature))
        {
            _reticleCreature.HideSingleSelectReticle();
        }
        _reticleCreature = null;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        HideReticle();
        if (_arrow != null && GodotObject.IsInstanceValid(_arrow))
        {
            _arrow.QueueFreeSafely();
        }
        _arrow = null;
    }
}

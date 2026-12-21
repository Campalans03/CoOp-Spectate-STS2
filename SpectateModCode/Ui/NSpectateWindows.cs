using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Capstones;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// Puts up the mini windows <see cref="MiniWindows" /> says are open and takes them down again, and shows the card under
/// our mouse in any of them at full size beside it, since they are too small to read in place.
/// </summary>
public partial class NSpectateWindows : Control
{
    /// <summary>How see-through the windows go while we aim or play a card of our own, which may be right behind one.</summary>
    private const float busyAlpha = 0.3f;

    private const float previewMargin = 14f;

    private readonly List<NSpectateWindow> _windows = new();

    /// <summary>The fight as the windows in full view show it. One picture for all of them.</summary>
    private NSpectateBattlefield _battlefield = null!;

    /// <summary>In front of the windows: the full-size card.</summary>
    private Control _front = null!;

    private Control? _previewSlot;
    private NCard? _previewCard;
    private Control? _previewTips;
    private CardModel? _previewed;

    public static NSpectateWindows Create()
    {
        NSpectateWindows node = new()
        {
            Name = "SpectateWindows",
            MouseFilter = MouseFilterEnum.Ignore
        };
        node.SetAnchorsPreset(LayoutPreset.FullRect);
        node._front = new Control { Name = "Front", MouseFilter = MouseFilterEnum.Ignore };
        node.AddChildSafely(node._front);
        node._battlefield = NSpectateBattlefield.Create();
        node.AddChildSafely(node._battlefield);
        return node;
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        SpectateController.ViewChanged += OnViewChanged;
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        SpectateController.ViewChanged -= OnViewChanged;
        TakeDownAll();
    }

    /// <summary>Taking somebody full screen ourselves replaces their window; the mod doing it only covers it for a while.</summary>
    private static void OnViewChanged(Player? viewed)
    {
        if (viewed != null && !SpectateController.IsAutoPicked)
        {
            MiniWindows.Close(viewed);
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        Safe.Run("run the mini windows", Tick);
    }

    private void Tick()
    {
        CombatState? combat = SpectateController.State;
        NPlayerHand? hand = NCombatRoom.Instance?.Ui?.Hand;
        if (combat == null || !MiniWindows.IsFighting || hand == null || !GodotObject.IsInstanceValid(hand)
            || !MiniWindows.AnyOpen)
        {
            TakeDownAll();
            return;
        }

        List<Player> wanted = combat.Players
            .Where(p => MiniWindows.IsOpen(p) && p.PlayerCombatState != null)
            .ToList();
        foreach (NSpectateWindow stale in _windows
                     .Where(w => !wanted.Contains(w.Player) || w.CombatState != w.Player.PlayerCombatState).ToList())
        {
            TakeDown(stale);
        }
        foreach (Player player in wanted.Where(p => _windows.All(w => w.Player != p)).ToList())
        {
            NSpectateWindow window = NSpectateWindow.Create(player, hand);
            _windows.Add(window);
            this.AddChildSafely(window);
            MoveChild(_front, -1);
        }

        // Only over our own board: a menu, the map or somebody full screen covers it, and the windows with it.
        Visible = SpectateController.Viewed == null
                  && NCapstoneContainer.Instance is not { InUse: true }
                  && NMapScreen.Instance is not { IsOpen: true };
        if (!Visible)
        {
            _battlefield.Hide();
            HidePreview();
            return;
        }

        // Our own card play comes first: it must be able to reach a target that is behind a window.
        bool busy = hand.InCardPlay || NTargetManager.Instance.IsInSelection;
        float alpha = busy ? busyAlpha : 1f;
        if (!Mathf.IsEqualApprox(Modulate.A, alpha))
        {
            Modulate = new Color(1f, 1f, 1f, alpha);
            MouseBehaviorRecursive = busy ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
        }

        Texture2D? picture = Safe.Run<Texture2D?>("draw the fight for the mini windows", DrawFight, null);
        foreach (NSpectateWindow window in _windows)
        {
            Safe.Run("refresh a mini window", () => window.Refresh(this, picture));
        }
        NSpectateWindow? pointed = busy ? null : _windows.FirstOrDefault(w => w.HoveredCard != null);
        ShowPreview(pointed, pointed?.HoveredCard);
    }

    /// <summary>The picture of the fight, drawn sharp enough for the largest window that shows it.</summary>
    private Texture2D? DrawFight()
    {
        float widest = _windows.Where(w => w.ShowsBoard).Select(w => w.Size.X).DefaultIfEmpty(0f).Max();
        if (widest <= 0f || NCombatRoom.Instance is not { } room)
        {
            _battlefield.Hide();
            return null;
        }
        // The interface is laid out at one size and stretched to the real window, so count in real pixels.
        float stretch = GetViewport().GetFinalTransform().Scale.X;
        _battlefield.Show(room, NSpectateWindow.BoardRegion(GetViewportRect().Size), widest * stretch);
        return _battlefield.Picture;
    }

    /// <summary>A press anywhere on a window brings it in front of the others.</summary>
    public override void _Input(InputEvent inputEvent)
    {
        base._Input(inputEvent);
        if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } press
            || _windows.Count < 2 || !IsVisibleInTree())
        {
            return;
        }
        NSpectateWindow? pressed = _windows
            .Where(w => w.GetGlobalRect().HasPoint(press.Position))
            .MaxBy(w => w.GetIndex());
        if (pressed != null)
        {
            MoveChild(pressed, -1);
            MoveChild(_front, -1);
        }
    }

    private void TakeDownAll()
    {
        _battlefield.Hide();
        HidePreview();
        foreach (NSpectateWindow window in _windows.ToList())
        {
            TakeDown(window);
        }
    }

    private void TakeDown(NSpectateWindow window)
    {
        _windows.Remove(window);
        if (GodotObject.IsInstanceValid(window))
        {
            window.QueueFreeSafely();
        }
    }

    private void ShowPreview(NSpectateWindow? window, CardModel? card)
    {
        if (window == null || card == null)
        {
            HidePreview();
            return;
        }
        if (card == _previewed)
        {
            PlacePreview(window);
            return;
        }
        HidePreview();
        if (NCard.Create(card) is not { } node)
        {
            return;
        }
        // The card is the pool's, so where it goes is up to a slot of ours, as in the hand.
        _previewSlot = new Control { Name = "Preview", MouseFilter = MouseFilterEnum.Ignore };
        _front.AddChildSafely(_previewSlot);
        _previewSlot.AddChildSafely(node);
        node.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
        _previewTips = new Control
        {
            Name = "Tips",
            Size = NCard.defaultSize,
            Position = NCard.defaultSize * -0.5f,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _previewSlot.AddChildSafely(_previewTips);
        _previewCard = node;
        _previewed = card;
        PlacePreview(window);
        NHoverTipSet.CreateAndShow(_previewTips, card.HoverTips, HoverTip.GetHoverTipAlignment(_previewTips));
    }

    /// <summary>Beside the window, on whichever side has room, and never off the screen.</summary>
    private void PlacePreview(NSpectateWindow window)
    {
        if (_previewSlot == null)
        {
            return;
        }
        Vector2 screen = GetViewportRect().Size;
        Vector2 half = NCard.defaultSize * 0.5f;
        float right = window.Position.X + window.Size.X + previewMargin + half.X;
        float left = window.Position.X - previewMargin - half.X;
        float x = right + half.X <= screen.X || left - half.X < 0f ? Mathf.Min(right, screen.X - half.X) : left;
        float highest = half.Y + previewMargin;
        float y = Mathf.Clamp(window.Position.Y + window.Size.Y * 0.5f, highest,
            Mathf.Max(highest, screen.Y - highest));
        _previewSlot.Position = new Vector2(x, y);
    }

    private void HidePreview()
    {
        if (_previewTips != null && GodotObject.IsInstanceValid(_previewTips))
        {
            NHoverTipSet.Remove(_previewTips);
        }
        // Back to the pool before the slot goes, or the slot would take the card down with it.
        if (_previewCard != null && GodotObject.IsInstanceValid(_previewCard))
        {
            _previewCard.QueueFreeSafely();
        }
        if (_previewSlot != null && GodotObject.IsInstanceValid(_previewSlot))
        {
            _previewSlot.QueueFreeSafely();
        }
        _previewTips = null;
        _previewCard = null;
        _previewSlot = null;
        _previewed = null;
    }
}

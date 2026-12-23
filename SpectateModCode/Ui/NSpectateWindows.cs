using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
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
using MegaCrit.Sts2.Core.Runs;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// Puts up the mini windows <see cref="MiniWindows" /> says are open and takes them down again, and shows the card, relic or
/// potion under our mouse in any of them at full size beside it, since they are too small to read in place.
/// </summary>
public partial class NSpectateWindows : Control
{
    /// <summary>How see-through the windows go while we aim or play a card of our own, which may be right behind one.</summary>
    private const float busyAlpha = 0.3f;

    private const float previewMargin = 14f;

    private readonly List<NSpectateWindow> _windows = new();

    /// <summary>The room we are in, as the windows show it. One picture for all of them.</summary>
    private NSpectateBattlefield _battlefield = null!;

    /// <summary>In front of the windows: the full-size card, or what a relic or potion does.</summary>
    private Control _front = null!;

    private Control? _previewSlot;
    private NCard? _previewCard;
    private Control? _previewTips;
    private AbstractModel? _previewed;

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
        IRunState? run = SpectateController.Run;
        NPlayerHand? hand = MiniWindows.IsFighting ? NCombatRoom.Instance?.Ui?.Hand : null;
        if (hand != null && !GodotObject.IsInstanceValid(hand))
        {
            hand = null;
        }
        if (run == null || !MiniWindows.AnyOpen || (hand == null && !MiniWindows.ShowsScreens))
        {
            TakeDownAll();
            return;
        }

        List<Player> wanted = run.Players.Where(MiniWindows.IsOpen).ToList();
        foreach (NSpectateWindow stale in _windows.Where(w => !wanted.Contains(w.Player)).ToList())
        {
            TakeDown(stale);
        }
        foreach (Player player in wanted.Where(p => _windows.All(w => w.Player != p)).ToList())
        {
            NSpectateWindow window = NSpectateWindow.Create(player);
            _windows.Add(window);
            this.AddChildSafely(window);
            MoveChild(_front, -1);
        }

        // Only over our own screens: a menu or somebody full screen covers them, and the windows with them. The map is
        // where we wait for the others after a room, so they stay up over it, except in a fight, where it covers the board
        // and the game reads everybody's cursor as a place on the map.
        Visible = SpectateController.Viewed == null
                  && NCapstoneContainer.Instance is not { InUse: true }
                  && !(hand != null && NMapScreen.Instance is { IsOpen: true })
                  && !IsGameOver();
        if (!Visible)
        {
            foreach (NSpectateWindow window in _windows)
            {
                window.Rest(letGo: SpectateController.Viewed != null);
            }
            _battlefield.Hide();
            HidePreview();
            return;
        }

        // Our own card play comes first: it must be able to reach a target that is behind a window.
        bool busy = hand != null && (hand.InCardPlay || NTargetManager.Instance.IsInSelection);
        float alpha = busy ? busyAlpha : 1f;
        if (!Mathf.IsEqualApprox(Modulate.A, alpha))
        {
            Modulate = new Color(1f, 1f, 1f, alpha);
            MouseBehaviorRecursive = busy ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
        }

        List<NSpectateWindow>? opened = null;
        Texture2D? picture = Safe.Run<Texture2D?>("draw the room for the mini windows", DrawRoom, null);
        foreach (NSpectateWindow window in _windows)
        {
            bool hadScreen = window.ShowsScreen;
            Safe.Run("refresh a mini window", () => window.Refresh(this, hand, picture));
            if (window.ShowsScreen && !hadScreen)
            {
                (opened ??= new List<NSpectateWindow>()).Add(window);
            }
        }
        // In a fight it just grew, maybe under its neighbour, and what they have to choose from is worth seeing.
        foreach (NSpectateWindow window in opened ?? Enumerable.Empty<NSpectateWindow>())
        {
            BringToFront(window);
        }
        NSpectateWindow? pointed = busy ? null : _windows.FirstOrDefault(w => w.HoveredModel != null);
        ShowPreview(pointed, pointed?.HoveredModel);
    }

    private static bool IsGameOver()
    {
        return SpectateController.Me is { } me
               && RunManager.Instance.InputSynchronizer?.GetScreenType(me.NetId) == NetScreenType.GameOver;
    }

    /// <summary>The picture of the room, drawn sharp enough for the largest window that shows it.</summary>
    private Texture2D? DrawRoom()
    {
        float widest = _windows.Where(w => w.ShowsRoom).Select(w => w.Size.X).DefaultIfEmpty(0f).Max();
        if (widest <= 0f || FindRoom() is not { } room || !GodotObject.IsInstanceValid(room.subject))
        {
            _battlefield.Hide();
            return null;
        }
        // The interface is laid out at one size and stretched to the real window, so count in real pixels.
        float stretch = GetViewport().GetFinalTransform().Scale.X;
        _battlefield.Show(room.subject, room.alsoIn, room.leaveOut,
            NSpectateWindow.BoardRegion(GetViewportRect().Size), widest * stretch);
        return _battlefield.Picture;
    }

    /// <summary>
    /// The room we are all in, without what is ours alone in it: our wares, our event, our options at the campfire. A
    /// fight stays behind the rewards after it, so it comes first.
    /// </summary>
    private static (Node subject, Node?[] alsoIn, Node?[] leaveOut)? FindRoom()
    {
        Node?[] none = Array.Empty<Node?>();
        if (NCombatRoom.Instance is { } fight)
        {
            return (fight.SceneContainer, new Node?[] { fight.CombatVfxContainer, fight.BackCombatVfxContainer }, none);
        }
        if (NMerchantRoom.Instance is { } shop)
        {
            return (shop, none, new Node?[] { shop.Inventory, shop._proceedButton });
        }
        if (NRestSiteRoom.Instance is { } campfire)
        {
            return (campfire, none, new Node?[] { campfire._choicesScreen, campfire._proceedButton });
        }
        return NEventRoom.Instance is { } happening ? (happening, none, new Node?[] { happening.Layout }) : null;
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
            BringToFront(pressed);
        }
    }

    private void BringToFront(NSpectateWindow window)
    {
        MoveChild(window, -1);
        MoveChild(_front, -1);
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

    private void ShowPreview(NSpectateWindow? window, AbstractModel? model)
    {
        if (window == null || model == null)
        {
            HidePreview();
            return;
        }
        if (model == _previewed)
        {
            // A tip stays where it came up.
            if (_previewCard != null)
            {
                PlacePreview(window);
            }
            return;
        }
        HidePreview();
        switch (model)
        {
            case CardModel card:
                ShowCard(window, card);
                break;
            case RelicModel relic:
                ShowTips(window, relic, relic.HoverTips);
                break;
            case PotionModel potion:
                ShowTips(window, potion, potion.HoverTips);
                break;
        }
    }

    /// <summary>
    /// What the game says about a relic or potion when we point at one of ours, beside the window. Any card it mentions
    /// goes between the two, where the game would put it on the other side of the tip and so over the window.
    /// </summary>
    private void ShowTips(NSpectateWindow window, AbstractModel model, IEnumerable<IHoverTip> tips)
    {
        _previewTips = new Control { Name = "Tips", MouseFilter = MouseFilterEnum.Ignore };
        _front.AddChildSafely(_previewTips);
        _previewed = model;
        if (NHoverTipSet.CreateAndShow(_previewTips, tips) is not { } shown)
        {
            return;
        }
        // Laid out once to learn how much room the cards take.
        shown.SetAlignment(_previewTips, HoverTipAlignment.Right);
        float cards = shown.CardHoverTipDimensions.X;
        float width = NHoverTipSet.hoverTipWidth + cards;
        float right = window.Position.X + window.Size.X + previewMargin;
        float left = window.Position.X - previewMargin;
        bool onRight = right + width <= GetViewportRect().Size.X || left - width < 0f;
        _previewTips.Position = new Vector2(onRight ? right + cards : left - cards, window.Position.Y);
        shown.SetAlignment(_previewTips, onRight ? HoverTipAlignment.Right : HoverTipAlignment.Left);
    }

    private void ShowCard(NSpectateWindow window, CardModel card)
    {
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
        else if (_previewTips != null && GodotObject.IsInstanceValid(_previewTips))
        {
            _previewTips.QueueFreeSafely();
        }
        _previewTips = null;
        _previewCard = null;
        _previewSlot = null;
        _previewed = null;
    }
}

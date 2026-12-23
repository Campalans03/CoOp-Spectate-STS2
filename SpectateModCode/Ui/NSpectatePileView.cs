using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// One of a teammate's piles laid out in rows inside their mini window, in place of the hand. The game's own pile screen
/// takes over the whole screen and pauses what we are doing; this only takes the window.
/// </summary>
public partial class NSpectatePileView : Control
{
    /// <summary>About how many rows fit without scrolling.</summary>
    private const float rowsShown = 2f;

    /// <summary>The place a card gets, a little bigger than the card.</summary>
    private static readonly Vector2 cell = NCard.defaultSize + new Vector2(24f, 24f);

    private const float scrollBarWidth = 4f;

    private static readonly Color backColor = new(0.04f, 0.035f, 0.04f, 0.92f);
    private static readonly Color scrollBarColor = new(0.80f, 0.76f, 0.70f, 0.6f);

    private readonly List<CardModel> _cards = new();
    private readonly List<(Control slot, NCard? node)> _slots = new();
    private float _scroll;
    private float _wantedScroll;

    /// <summary>Which pile is open; None when it is closed.</summary>
    public PileType Pile { get; private set; } = PileType.None;

    private int Columns =>
        Math.Max(3, Mathf.RoundToInt(Size.X * rowsShown * cell.Y / (Mathf.Max(1f, Size.Y) * cell.X)));

    private float CardScale => Size.X / (Columns * cell.X);

    private float RowHeight => cell.Y * CardScale;

    private float ContentHeight => Mathf.CeilToInt(_cards.Count / (float)Columns) * RowHeight;

    private float MaxScroll => Mathf.Max(0f, ContentHeight - Size.Y);

    public static NSpectatePileView Create()
    {
        return new NSpectatePileView
        {
            Name = "Pile",
            ClipContents = true,
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
            // The window works out what our mouse is on, so nothing in a card may take it.
            MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled
        };
    }

    public void Open(PileType pile)
    {
        Close();
        Pile = pile;
    }

    public void Close()
    {
        Pile = PileType.None;
        _scroll = _wantedScroll = 0f;
        Clear();
    }

    /// <summary>Keeps up with the pile, which changes while they play.</summary>
    public void Refresh(Player player)
    {
        if (Pile == PileType.None)
        {
            return;
        }
        IEnumerable<CardModel> cards = Pile.GetPile(player).Cards;
        if (Pile == PileType.Draw)
        {
            // Like the game's pile screen: not in the order they will be drawn.
            cards = cards.OrderBy(c => c.Rarity).ThenBy(c => c);
        }
        List<CardModel> now = cards.ToList();
        if (now.SequenceEqual(_cards))
        {
            return;
        }
        Clear();
        foreach (CardModel card in now)
        {
            // The card is the pool's, so where it goes is up to a slot of ours, as in the hand.
            Control slot = new() { Name = "Slot", MouseFilter = MouseFilterEnum.Ignore };
            this.AddChildSafely(slot);
            NCard? node = NCard.Create(card);
            if (node != null)
            {
                slot.AddChildSafely(node);
                node.UpdateVisuals(Pile, CardPreviewMode.Normal);
            }
            _cards.Add(card);
            _slots.Add((slot, node));
        }
        Arrange();
    }

    /// <param name="rows">How far, down being positive.</param>
    public void Scroll(float rows)
    {
        _wantedScroll = Mathf.Clamp(_wantedScroll + rows * RowHeight, 0f, MaxScroll);
    }

    /// <summary>The card at a point on the screen.</summary>
    public CardModel? CardAt(Vector2 point)
    {
        if (!GetGlobalRect().HasPoint(point))
        {
            return null;
        }
        Rect2 face = new(NCard.defaultSize * -0.5f, NCard.defaultSize);
        int at = _slots.FindIndex(s => face.HasPoint(s.slot.GetGlobalTransform().AffineInverse() * point));
        return at < 0 ? null : _cards[at];
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (Pile == PileType.None)
        {
            return;
        }
        // Again every frame, since both the window and the pile can shrink under it.
        _wantedScroll = Mathf.Clamp(_wantedScroll, 0f, MaxScroll);
        _scroll = Mathf.Lerp(_scroll, _wantedScroll, 1f - Mathf.Exp(-18f * (float)delta));
        if (Mathf.Abs(_scroll - _wantedScroll) < 0.5f)
        {
            _scroll = _wantedScroll;
        }
        Arrange();
    }

    private void Arrange()
    {
        int columns = Columns;
        float scale = CardScale;
        for (int i = 0; i < _slots.Count; i++)
        {
            Control slot = _slots[i].slot;
            slot.Scale = Vector2.One * scale;
            slot.Position = new Vector2(i % columns + 0.5f, i / columns + 0.5f) * cell * scale + Vector2.Up * _scroll;
            // Off the window there is no point in drawing it.
            slot.Visible = slot.Position.Y > -RowHeight && slot.Position.Y < Size.Y + RowHeight;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), backColor);
        if (MaxScroll <= 0f)
        {
            return;
        }
        float length = Size.Y * Size.Y / ContentHeight;
        float top = (Size.Y - length) * _scroll / MaxScroll;
        DrawRect(new Rect2(Size.X - scrollBarWidth - 2f, top, scrollBarWidth, length), scrollBarColor);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        Clear();
    }

    private void Clear()
    {
        foreach ((Control slot, NCard? node) in _slots)
        {
            // Back to the pool before the slot goes, or the slot would take the card down with it.
            if (node != null && GodotObject.IsInstanceValid(node))
            {
                node.QueueFreeSafely();
            }
            if (GodotObject.IsInstanceValid(slot))
            {
                slot.QueueFreeSafely();
            }
        }
        _slots.Clear();
        _cards.Clear();
    }
}

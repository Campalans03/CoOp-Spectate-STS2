using System;
using Godot;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>A button on a mini window's top bar. Drawn, like the eye in the party list, so it needs no art.</summary>
public partial class NSpectateWindowButton : Control
{
    public enum Kind
    {
        /// <summary>From only the hand to the whole fight, or back.</summary>
        View,

        Minimise,
        Expand,
        Close
    }

    private const float side = 26f;

    private static readonly Color idleColor = new(0.80f, 0.76f, 0.70f, 0.9f);
    private static readonly Color hoverColor = new(1f, 0.95f, 0.88f);
    private static readonly Color hoverBackground = new(1f, 1f, 1f, 0.16f);

    private Kind _kind;
    private bool _hovered;
    private bool _pressed;
    private bool _on;
    private Action _clicked = null!;

    public bool IsHovered => _hovered && IsVisibleInTree();

    /// <summary>For <see cref="Kind.View" />: whether the whole fight is showing, so the button offers the hand.</summary>
    public bool On
    {
        get => _on;
        set
        {
            _on = value;
            QueueRedraw();
        }
    }

    public static NSpectateWindowButton Create(Kind kind, Action clicked)
    {
        NSpectateWindowButton node = new()
        {
            Name = kind.ToString(),
            CustomMinimumSize = new Vector2(side, side),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        node._kind = kind;
        node._clicked = clicked;
        node.MouseEntered += () => node.SetHovered(true);
        node.MouseExited += () => node.SetHovered(false);
        return node;
    }

    private void SetHovered(bool hovered)
    {
        _hovered = hovered;
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent inputEvent)
    {
        base._GuiInput(inputEvent);
        if (inputEvent is not InputEventMouseButton { ButtonIndex: MouseButton.Left } press)
        {
            return;
        }
        AcceptEvent();
        // On release, like the game's own buttons, so there is still time to slide off it.
        bool clicked = _pressed && !press.Pressed && new Rect2(Vector2.Zero, Size).HasPoint(press.Position);
        _pressed = press.Pressed;
        if (clicked)
        {
            Safe.Run("use a mini window button", _clicked);
        }
    }

    public override void _Draw()
    {
        if (_hovered)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), hoverBackground);
        }
        Color color = _hovered ? hoverColor : idleColor;
        Rect2 box = new Rect2(Vector2.Zero, Size).Grow(-7f);
        switch (_kind)
        {
            case Kind.View when _on:
                // Two cards.
                DrawRect(new Rect2(box.Position + new Vector2(-1f, 0f), new Vector2(6f, box.Size.Y)), color,
                    filled: false, width: 2f);
                DrawRect(new Rect2(box.Position + new Vector2(7f, 0f), new Vector2(6f, box.Size.Y)), color,
                    filled: false, width: 2f);
                break;
            case Kind.View:
                // A screen on its stand.
                DrawRect(new Rect2(box.Position + new Vector2(-2f, 0f), new Vector2(box.Size.X + 4f, 9f)), color,
                    filled: false, width: 2f);
                DrawLine(new Vector2(box.Position.X + 2f, box.End.Y), new Vector2(box.End.X - 2f, box.End.Y), color, 2f);
                break;
            case Kind.Minimise:
                DrawLine(new Vector2(box.Position.X, box.End.Y - 1f), new Vector2(box.End.X, box.End.Y - 1f), color, 2f);
                break;
            case Kind.Expand:
                DrawRect(box, color, filled: false, width: 2f);
                DrawLine(box.Position + new Vector2(0f, 2f), new Vector2(box.End.X, box.Position.Y + 2f), color, 3f);
                break;
            case Kind.Close:
                DrawLine(box.Position, box.End, color, 2f, antialiased: true);
                DrawLine(new Vector2(box.End.X, box.Position.Y), new Vector2(box.Position.X, box.End.Y), color, 2f,
                    antialiased: true);
                break;
        }
    }
}

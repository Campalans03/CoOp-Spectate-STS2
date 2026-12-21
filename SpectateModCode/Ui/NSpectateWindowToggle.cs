using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// The little window next to the eye (<see cref="NSpectateToggleButton" />) in a teammate's row of the party list: opens
/// and closes their mini window, for whoever hasn't found the middle click or doesn't have one.
/// </summary>
public partial class NSpectateWindowToggle : Control
{
    private const float eyeGap = 4f;

    private static readonly Color idleColor = new(0.78f, 0.74f, 0.68f, 0.85f);

    private Player _player = null!;
    private NMultiplayerPlayerState? _panel;
    private bool _open;

    public static NSpectateWindowToggle Create(Player player)
    {
        Vector2 size = Vector2.One * NSpectateToggleButton.buttonSize;
        NSpectateWindowToggle node = new()
        {
            Name = "SpectateWindowToggle",
            CustomMinimumSize = size,
            Size = size,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        node._player = player;

        NButton hitbox = new()
        {
            Name = "Hitbox",
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        hitbox.SetAnchorsPreset(LayoutPreset.FullRect);
        node.AddChildSafely(hitbox);
        hitbox.Released += _ => Safe.Run("use a window button", () => MiniWindows.Toggle(node._player));
        return node;
    }

    public void AttachTo(NMultiplayerPlayerState panel)
    {
        _panel = panel;
        panel.AddChildSafely(this);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Whether there is a combat to watch has no event of its own, so it is looked up; only a change redraws.
        bool open = MiniWindows.IsOpen(_player);
        Visible = SpectateConfig.ShowSpectateButtons && MiniWindows.IsFighting
                                                     && (open || MiniWindows.CanOpen(_player));
        if (!Visible || _panel == null || !GodotObject.IsInstanceValid(_panel))
        {
            return;
        }
        Position = NSpectateToggleButton.SpotIn(_panel) + new Vector2(NSpectateToggleButton.buttonSize + eyeGap, 0f);
        if (open != _open)
        {
            _open = open;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Color color = _open ? NSpectateDrawLayer.ColorFor(_player.NetId) : idleColor;
        Rect2 window = new(Size.X * 0.16f, Size.Y * 0.24f, Size.X * 0.68f, Size.Y * 0.52f);
        DrawRect(window, color, filled: false, width: 2f);
        DrawRect(new Rect2(window.Position, new Vector2(window.Size.X, 6f)), color);
    }
}

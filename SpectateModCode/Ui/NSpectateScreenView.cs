using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using SpectateMod.SpectateModCode.Patches;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// The screen a teammate has up (their shop, event, rewards, a choice of cards...) as a picture for their mini window.
/// <para>
/// It is the same copy full screen spectating shows (<see cref="NSpectateScreenMirror" />), laid out on a screen of its
/// own the size of ours and drawn small. A viewport of its own is what lets it run beside our own shop or event: our
/// mouse and keyboard don't reach it, and nothing in it can take the focus from what we are doing.
/// </para>
/// </summary>
public partial class NSpectateScreenView : Node
{
    /// <summary>The picture grows in steps, so dragging a window bigger doesn't make a new one every frame.</summary>
    private const int widthStep = 64;

    private static readonly Color emptyColor = new(0.04f, 0.035f, 0.04f);

    private SubViewport _viewport = null!;
    private TextureRect _room = null!;
    private NSpectateScreenMirror _mirror = null!;

    /// <summary>Whether the teammate has a screen up that we can show.</summary>
    public bool IsUp => _mirror.IsUp;

    public Texture2D Picture => _viewport.GetTexture();

    public static NSpectateScreenView Create()
    {
        NSpectateScreenView node = new() { Name = "SpectateScreenView" };
        node._viewport = new SubViewport
        {
            Name = "Viewport",
            Size = new Vector2I(widthStep, widthStep),
            Size2DOverrideStretch = true,
            GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        // Known to the patches, so the buttons in it stay off the keyboard shortcuts.
        MirrorScreenPatches.Register(node._viewport);

        ColorRect empty = new() { Name = "Empty", Color = emptyColor, MouseFilter = Control.MouseFilterEnum.Ignore };
        empty.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        node._viewport.AddChildSafely(empty);
        node._room = new TextureRect
        {
            Name = "Room",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        node._viewport.AddChildSafely(node._room);
        node._mirror = NSpectateScreenMirror.CreateForWindow();
        node._viewport.AddChildSafely(node._mirror);
        node.AddChildSafely(node._viewport);
        return node;
    }

    /// <summary>Whose screen to keep up with; null takes the copy down.</summary>
    public void Follow(Player? player)
    {
        _mirror.Watched = player;
    }

    /// <summary>
    /// Their screen is laid out on one the size of ours. Has to be known before a copy goes up, which places itself by it.
    /// </summary>
    public void SetScreen(Vector2 screen)
    {
        Vector2I layout = new(Mathf.RoundToInt(screen.X), Mathf.RoundToInt(screen.Y));
        if (_viewport.Size2DOverride != layout)
        {
            _viewport.Size2DOverride = layout;
        }
    }

    /// <summary>Keeps the picture going for this frame.</summary>
    /// <param name="room">The room behind their screen, if there is a picture of it.</param>
    /// <param name="region">The part of the screen <paramref name="room" /> shows.</param>
    /// <param name="width">How many real pixels wide it is shown.</param>
    public void Draw(Texture2D? room, Rect2 region, float width)
    {
        Vector2I layout = _viewport.Size2DOverride;
        int pixels = Mathf.CeilToInt(width / widthStep) * widthStep;
        Vector2I size = new(pixels, Mathf.RoundToInt(pixels * (float)layout.Y / layout.X));
        if (_viewport.Size != size)
        {
            _viewport.Size = size;
        }
        bool hdr = GetViewport().UseHdr2D;
        if (_viewport.UseHdr2D != hdr)
        {
            _viewport.UseHdr2D = hdr;
        }
        _room.Texture = room;
        _room.Position = region.Position;
        _room.Size = region.Size;
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    /// <summary>Nobody is looking at the picture. The copy itself stays, so it is there again at once.</summary>
    public void Rest()
    {
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _room.Texture = null;
    }

    /// <summary>The card, relic or potion at a point on their screen.</summary>
    public AbstractModel? ModelAt(Vector2 point)
    {
        return _mirror.ModelAt(point);
    }
}

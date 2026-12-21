using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Helpers;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// A live picture of the room we are all in without anything on top of it. In a fight that is background, creatures,
/// health bars and intents, but no hands, menus or windows. It is what a mini window shows behind the teammate's hand,
/// or behind the screen they have up.
/// <para>
/// It is a second look at the very same scene, not a copy of it, so it can't go out of step. Everybody is in the same
/// room, so one picture does for every window, however many are open.
/// </para>
/// <para>
/// What must stay out of the picture is told apart by its visibility layer. The game's own viewport draws every layer,
/// so moving a node to a layer of ours changes nothing on the real screen and only hides it from here.
/// </para>
/// </summary>
public partial class NSpectateBattlefield : Node
{
    private const uint pictureLayer = 1u;

    /// <summary>A layer nothing in the game uses.</summary>
    private const uint outsideLayer = 1u << 19;

    /// <summary>The picture grows in steps, so dragging a window bigger doesn't make a new one every frame.</summary>
    private const int widthStep = 64;

    private SubViewport _viewport = null!;

    /// <summary>What the picture is of right now.</summary>
    private Node? _subject;

    /// <summary>Everything we moved out of the picture: where it was in the tree and the layer it had.</summary>
    private readonly Dictionary<CanvasItem, (Node parent, uint layer)> _outside = new();

    public Texture2D Picture => _viewport.GetTexture();

    public static NSpectateBattlefield Create()
    {
        NSpectateBattlefield node = new() { Name = "SpectateBattlefield" };
        node._viewport = new SubViewport
        {
            Name = "Viewport",
            CanvasCullMask = pictureLayer,
            GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
        };
        node.AddChildSafely(node._viewport);
        return node;
    }

    /// <summary>Keeps the picture going for this frame.</summary>
    /// <param name="subject">What to show, with everything below it.</param>
    /// <param name="alsoIn">Nodes beside the way down to it that belong in the picture too.</param>
    /// <param name="leaveOut">Nodes below it that don't: our own shop or event, say.</param>
    /// <param name="region">The part of the screen to show.</param>
    /// <param name="width">How many real pixels wide it is shown at its largest.</param>
    public void Show(Node subject, Node?[] alsoIn, Node?[] leaveOut, Rect2 region, float width)
    {
        World2D world = GetViewport().FindWorld2D();
        if (_viewport.World2D != world)
        {
            _viewport.World2D = world;
            _viewport.UseHdr2D = GetViewport().UseHdr2D;
        }
        int pixels = Mathf.CeilToInt(width / widthStep) * widthStep;
        Vector2I size = new(pixels, Mathf.RoundToInt(pixels * region.Size.Y / region.Size.X));
        if (_viewport.Size != size)
        {
            _viewport.Size = size;
        }
        float scale = size.X / region.Size.X;
        _viewport.CanvasTransform = new Transform2D(0f, Vector2.One * scale, 0f, -region.Position * scale);
        if (_subject != subject)
        {
            PutAllBack();
            _subject = subject;
        }
        KeepOutside(subject, alsoIn, leaveOut);
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    /// <summary>Nobody is looking: stop drawing and put every layer back.</summary>
    public void Hide()
    {
        if (_viewport.RenderTargetUpdateMode == SubViewport.UpdateMode.Disabled && _outside.Count == 0)
        {
            return;
        }
        _viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _subject = null;
        PutAllBack();
    }

    private void PutAllBack()
    {
        foreach (CanvasItem item in _outside.Keys.ToList())
        {
            PutBack(item);
        }
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        Hide();
    }

    /// <summary>
    /// A layer counts for everything below a node as well, so only what hangs beside the way down to the room has to
    /// be moved. Looked at every frame, as the game adds to those places all the time.
    /// </summary>
    private void KeepOutside(Node subject, Node?[] alsoIn, Node?[] leaveOut)
    {
        // Something of the game's that has moved on may be a pooled node, which has to leave here as it came.
        foreach ((CanvasItem item, (Node parent, _)) in _outside.ToList())
        {
            if (!GodotObject.IsInstanceValid(item) || item.GetParent() != parent)
            {
                PutBack(item);
            }
        }

        foreach (Node? node in leaveOut)
        {
            if (node != null && GodotObject.IsInstanceValid(node))
            {
                MoveOutside(node);
            }
        }

        Node root = GetTree().Root;
        Node inside = subject;
        while (inside != root && inside.GetParent() is { } parent)
        {
            foreach (Node beside in parent.GetChildren())
            {
                if (beside != inside && !alsoIn.Contains(beside))
                {
                    MoveOutside(beside);
                }
            }
            inside = parent;
        }
    }

    private void MoveOutside(Node node)
    {
        switch (node)
        {
            case CanvasItem item:
                if (item.VisibilityLayer != outsideLayer && node.GetParent() is { } parent)
                {
                    _outside[item] = (parent, item.VisibilityLayer);
                    item.VisibilityLayer = outsideLayer;
                }
                break;
            case CanvasLayer or Viewport:
                // Drawn on a canvas of its own, which the picture doesn't have.
                break;
            default:
                // A plain node draws nothing, but what is under it does.
                foreach (Node child in node.GetChildren())
                {
                    MoveOutside(child);
                }
                break;
        }
    }

    private void PutBack(CanvasItem item)
    {
        if (_outside.Remove(item, out (Node parent, uint layer) was) && GodotObject.IsInstanceValid(item))
        {
            item.VisibilityLayer = was.layer;
        }
    }
}

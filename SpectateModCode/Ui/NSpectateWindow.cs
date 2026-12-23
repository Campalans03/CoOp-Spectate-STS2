using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Runs;

namespace SpectateMod.SpectateModCode.Ui;

/// <summary>
/// One teammate in a window of its own, over our own screen. In a fight: their hand as it is right now, the card they
/// are pointing at or playing, and their energy, stars and piles. A button switches between only the hand and the whole
/// fight with the hand in front of it, like a small screen. When they have a screen of their own up (shop, event,
/// rewards, cards to choose from), in a fight or not, it shows that. Look only, like everything mirrored.
/// <para>
/// Everything inside is ours. The full-screen view gets by with re-pointing the board's own widgets at the teammate;
/// here the board stays ours, and there can be several of these at once.
/// </para>
/// </summary>
public partial class NSpectateWindow : Control
{
    private const float headerHeight = 32f;
    private const float infoHeight = 30f;
    private const float minWidth = 330f;
    private const float maxWidth = 1300f;
    private const float gripSize = 20f;
    private const float infoMargin = 12f;
    private const float potionSize = 26f;

    /// <summary>How much of the top bar has to stay on screen, so a window can always be dragged back.</summary>
    private const float minOnScreen = 90f;

    /// <summary>The room a full hand takes at its real size, a raised card included. Shown scaled down to the window.</summary>
    private static readonly Vector2 handStageSize = new(1570f, 632f);

    /// <summary>In full view, how much of the top of the screen is left out: only their top bar is there.</summary>
    private const float boardTop = 70f;

    /// <summary>Where the hand's origin goes on that stage.</summary>
    private static readonly Vector2 handOrigin = new(785f, 425f);

    private static readonly Color backgroundColor = new(0.07f, 0.06f, 0.07f, 0.88f);
    private static readonly Color headerColor = new(0.16f, 0.14f, 0.15f, 0.96f);
    private static readonly Color textColor = new(1f, 0.95f, 0.88f);
    private static readonly Color dimTextColor = new(0.80f, 0.76f, 0.70f);
    private static readonly Color outlineColor = new(0f, 0f, 0f, 0.8f);

    private enum Showing
    {
        /// <summary>They have nothing up that isn't on our screen too; only the top bar is left.</summary>
        Nothing,
        Hand,
        Fight,
        Screen,

        /// <summary>One of their piles, because we clicked on it. Stays until we close it or the fight ends.</summary>
        Pile
    }

    private Showing _showing;
    private Control _stageClip = null!;
    private Control _stage = null!;
    private NSpectatePileView _pile = null!;
    private readonly Dictionary<PileType, Control> _pileCounters = new();
    private PileType _hoveredPile = PileType.None;
    private TextureRect _picture = null!;
    private TextureRect _cursor = null!;

    /// <summary>Null when teammates' screens can't be shown.</summary>
    private NSpectateScreenView? _screenView;
    private TextureRect _screenPicture = null!;
    private NTargetingArrow? _arrow;
    private NCreature? _arrowAimed;
    private NSpectateWindowButton _viewButton = null!;
    private NSpectateWindowButton[] _buttons = null!;

    /// <summary>The size of the whole screen, which is what full view shows.</summary>
    private Vector2 _screen;

    /// <summary>Where it was before full view had to move it to fit on the screen.</summary>
    private Vector2? _movedFrom;

    private Control _info = null!;
    private Control _compactInfo = null!;

    /// <summary>In place of <see cref="_info" /> while there is no fight.</summary>
    private Control _runInfo = null!;
    private Label _hp = null!;
    private Label _gold = null!;

    /// <summary>The potions they are holding, at the end of whichever of the two is up.</summary>
    private Control _potions = null!;
    private readonly List<PotionModel> _shownPotions = new();
    private Control _grip = null!;
    private Label _status = null!;
    private Label _energy = null!;
    private Label _compactEnergy = null!;
    private Label _compactCards = null!;
    private Label _stars = null!;
    private Control _starsGroup = null!;
    private Label _draw = null!;
    private Label _discard = null!;
    private Label _exhaust = null!;

    /// <summary>Only during a fight, as is the real hand it was made for.</summary>
    private NSpectateHand? _hand;
    private NPlayerHand? _realHand;
    private MiniWindows.Layout _layout = null!;
    private Vector2 _grabbed;
    private bool _dragging;
    private bool _dragged;
    private bool _resizing;

    public Player Player { get; private set; } = null!;

    /// <summary>The fight they are in with us, if any.</summary>
    public PlayerCombatState? CombatState { get; private set; }

    /// <summary>Whether it shows the whole fight right now.</summary>
    public bool ShowsBoard => _showing == Showing.Fight && !_layout.Minimised;

    /// <summary>Whether it shows a screen they have up right now.</summary>
    public bool ShowsScreen => _showing == Showing.Screen && !_layout.Minimised;

    /// <summary>Whether it needs the picture of the room right now.</summary>
    public bool ShowsRoom => ShowsBoard || ShowsScreen;

    private bool IsFolded => _layout.Minimised || _showing == Showing.Nothing;

    /// <summary>The part of the screen full view shows.</summary>
    public static Rect2 BoardRegion(Vector2 screen) => new(0f, boardTop, screen.X, screen.Y - boardTop);

    /// <summary>Outside of a fight there are only screens to show, so it keeps to one size there.</summary>
    private bool IsWide => CombatState == null || _showing == Showing.Screen || _layout.FullView;

    /// <summary>Where it was put, for a fight and for outside of one.</summary>
    private Vector2 Place
    {
        get => CombatState == null ? _layout.RunPosition : _layout.Position;
        set
        {
            if (CombatState == null)
            {
                _layout.RunPosition = value;
            }
            else
            {
                _layout.Position = value;
            }
        }
    }

    private Vector2 StageSize => IsWide ? BoardRegion(_screen).Size : handStageSize;

    private float WantedWidth
    {
        get => IsWide ? _layout.FullWidth : _layout.HandWidth;
        set
        {
            if (IsWide)
            {
                _layout.FullWidth = value;
            }
            else
            {
                _layout.HandWidth = value;
            }
        }
    }

    /// <summary>The card, relic or potion in this window our mouse is on.</summary>
    public AbstractModel? HoveredModel => !_stageClip.IsVisibleInTree() ? null
        : HoveredPotion() ?? _showing switch
        {
            Showing.Pile => GetViewport().GuiGetHoveredControl() == this ? _pile.CardAt(GetGlobalMousePosition()) : null,
            Showing.Screen => ModelOnScreen(),
            _ => _hand?.LocalHovered
        };

    private PotionModel? HoveredPotion()
    {
        return GetViewport().GuiGetHoveredControl() == this ? PotionAt(GetGlobalMousePosition()) : null;
    }

    private PotionModel? PotionAt(Vector2 point)
    {
        for (int i = 0; i < _shownPotions.Count; i++)
        {
            if (_potions.GetChild<Control>(i).GetGlobalRect().HasPoint(point))
            {
                return _shownPotions[i];
            }
        }
        return null;
    }

    /// <summary>The picture gets no mouse of its own, so what ours is on is worked out from the outside.</summary>
    private AbstractModel? ModelOnScreen()
    {
        Vector2 mouse = GetGlobalMousePosition();
        if (_screenView == null || GetViewport().GuiGetHoveredControl() != this
                                || !_stageClip.GetGlobalRect().HasPoint(mouse))
        {
            return null;
        }
        Vector2 onPicture = _screenPicture.GetGlobalTransform().AffineInverse() * mouse;
        return _screenView.ModelAt(onPicture / _screenPicture.Size * _screen);
    }

    public static NSpectateWindow Create(Player player)
    {
        NSpectateWindow node = new()
        {
            Name = $"SpectateWindow-{player.NetId}",
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        node.Player = player;
        node._layout = MiniWindows.LayoutFor(player);
        node.Build();
        return node;
    }

    private void Build()
    {
        Color color = NSpectateDrawLayer.ColorFor(Player.NetId);
        // The game's own lettering and icons, from the top bar.
        NTopBar? bar = NRun.Instance?.GlobalUi?.TopBar;
        Font? font = Safe.Run<Font?>("find the lettering for a mini window",
            () => bar?.Hp._hpLabel.GetThemeFont("font"), null);

        Panel background = new() { Name = "Background", MouseFilter = MouseFilterEnum.Ignore };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        background.AddThemeStyleboxOverride("panel", Box(backgroundColor, color));
        this.AddChildSafely(background);

        _stageClip = new Control { Name = "Stage", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        _picture = new TextureRect
        {
            Name = "Fight",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _stageClip.AddChildSafely(_picture);
        _stage = new Control { Name = "Scaled", MouseFilter = MouseFilterEnum.Ignore };
        _cursor = new TextureRect
        {
            Name = "Cursor",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false
        };
        _stage.AddChildSafely(_cursor);
        _stageClip.AddChildSafely(_stage);
        _screenPicture = new TextureRect
        {
            Name = "Screen",
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _stageClip.AddChildSafely(_screenPicture);
        _pile = NSpectatePileView.Create();
        _stageClip.AddChildSafely(_pile);
        this.AddChildSafely(_stageClip);
        if (MiniWindows.ShowsScreens)
        {
            _screenView = NSpectateScreenView.Create();
            this.AddChildSafely(_screenView);
        }

        Texture2D? energyIcon = Icon(Player.Character.CardPool.EnergyIconPath);
        _info = new HBoxContainer { Name = "Info", MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeConstantOverride("separation", 16);
        AddCounter(_info, energyIcon, font, out _energy);
        _starsGroup = AddCounter(_info, Icon("res://images/ui/combat/energy_star.png"), font, out _stars);
        AddPile(PileType.Draw, Icon("res://images/packed/combat_ui/draw_pile.png"), font, out _draw);
        AddPile(PileType.Discard, Icon("res://images/packed/combat_ui/discard_pile.png"), font, out _discard);
        AddPile(PileType.Exhaust, Icon("res://images/packed/combat_ui/exhaust_pile.png"), font, out _exhaust);
        this.AddChildSafely(_info);
        _runInfo = new HBoxContainer { Name = "RunInfo", MouseFilter = MouseFilterEnum.Ignore };
        _runInfo.AddThemeConstantOverride("separation", 16);
        AddCounter(_runInfo, IconOn(bar?.Hp), font, out _hp);
        AddCounter(_runInfo, IconOn(bar?.Gold), font, out _gold);
        this.AddChildSafely(_runInfo);
        _potions = new HBoxContainer { Name = "Potions", MouseFilter = MouseFilterEnum.Ignore };
        _potions.AddThemeConstantOverride("separation", 4);
        this.AddChildSafely(_potions);

        this.AddChildSafely(BuildHeader(color, font, energyIcon));

        _grip = new Control
        {
            Name = "Grip",
            Size = new Vector2(gripSize, gripSize),
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Fdiagsize
        };
        _grip.Draw += DrawGrip;
        _grip.GuiInput += OnGripInput;
        this.AddChildSafely(_grip);
    }

    private Control BuildHeader(Color color, Font? font, Texture2D? energyIcon)
    {
        Panel header = new()
        {
            Name = "Header",
            MouseFilter = MouseFilterEnum.Stop,
            MouseDefaultCursorShape = CursorShape.Move
        };
        header.SetAnchorsPreset(LayoutPreset.TopWide);
        header.OffsetBottom = headerHeight;
        header.AddThemeStyleboxOverride("panel", Box(headerColor, color));
        header.GuiInput += e => OnHeaderInput(header, e);

        HBoxContainer row = new() { Name = "Row", MouseFilter = MouseFilterEnum.Ignore };
        row.SetAnchorsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = 10f;
        row.OffsetRight = -5f;
        row.AddThemeConstantOverride("separation", 8);
        header.AddChildSafely(row);

        Label name = Text(font, 20, color);
        name.Name = "Player";
        name.Text = SpectateController.GetDisplayName(Player);
        row.AddChildSafely(name);

        _status = Text(font, 16, dimTextColor);
        _status.Name = "Status";
        _status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _status.ClipText = true;
        _status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChildSafely(_status);

        // Only while minimised: the row under the hand says the same and more.
        _compactInfo = new HBoxContainer { Name = "Compact", MouseFilter = MouseFilterEnum.Ignore };
        _compactInfo.AddThemeConstantOverride("separation", 10);
        AddCounter(_compactInfo, energyIcon, font, out _compactEnergy);
        _compactCards = Text(font, 16, textColor);
        _compactInfo.AddChildSafely(_compactCards);
        row.AddChildSafely(_compactInfo);

        _viewButton = NSpectateWindowButton.Create(NSpectateWindowButton.Kind.View, ToggleFullView);
        _buttons = new[]
        {
            _viewButton,
            NSpectateWindowButton.Create(NSpectateWindowButton.Kind.Minimise, ToggleMinimised),
            NSpectateWindowButton.Create(NSpectateWindowButton.Kind.Expand, () => MiniWindows.Expand(Player)),
            NSpectateWindowButton.Create(NSpectateWindowButton.Kind.Close, () => MiniWindows.Close(Player))
        };
        foreach (NSpectateWindowButton button in _buttons)
        {
            row.AddChildSafely(button);
        }
        return header;
    }

    /// <summary>What the button under our mouse does, said on the top bar while it is there.</summary>
    private string? Hint()
    {
        for (int i = 0; i < _buttons.Length; i++)
        {
            if (_buttons[i].IsHovered)
            {
                return i switch
                {
                    0 => _layout.FullView ? Texts.Get("SHOW_HAND") : Texts.Get("SHOW_FIGHT"),
                    1 => _layout.Minimised ? Texts.Get("RESTORE") : Texts.Get("MINIMISE"),
                    2 => Texts.Get("FULL_SCREEN"),
                    _ => Texts.Get("CLOSE")
                };
            }
        }
        return null;
    }

    private static StyleBoxFlat Box(Color fill, Color border)
    {
        StyleBoxFlat box = new() { BgColor = fill, BorderColor = new Color(border, 0.85f) };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(6);
        return box;
    }

    private static Label Text(Font? font, int size, Color color)
    {
        Label label = new()
        {
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        if (font != null)
        {
            label.AddThemeFontOverride("font", font);
        }
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", outlineColor);
        label.AddThemeConstantOverride("outline_size", 4);
        return label;
    }

    private static Control AddCounter(Control row, Texture2D? icon, Font? font, out Label count)
    {
        HBoxContainer group = new() { MouseFilter = MouseFilterEnum.Ignore };
        group.AddThemeConstantOverride("separation", 4);
        group.AddChildSafely(new TextureRect
        {
            Texture = icon,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            CustomMinimumSize = new Vector2(24f, 24f),
            MouseFilter = MouseFilterEnum.Ignore
        });
        count = Text(font, 18, textColor);
        group.AddChildSafely(count);
        row.AddChildSafely(group);
        return group;
    }

    /// <summary>A counter that opens its pile in the window, and closes it again.</summary>
    private void AddPile(PileType pile, Texture2D? icon, Font? font, out Label count)
    {
        Control counter = AddCounter(_info, icon, font, out count);
        counter.MouseFilter = MouseFilterEnum.Stop;
        counter.MouseDefaultCursorShape = CursorShape.PointingHand;
        counter.MouseEntered += () => _hoveredPile = pile;
        counter.MouseExited += () => _hoveredPile = _hoveredPile == pile ? PileType.None : _hoveredPile;
        counter.GuiInput += inputEvent =>
        {
            // On release, like the game's own buttons, so there is still time to slide off it.
            if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } press
                && new Rect2(Vector2.Zero, counter.Size).HasPoint(press.Position))
            {
                Safe.Run("open a pile in a mini window", () => TogglePile(pile));
            }
        };
        _pileCounters[pile] = counter;
    }

    private void TogglePile(PileType pile)
    {
        if (_pile.Pile == pile)
        {
            _pile.Close();
        }
        else
        {
            _pile.Open(pile);
        }
        _showing = WhatToShow();
        ApplyLayout();
        _pile.Refresh(Player);
    }

    private static string PileName(PileType pile)
    {
        return Texts.Get(pile switch
        {
            PileType.Draw => "DRAW_PILE",
            PileType.Discard => "DISCARD_PILE",
            _ => "EXHAUST_PILE"
        });
    }

    /// <summary>The wheel over an open pile. Over anything else it does nothing, as before.</summary>
    public override void _GuiInput(InputEvent inputEvent)
    {
        base._GuiInput(inputEvent);
        if (_showing != Showing.Pile || _layout.Minimised || inputEvent is not InputEventMouseButton { Pressed: true } wheel)
        {
            return;
        }
        int way = wheel.ButtonIndex switch
        {
            MouseButton.WheelUp => -1,
            MouseButton.WheelDown => 1,
            _ => 0
        };
        if (way != 0)
        {
            const float rowsPerNotch = 0.5f;
            _pile.Scroll(way * rowsPerNotch);
            AcceptEvent();
        }
    }

    private static Texture2D? Icon(string path)
    {
        return Safe.Run<Texture2D?>("load a mini window icon", () => ResourceLoader.Load<Texture2D>(path), null);
    }

    /// <summary>The icon a part of the top bar shows.</summary>
    private static Texture2D? IconOn(Node? part)
    {
        return part == null || !GodotObject.IsInstanceValid(part)
            ? null
            : part.FindChildren("*", owned: false).OfType<TextureRect>().FirstOrDefault(t => t.Texture != null)?.Texture;
    }

    public override void _Ready()
    {
        base._Ready();
        _screen = GetViewportRect().Size;
        _screenView?.SetScreen(_screen);
        ApplyLayout();
    }

    // ---- Moving and sizing. ----

    private void ApplyLayout()
    {
        // Never so narrow that their potions end up on top of the numbers.
        float potions = _potions.GetCombinedMinimumSize().X;
        float numbers = (CombatState != null ? _info : _runInfo).GetCombinedMinimumSize().X;
        float needed = infoMargin + numbers + infoMargin + potions + gripSize;
        float width = Mathf.Clamp(WantedWidth, Mathf.Max(minWidth, needed), maxWidth);
        Vector2 stage = StageSize;
        float scale = width / stage.X;
        float stageHeight = stage.Y * scale;
        bool folded = IsFolded;
        bool fullView = _layout.FullView;
        bool fighting = CombatState != null;
        bool screenUp = _showing == Showing.Screen;
        bool pileUp = _showing == Showing.Pile;

        _stageClip.Visible = !folded;
        _info.Visible = !folded && fighting;
        _runInfo.Visible = !folded && !fighting;
        _potions.Visible = !folded;
        _grip.Visible = !folded;
        _compactInfo.Visible = _layout.Minimised && fighting;
        // Nothing to switch between while one of their screens is up, and nothing to minimise when folded already.
        _viewButton.Visible = !folded && !screenUp;
        _viewButton.On = fullView;
        _buttons[1].Visible = _layout.Minimised || !folded;
        _picture.Visible = !screenUp && !pileUp && fullView;
        _stage.Visible = !screenUp && !pileUp;
        _pile.Visible = pileUp;
        foreach ((PileType pile, Control counter) in _pileCounters)
        {
            counter.Modulate = pileUp && pile != _pile.Pile ? new Color(1f, 1f, 1f, 0.5f) : Colors.White;
        }
        _screenPicture.Visible = screenUp;

        Size = new Vector2(width, folded ? headerHeight : headerHeight + stageHeight + infoHeight);
        _stageClip.Position = new Vector2(0f, headerHeight);
        _stageClip.Size = new Vector2(width, stageHeight);
        _picture.Size = _stageClip.Size;
        _pile.Size = _stageClip.Size;
        _screenPicture.Position = -BoardRegion(_screen).Position * scale;
        _screenPicture.Size = _screen * scale;
        _stage.Size = stage;
        _stage.Scale = Vector2.One * scale;
        // In full view the stage is their whole screen, so that everything on it has the place it has there.
        _stage.Position = fullView ? -BoardRegion(_screen).Position * scale : Vector2.Zero;
        if (_hand != null)
        {
            _hand.Position = fullView ? new Vector2(_screen.X * 0.5f, _screen.Y) : handOrigin;
            _hand.SetBoard(fullView ? _screen : null);
        }
        _info.Position = new Vector2(infoMargin, headerHeight + stageHeight);
        _info.Size = new Vector2(width - infoMargin - gripSize, infoHeight);
        _runInfo.Position = _info.Position;
        _runInfo.Size = _info.Size;
        _potions.Position = new Vector2(width - gripSize - potions, _info.Position.Y);
        _potions.Size = new Vector2(potions, infoHeight);
        _grip.Position = Size - _grip.Size;
        KeepOnScreen();
    }

    /// <summary>
    /// Shown inside the screen without forgetting where it was put, so a smaller screen for one session doesn't lose
    /// the place it had on the big one. Their screens come up by themselves and can be a lot bigger than what was there, so
    /// those are brought all the way in, and the window goes back when they are done.
    /// </summary>
    private void KeepOnScreen()
    {
        Vector2 screen = GetViewportRect().Size;
        Vector2 position = new(
            Mathf.Clamp(Place.X, minOnScreen - Size.X, Mathf.Max(0f, screen.X - minOnScreen)),
            Mathf.Clamp(Place.Y, 0f, Mathf.Max(0f, screen.Y - headerHeight)));
        if (ShowsScreen)
        {
            position = Place.Clamp(Vector2.Zero, (screen - Size).Max(Vector2.Zero));
        }
        if (Position != position)
        {
            Position = position;
        }
    }

    private void ToggleMinimised()
    {
        _layout.Minimised = !_layout.Minimised;
        _pile.Close();
        _showing = WhatToShow();
        ApplyLayout();
        MiniWindows.SaveLayouts();
    }

    private void ToggleFullView()
    {
        _layout.FullView = !_layout.FullView;
        _showing = WhatToShow();
        ApplyLayout();
        if (_layout.FullView)
        {
            // It just grew, so bring the part that went off the screen back in.
            Vector2 before = Place;
            Vector2 room = (_screen - Size).Max(Vector2.Zero);
            Place = before.Clamp(Vector2.Zero, room);
            _movedFrom = Place == before ? null : before;
        }
        else if (_movedFrom is { } back)
        {
            Place = back;
            _movedFrom = null;
        }
        KeepOnScreen();
        MiniWindows.SaveLayouts();
    }

    /// <summary>Where on the screen a mouse event on one of our own parts happened.</summary>
    private static Vector2 OnScreen(Control part, InputEventMouse mouse)
    {
        return part.GetGlobalTransform() * mouse.Position;
    }

    private void OnHeaderInput(Control header, InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _dragging = press.Pressed;
                _grabbed = OnScreen(header, press) - GlobalPosition;
                if (!press.Pressed && _dragged)
                {
                    Place = Position;
                    MiniWindows.SaveLayouts();
                }
                _dragged = false;
                break;
            case InputEventMouseMotion motion when _dragging:
                _dragged = true;
                Place = OnScreen(header, motion) - _grabbed;
                _movedFrom = null;
                KeepOnScreen();
                break;
        }
    }

    private void OnGripInput(InputEvent inputEvent)
    {
        switch (inputEvent)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
                _resizing = press.Pressed;
                _grabbed = GlobalPosition + Size - OnScreen(_grip, press);
                if (!press.Pressed)
                {
                    MiniWindows.SaveLayouts();
                }
                break;
            case InputEventMouseMotion motion when _resizing:
                // The shape is fixed, so the width decides; whichever way the corner is pulled further wins.
                Vector2 corner = OnScreen(_grip, motion) + _grabbed - GlobalPosition;
                Vector2 stage = StageSize;
                float byHeight = (corner.Y - headerHeight - infoHeight) * stage.X / stage.Y;
                WantedWidth = Mathf.Clamp(Mathf.Max(corner.X, byHeight), minWidth, maxWidth);
                ApplyLayout();
                break;
        }
    }

    private void DrawGrip()
    {
        const float edge = gripSize - 5f;
        for (int i = 1; i <= 3; i++)
        {
            float reach = 4f * i;
            _grip.DrawLine(new Vector2(edge - reach, edge), new Vector2(edge, edge - reach), dimTextColor, 1.5f,
                antialiased: true);
        }
    }

    // ---- What it shows. ----

    /// <summary>Called every frame by <see cref="NSpectateWindows" /> while the windows are on screen.</summary>
    /// <param name="screen">A control covering the whole screen, which their cursor is read against.</param>
    /// <param name="realHand">Our own hand, while there is a fight.</param>
    /// <param name="picture">The room, for full view and behind their screens.</param>
    public void Refresh(Control screen, NPlayerHand? realHand, Texture2D? picture)
    {
        Vector2 size = GetViewportRect().Size;
        bool changed = KeepUpWithFight(realHand) | KeepUpWithPotions() | _screen != size;
        _screen = size;
        // Minimised there is nobody to look at it, so no copy is kept up either. On the map they may have left a choice
        // open behind it, which is not what they are looking at.
        _screenView?.SetScreen(size);
        _screenView?.Follow(_layout.Minimised || SpectateController.IsOnMap(Player) ? null : Player);
        Showing showing = WhatToShow();
        if (changed || showing != _showing)
        {
            _showing = showing;
            ApplyLayout();
        }
        KeepOnScreen();
        if (_picture.Texture != picture)
        {
            _picture.Texture = picture;
        }
        RefreshScreen(picture);
        _pile.Refresh(Player);
        _buttons[2].Visible = SpectateController.CanSpectate(Player);
        if (_hand == null || CombatState == null)
        {
            Set(_hp, $"{Player.Creature.CurrentHp}/{Player.Creature.MaxHp}");
            Set(_gold, Player.Gold.ToString());
            Set(_status, Hint() ?? Status(default));
            return;
        }

        PeerInputSynchronizer? sync = RunManager.Instance.InputSynchronizer;
        RemotePlay play = sync == null ? default : RemotePlay.Read(Player, sync, screen);

        _hand.SetRemoteHovered(SpectateConfig.MirrorHover ? play.Card : null);
        if (SpectateConfig.ShowCardPlayVisuals)
        {
            _hand.SetPlayState(play.Card, play.Visual, play.Cursor, play.Aimed?.Entity);
        }
        else
        {
            _hand.SetPlayState(null, NSpectateHand.PlayVisual.None, Vector2.Zero, null);
        }

        bool aiming = ShowsBoard && SpectateConfig.ShowCardPlayVisuals && play.IsTargeting;
        RefreshArrow(aiming, play);
        RefreshCursor(ShowsBoard && !aiming);

        string energy = $"{CombatState.Energy}/{CombatState.MaxEnergy}";
        Set(_energy, energy);
        Set(_compactEnergy, energy);
        int cards = CombatState.Hand.Cards.Count;
        Set(_compactCards, cards == 1 ? "1 card" : $"{cards} cards");
        _starsGroup.Visible = CombatState.Stars > 0 || Player.Character.ShouldAlwaysShowStarCounter;
        Set(_stars, CombatState.Stars.ToString());
        Set(_draw, PileType.Draw.GetPile(Player).Cards.Count.ToString());
        Set(_discard, PileType.Discard.GetPile(Player).Cards.Count.ToString());
        Set(_exhaust, PileType.Exhaust.GetPile(Player).Cards.Count.ToString());
        PileType named = _hoveredPile != PileType.None ? _hoveredPile : _pile.Pile;
        Set(_status, Hint() ?? (named != PileType.None ? PileName(named) : Status(play)));
    }

    /// <summary>
    /// A pile we opened first, since we asked for it. Then in the order they cover each other for them: a screen of
    /// theirs, then the fight.
    /// </summary>
    private Showing WhatToShow()
    {
        if (_pile.Pile != PileType.None)
        {
            return Showing.Pile;
        }
        if (!_layout.Minimised && _screenView is { IsUp: true })
        {
            return Showing.Screen;
        }
        return CombatState == null ? Showing.Nothing : _layout.FullView ? Showing.Fight : Showing.Hand;
    }

    /// <summary>A hand for every fight they are in with us, and none in between.</summary>
    /// <returns>Whether that changed.</returns>
    private bool KeepUpWithFight(NPlayerHand? realHand)
    {
        PlayerCombatState? combat = realHand != null && MiniWindows.IsFightingWith(Player)
            ? Player.PlayerCombatState
            : null;
        if (combat == CombatState && (combat == null || realHand == _realHand))
        {
            return false;
        }
        CombatState = combat;
        _movedFrom = null;
        _pile.Close();
        _hoveredPile = PileType.None;
        _realHand = combat == null ? null : realHand;
        _hand?.QueueFreeSafely();
        _hand = null;
        _arrow?.QueueFreeSafely();
        _arrow = null;
        _arrowAimed = null;
        _cursor.Visible = false;
        if (combat != null)
        {
            _hand = NSpectateHand.CreateWindowed(realHand!);
            _stage.AddChildSafely(_hand);
            _stage.MoveChildSafely(_hand, 0);
            _hand.Bind(Player);
        }
        return true;
    }

    /// <returns>Whether the potions they are holding changed.</returns>
    private bool KeepUpWithPotions()
    {
        List<PotionModel> held = Player.PotionSlots.OfType<PotionModel>().ToList();
        if (held.SequenceEqual(_shownPotions))
        {
            return false;
        }
        foreach (Node old in _potions.GetChildren())
        {
            _potions.RemoveChildSafely(old);
            old.QueueFreeSafely();
        }
        _shownPotions.Clear();
        foreach (PotionModel potion in held)
        {
            _potions.AddChildSafely(new TextureRect
            {
                Texture = Safe.Run<Texture2D?>("load a potion for a mini window", () => potion.Image, null),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                CustomMinimumSize = new Vector2(potionSize, potionSize),
                MouseFilter = MouseFilterEnum.Ignore
            });
            _shownPotions.Add(potion);
        }
        return true;
    }

    private void RefreshScreen(Texture2D? room)
    {
        if (_screenView == null)
        {
            return;
        }
        if (!ShowsScreen)
        {
            _screenView.Rest();
            return;
        }
        float stretch = GetViewport().GetFinalTransform().Scale.X;
        _screenView.Draw(room, BoardRegion(_screen), Size.X * stretch);
        _screenPicture.Texture ??= _screenView.Picture;
    }

    /// <summary>The windows are off the screen for now, so nothing needs drawing.</summary>
    /// <param name="letGo">Whether to take down the copy of their screen too, as when full screen has one of its own.</param>
    public void Rest(bool letGo)
    {
        _screenView?.Rest();
        if (letGo)
        {
            _screenView?.Follow(null);
        }
    }

    /// <summary>Their targeting arrow, from the card they are aiming to their cursor, in full view.</summary>
    private void RefreshArrow(bool aiming, RemotePlay play)
    {
        if (!aiming || play.Card == null || _hand?.GetCardCenter(play.Card) is not { } card)
        {
            if (_arrow is { Visible: true })
            {
                _arrow.Visible = false;
                _arrow._currentArrowPos = null;
                _arrow.SetHighlightingOff();
                _arrowAimed = null;
            }
            return;
        }
        if (_arrow == null)
        {
            // The game's own, driven by hand as in NSpectateOverlay: its way of starting would hide our mouse.
            _arrow = new NTargetingArrow { Name = "Arrow", Visible = false };
            _stage.AddChildSafely(_arrow);
        }
        _arrow._followMouse = false;
        _arrow._fromControl = null;
        _arrow._fromPos = _stage.GetGlobalTransform().AffineInverse() * card;
        if (!_arrow.Visible)
        {
            _arrow._currentArrowPos = _arrow._fromPos;
            _arrow.Visible = true;
        }
        _arrow.UpdateDrawingTo(play.Cursor);
        if (play.Aimed != _arrowAimed)
        {
            _arrowAimed = play.Aimed;
            if (_arrowAimed == null)
            {
                _arrow.SetHighlightingOff();
            }
            else
            {
                _arrow.SetHighlightingOn(!_arrowAimed.Entity.IsPlayer);
            }
        }
    }

    /// <summary>
    /// Their cursor, in full view. The game already shows one for every teammate and eases it along, so this is only a
    /// second drawing of it, in the same place on the board in the window.
    /// </summary>
    private void RefreshCursor(bool show)
    {
        NRemoteMouseCursor? theirs = show ? NGame.Instance?.RemoteCursorContainer?.GetCursor(Player.NetId) : null;
        if (theirs == null || !GodotObject.IsInstanceValid(theirs) || theirs._textureRect is not { } image)
        {
            _cursor.Visible = false;
            return;
        }
        _cursor.Visible = true;
        _cursor.Texture = image.Texture;
        _cursor.Size = image.Size;
        _cursor.Position = theirs.GlobalPosition + image.Position;
    }

    private static void Set(Label label, string text)
    {
        if (label.Text != text)
        {
            label.Text = text;
        }
    }

    private string Status(RemotePlay play)
    {
        if (Player.Creature is not { IsAlive: true })
        {
            return Texts.Get("DEFEATED");
        }
        if (play.IsTargeting)
        {
            return play.Aimed == null ? Texts.Get("AIMING") : Texts.Get("AIMING_AT", "Target", play.Aimed.Entity.Name);
        }
        if (HandSelection.GetChoice(Player) != null)
        {
            return Texts.Get("CHOOSING_CARDS");
        }
        if (NSpectateRunUi.DescribeScreen(Player) is { } where)
        {
            return where;
        }
        return CombatState != null && CombatManager.Instance.IsPlayerReadyToEndTurn(Player) ? Texts.Get("TURN_ENDED") : "";
    }
}

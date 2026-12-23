# Co-op Spectate

A [Slay the Spire 2](https://store.steampowered.com/app/2868840) mod that lets you watch your co-op teammates as if you
were sitting next to them, for the whole run: their turn in combat, their rewards, the shop, events and every card
choice in between, live.

Also on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3808076656).

## What you see

- **Their combat**: their hand in place of yours, the card they're hovering raised, every card they pick up and aim,
  and their piles, energy and stars. Cards move like yours do: drawn from the pile, discarded, exhausted, shuffled.
- **Their choices**: discarding or exhausting from their hand, picking one of three cards, upgrading, removing or
  transforming cards, choosing from their draw or discard pile.
- **Their screens outside combat**: rewards, card rewards, shop (prices and what they've bought), events (Neow and the
  Crystal Sphere included) and their options at the rest site.
- **Their top bar**: relics, potions, gold, HP, portrait and deck.
- **Their cursor** on top of all of it.

Everything shown is the game's own screen filled with their cards, so it looks exactly like theirs.

## How to spectate

- Click a **player box** on the right edge of the screen to watch that player; click it again to stop (click your own
  to come back).
- Click the **window button** next to the eye in the party list, or **middle click** a player box (or in combat the
  teammate), to watch them in a mini window instead (see below).
- End your turn and you automatically follow a teammate who is still playing.
- If you die you keep watching whoever is still alive.
- Hold **right click** and drag to draw on the watched player's screen. Lines fade on their own.
- The forge's **View Upgrades** box also appears on card rewards and on the draw, discard and exhaust piles.

Look, don't touch: nothing you see can be played, bought or picked. The mod doesn't affect gameplay, so you can play
with people who don't have it, although a few things (drawing, their shop, the Crystal Sphere, cards they mark before
confirming) only come through when your teammate has it too. Every feature can be turned off in the mod settings.

## Mini windows

Watch your teammates in small windows over your own screen while you keep playing. One per teammate, as many as you like.

- In combat a window shows their hand. The **screen button** on it switches between that and the whole fight, with their
  hand, their cursor and their targeting arrow in front of it.
- Outside combat it shows the screen they have open: rewards, card choices, shop, events and the rest site. Cards they
  have to choose from during a fight show up in it too.
- When they have nothing open, or are on the map, it folds to its top bar.
- Drag a window by its top bar and resize it from the corner. It remembers its size, its view and its
  place, with a place of its own for outside combat.
- Minimise it to its top bar, expand it to full screen, or close it.
- Along the bottom it shows the potions they are holding.
- Click their draw, discard or exhaust pile there to look through it in the window, and again to close it.
- Point at a card, relic or potion to read it at full size.
- While you play a card of your own the windows fade and let your mouse through.

They stay open from room to room until you close them, and over your map too, so you can see what everybody is still busy
with.

## Install

Requires [BaseLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3737335127) 3.4.10 or newer and
Slay the Spire 2 v0.111.1 or newer.

- **Steam Workshop**: subscribe to the item above.
- **Manually**: download the latest zip from [Releases](../../releases) and extract it into
  `<Slay the Spire 2>/mods/`. The zip holds a `SpectateMod` folder, so
  `SpectateMod.dll`, `SpectateMod.json` and `SpectateMod.pck` end up together in `mods/SpectateMod/`.

## Reporting a bug

Open **Mod Configuration**, pick **Co-op Spectate** and click **Copy error report** under *Troubleshooting*, then paste
it in a [new issue](../../issues) along with what you were doing. The report holds the game and mod versions, your list
of mods and the errors of the current and previous sessions. It never includes your Steam ID or your Windows user name.

## Building

You need the .NET 9 SDK, Slay the Spire 2 installed, and MegaDot / Godot 4.5.1 (mono) to export the `.pck`.

1. Set `GodotPath` in `Directory.Build.props`, and `Sts2Path` if the game isn't found automatically.
2. Run `dotnet publish SpectateMod.csproj`. The `.dll` and `.pck` land in the game's `mods/SpectateMod` folder.

`tools/` has scripts to run a host and a client on one machine for testing, and to publish to the Workshop.

## AI use

Parts of this mod were written with the help of an AI coding assistant (Claude). I direct the design, review the
changes and test them in real co-op runs before releasing. Contributions made with AI help are welcome as long as
you've read and tested them yourself. You are responsible for the code you submit.

## License

[CC BY-NC-SA 4.0](LICENSE): you can read, modify and share the code, giving credit, for non-commercial use only,
and anything you share based on it must use the same license. This is source-available rather than OSI "open source",
because commercial use isn't allowed.

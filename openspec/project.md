# Project Context

## Purpose
Waygate lets a group play Dungeons & Dragons style campaigns remotely. Anyone can create a campaign on
their own machine and is its Dungeon Master (DM). The DM hosts a hub; players join it.

Waygate supports the DM and never restricts them. Rules suggest, warn and automate; the DM can override
every value, result and turn at any time.

## Tech Stack
- .NET 11, C# latest, nullable enabled; build rules taken from Idefix (`.editorconfig`,
  `Directory.*.props`, `BannedSymbols.txt`, SLNX, StyleCop + Sonar, warnings as errors)
- Uno Platform, single project, `net11.0-desktop` (Skia) for Windows, macOS and Linux
- ASP.NET Core SignalR hub, hosted inside the DM's app
- SQLite, one file per campaign; pictures stored once by content hash
- SkiaSharp for dice, maps, the graph and theme effects
- Semantic Kernel with the OpenAI connector for any OpenAI-compatible endpoint
- xUnit v3 on Microsoft.Testing.Platform; Velopack for releases

Difference from Idefix: Idefix targets the Windows App SDK only. Players may use macOS or Linux, so
Waygate uses the Skia desktop target. A test build confirmed that it can host the hub in-process.

## Projects
- `src/Waygate.Core` – domain records, events, rules engine, dice. Pure logic, no third-party dependencies.
- `src/Waygate.Infrastructure` – SQLite, hub, client connection, AI, rule pack loading.
- `src/Waygate.App` – Uno UI for both roles.
- `tests/Waygate.ApiTests` – public API tests with a real hub, real clients and real files.

## Architecture Decisions

### The hub is the only authority
- Every change is an event in an append-only log on the DM's machine. Current state is derived from it.
  This gives logs, undo, reconnect and crash recovery from one mechanism.
- A player's machine keeps a copy of what that player may see. It is a cache, not a second master, so
  there are no merge conflicts and a lost laptop costs nothing.
- Offline, a player can edit only their own character draft and notes. These are sent on reconnect.
- The DM's file is the one that matters, so the app writes automatic rotating backups and can export a campaign.

### Hidden means not sent
Locked content never leaves the hub. Filtering happens per player on the hub, never in the player's UI.
This includes hidden tokens, dice the DM rolls in secret, and names inside unlocked text that refer to
something still locked.

### The hub rolls the dice
The player clicks; the hub draws the result from a cryptographic random source and sends result,
animation seed and dice skin to everyone. All clients see the same throw and nobody can fake one.
The DM can roll secretly, change a result, or accept a number rolled with physical dice.

### Rules are data
A rule pack is a folder with JSON and pictures: species, classes, backgrounds, feats, spells, items,
creatures, conditions. A pack can extend another and rename its terms (race → house).

- **Base pack**: SRD 5.1 (CC-BY-4.0). Both rulebooks only describe changes to 5e and rely on it for
  combat, conditions and creatures.
- **Encounter budgets**: from SRD 5.2.1 (CC-BY-4.0).
- **Wizard and pirate packs**: derived from fan-made rulebooks, kept in `packs/private/`, never committed.

Each ability states how far it is automated:

| Level | Behaviour |
| --- | --- |
| Full | Range, attack roll or save, damage and conditions are applied |
| Assisted | Waygate asks for the rolls; the DM applies the effect |
| Text | The description is shown; the DM decides |

Every ability works from day one as Text and moves up over time.

### Reaching the hub
A home router normally blocks incoming connections. An invite therefore carries several addresses:
the local network, an optional tunnel, and any address the DM enters (port forwarding, VPN).
Each invite holds a secret; the DM confirms a new player once.

### AI
- First: an endpoint and API key per user, as in Idefix. Works with hosted models and local Ollama.
- Later: an MCP server exposing the same tools to external assistants. It listens on the local machine
  only, on a different port from the hub, so a tunnel never exposes it.
- AI proposes changes; the DM accepts them. Players' AI sees only what the player sees.
- API keys stay on their owner's machine in the operating system's secret store.

### Voice
Not part of Waygate. Groups use Discord or similar.

## Domain Context
- **Catalog entry** – person, creature, faction, location, item, event, quest, secret, handout or map.
  Locations nest (region → town → building → room). Custom types are possible.
- **Snippet** – a paragraph of an entry and the smallest thing that can be unlocked.
- **Reference** – `@name` inside text. Creates a link in the graph automatically.
- **Relation** – an explicit, labelled link ("member of", "hates").
- **Alias** – the name players know until the DM reveals the real one.
- **Unlock** – makes a snippet, name or picture known to chosen characters and writes it to their logs.
- **Player character** – created by the DM as an empty seat, filled in by a player, then reviewed:
  Draft → Submitted → Changes requested → Submitted → Approved. Can be deactivated or removed.
- **Check** – ability, target number and chosen characters. The target number is shown to players only if the DM wants.
- **Encounter** – creatures, map and placement prepared in advance. "Adjust to level" shows before and
  after and changes nothing until the DM accepts.
- **Scene** – what players currently see: a picture, a map with tokens, or a battle.

## Themes
A theme is colours, type, sounds, effects and dice. Public themes are original work: **Pirate**,
**Wizard** and a neutral **Tavern**. No names, logos or artwork from existing franchises.
Dice are real 3D shapes drawn with Skia, thrown differently per theme.

## Project Conventions
Code style, testing strategy and CUPID follow Idefix `openspec/project.md`.

### Screens
- A screen is a function of the campaign state, written in C#. Documents are immutable, so a section
  (`Live`) compares the documents it shows and rebuilds itself only when one changed. This replaces the
  view models and `x:Bind` used in Idefix, which would copy every document into a second, mutable shape.
- Editors use `Draft`: edits are functions replayed on the newest version of a document.
- UI text is English.

### Git Workflow
- Work happens on `develop`. A merge into `main` builds Windows, macOS and Linux and publishes a release
  named `<date>-<build id>`, for example `2026-12-24-17`.
- Commits are authored only as `Binerdy`, without co-author trailers or
  tool-generated footers.
- Rename files with `git mv`, committing the pure rename separately from content changes.

## Important Constraints
- Rulebook PDFs and anything derived from them are never committed.
- SRD content carries the attribution its licence requires.
- No telemetry. Nothing leaves the machine except to the hub, a tunnel or an AI endpoint the user chose.
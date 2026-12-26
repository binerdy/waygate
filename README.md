# Waygate

A free, open source home for remote D&D-style campaigns. The Dungeon Master hosts the campaign on their own
computer, players join with an invitation. Voice stays where it already is, for example on Discord.

- **For the Dungeon Master** – people, places, items, quests and secrets that link to each other (`@name`), a graph
  to find your way around, pictures, maps with a grid, prepared or quickly suggested battles, and an optional AI
  assistant that only ever suggests. You can change every number, any time.
- **For players** – build a character, get it reviewed, throw your own dice, see on the map what you can do on your
  turn, and keep notes about everything you have discovered.
- **Between the evenings** – players can open their character while nobody hosts and change everything about it: the build,
  pictures, belongings, hit points, spell slots, notes. When both are back, the Dungeon Master sees what would change
  and approves it or comments. Until then the hero plays on as it is.
- **Your character stays yours** – a key on your computer proves who you are and never leaves it. The Dungeon Master can
  unlock a character, for example for a player with a new computer.
- **Reviews that show what is new** – the Dungeon Master comments on a character, the player answers, and the next review
  starts with everything that is different since then.
- **Meeting in person?** – save one character or the whole party as a PDF: a sheet with boxes to fill in, attacks,
  spells with their full text, belongings and the story.
- **Decide fast** – when it is your turn to roll, attack or react, you see your options as a graph: every way open to
  you, what helps, and what it changes. Feats, class features, spells and items speak up by themselves when their moment
  comes, and the Dungeon Master can give a hero or an item a trigger of its own.
- **What happened so far** – after an evening the Dungeon Master turns the log into a record, by hand or with the
  assistant, and publishes it to the players.
- **A look for every campaign** – Tavern, Pirate, Wizard, or your own picture, colours, moving air, dice and sounds. What
  happens in the rules can be seen and heard. Players always see the look the Dungeon Master chose.
- **English, German, French and Italian** – the app follows your computer or your choice. Rule texts stay in English.
- **Notes that connect** – what players write links their hero to people and places in the Dungeon Master's graph. The
  Dungeon Master can add what they missed.
- **Dice you can trust** – the Dungeon Master rolls in secret unless they say otherwise and can reveal any throw later,
  with the time it was made. Players may always use real dice; the log says so.
- **Hidden means not sent** – what players do not know yet never leaves the Dungeon Master's computer.

## Install

Download the file for your system from the [releases](https://github.com/binerdy/waygate/releases):
Windows (x64), macOS (Apple silicon) or Linux (x64). The packages are not signed, so Windows and macOS ask
for confirmation the first time.

Waygate updates itself when it starts. If a new release appears while it is open, a button offers it, so nobody is
interrupted in the middle of a session. Waygate says so when someone in the campaign uses a different version.

## Play together

1. The Dungeon Master creates a campaign and chooses on the **Players** page who can join: players in the same
   network, or players anywhere.
2. The Dungeon Master sends the invitation. Players choose **Join with an invitation** and paste it. The Dungeon
   Master lets every new player in once.

For players anywhere, Waygate opens a free tunnel with [cloudflared](https://github.com/cloudflare/cloudflared). If it is
not installed, Waygate asks and then downloads one exact version, which it checks before it runs. The traffic passes
through Cloudflare, and the address changes every time the campaign is opened, so players need the new invitation.
Without Cloudflare it works too: forward port 5230 in the router and add the public address to the invitation, or use a
shared VPN such as Tailscale.

## Your files

A campaign is a folder of text files, one for each person, place, map, hero or note, and any text editor can change
them. Waygate notices a saved file while the campaign is open. It writes the file anew when something in it changes in
the app, so your own remarks in it do not last. An exported campaign (`.waygate`) is the same folder as a zip file.

One campaign can have several playthroughs, each with its own heroes, notes, battles and log. The world is shared.

Players get readable copies of what they know. The Dungeon Master's computer decides: changes to those copies are
overwritten.

## Try it

[The Thirteenth Stroke](demos/the-thirteenth-stroke.waygate) is a complete mystery at a school of magic for 3 to 5
heroes. Download it and choose **Import a campaign file**.

## Bundles

A campaign of your own does not have to start empty. Under **Bundles** the Dungeon Master downloads boxes of building
blocks for tavern, pirate and wizard campaigns: pictures, maps, people, creatures, items and story ideas, all made for
Waygate. Pick what you like and link it yourself. Every campaign file can be opened there too, so you can also take
things over from another campaign.

## AI is optional

The easy way is **AI on this computer** under **Settings**: one click loads
[llama.cpp](https://github.com/ggml-org/llama.cpp) for texts and
[stable-diffusion.cpp](https://github.com/leejet/stable-diffusion.cpp) for pictures (both MIT) with a model for each
(Gemma 4 and FLUX.2 klein 4B, both Apache 2.0). Every file is checked before it is used, the programs run only while they
are needed, and new versions come by themselves.

Or enter any OpenAI-compatible endpoint, hosted or local. Texts and pictures can come from different providers, each with
a key of its own, for example pictures from Google Gemini. The keys stay on your computer: encrypted on Windows,
in a file only you can read elsewhere.

The Dungeon Master and every player have an **Assistant** of their own. It knows only what its owner may see, and it only
suggests: a character, an answer to the Dungeon Master's comments, the next move in a battle. Nothing happens until you
accept it. Other AI apps can do the same through a local MCP server, which you switch on under **Assistant**.

## Rule packs

Rules are folders with JSON files. Waygate contains one basic pack. Put your own into a `packs` folder in Waygate's data
folder. Please only share packs you have the right to share.

## Build

```
dotnet test --solution Waygate.slnx
dotnet run --project src/Waygate.App
```

Work happens on `develop`. Merging into `main` publishes a release named `<date>.<build id>`.

## Licence and credits

The code is under the [MIT licence](LICENSE).

This work includes material taken from the System Reference Document 5.1 ("SRD 5.1") by Wizards of the Coast LLC and
available at https://dnd.wizards.com/resources/systems-reference-document. The SRD 5.1 is licensed under the Creative
Commons Attribution 4.0 International License available at https://creativecommons.org/licenses/by/4.0/legalcode.

This work includes material from the System Reference Document 5.2.1 ("SRD 5.2.1") by Wizards of the Coast LLC,
available at https://www.dndbeyond.com/srd. The SRD 5.2.1 is licensed under the Creative Commons Attribution 4.0
International License, available at https://creativecommons.org/licenses/by/4.0/legalcode.

Descriptions were shortened and reworded, and rules were converted into data. From SRD 5.2.1 only the encounter budgets
are used.

Waygate is not affiliated with or endorsed by Wizards of the Coast or any other publisher.

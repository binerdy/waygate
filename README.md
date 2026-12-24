# Waygate

A free, open source table for remote D&D-style campaigns. The Dungeon Master runs the table on their own
computer, players join with an invitation. Voice stays where it already is, for example on Discord.

- **For the Dungeon Master** – people, places, items, quests and secrets that link to each other (`@name`), a graph
  to find your way around, pictures, maps with a grid, prepared or quickly suggested battles, and an optional AI
  assistant that only ever suggests. You can change every number, any time.
- **For players** – build a character, get it reviewed, throw your own dice, see on the map what you can do on your
  turn, and keep notes about everything you have discovered.
- **Hidden means not sent** – what players do not know yet never leaves the Dungeon Master's computer.

## Install

Download the file for your system from the [releases](https://github.com/binerdy/waygate/releases):
Windows (x64), macOS (Apple silicon) or Linux (x64). The packages are not signed, so Windows and macOS ask
for confirmation the first time.

Waygate updates itself when it starts. If a new release appears while it is open, a button offers it, so nobody is
interrupted in the middle of a session. Waygate says so when someone at the table uses a different version.

## Play together

1. The Dungeon Master creates a campaign and sends the invitation from the **Players** page.
2. Players paste it on the start page. The Dungeon Master lets every new player in once.
3. In the same network this just works. Otherwise Waygate needs one of these:
   - [cloudflared](https://github.com/cloudflare/cloudflared) installed on the Dungeon Master's computer; Waygate then offers a tunnel,
   - port 5230 forwarded in the router and the public address added to the invitation,
   - a shared VPN such as Tailscale.

## AI is optional

Enter any OpenAI-compatible endpoint under **Settings**, hosted or local (for example Ollama). The key stays on your
computer: encrypted on Windows, in a file only you can read elsewhere. Other AI apps can read the campaign and leave
suggestions through a local MCP server, which you switch on under **Assistant**.

## Rule packs

Rules are folders with JSON files. Waygate contains one basic pack. Put your own into a `packs` folder in Waygate's data
folder. Please only share packs you have the right to share.

## Build

```
dotnet test --solution Waygate.slnx
dotnet run --project src/Waygate.App
```

Work happens on `develop`. Merging into `main` publishes a release named `<date>-<build id>`.

## Licence and credits

The code is under the [MIT licence](LICENSE).

This work includes material taken from the System Reference Document 5.1 ("SRD 5.1") by Wizards of the Coast LLC and
available at https://dnd.wizards.com/resources/systems-reference-document. The SRD 5.1 is licensed under the Creative
Commons Attribution 4.0 International License available at https://creativecommons.org/licenses/by/4.0/legalcode.

Waygate is not affiliated with or endorsed by Wizards of the Coast or any other publisher.

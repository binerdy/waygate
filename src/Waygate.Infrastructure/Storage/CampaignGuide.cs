namespace Waygate.Infrastructure.Storage;

internal static class CampaignGuide
{
    private const string FileName = "READ ME.txt";

    private const string Text = """
        This folder is one Waygate campaign. Every .yaml file is plain text:
        open it with Notepad or any other text editor, change it and save it.
        If the campaign is open in Waygate, the change appears there at once.
        Undo in Waygate takes it back.

        campaign.yaml        name, summary, rules and look of the campaign
        story/               people, places, events, secrets ... one file each
        maps/                maps with grid, walls and markers
        battles/             prepared battles
        notes/               your notes about the campaign
        pictures/            normal picture files; put new ones here to add them
        start/               the heroes every new playthrough begins with
        playthroughs/        one folder for every group that plays the campaign:
            characters/      the heroes
            changes/         what players would like to change about them
            players/         who takes part
            notes/           notes of the players and yours about this group
            battles/         battles that are running or over
            records/         what happened so far, evening by evening
            known.yaml       who knows what
            tokens.yaml      where the heroes stand on the maps
            log.yaml         everything that happened
            system/          Waygate's own files (undo, invitation); leave them alone

        Good to know
        - Indent with spaces, never with tabs. Things that belong together
          start in the same column.
        - A file contains only what differs from the usual values.
        - Text over several lines starts with "|" and is indented.
        - "id" connects things. Never change it. To add something new, copy a
          file and change the name in it; Waygate gives the copy its own id.
        - Where another thing is meant (parentId, targetId, mapId ...) you can
          write its name instead of the id. In texts, write @[Name].
        - Everything after " # " is a remark. Waygate writes names there.
          Your own remarks disappear when Waygate saves that file again.
        - If Waygate cannot read a file, it tells you the file and the line and
          keeps using the last good version. A file it has to write anyway is
          kept as "... .yaml.broken".

        Players have such a folder too, with what they may see. It is replaced
        by yours whenever they are connected.

        """;

    public static void PutInto(string folder)
    {
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path))
        {
            File.WriteAllText(path, Text);
        }
    }
}

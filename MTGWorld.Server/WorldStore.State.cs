using System.Text.Json;
using System.Text.RegularExpressions;

namespace MTGWorld.Server;

/// <summary>What the client keeps here for a player, each thing under a key of its own: where they stand, what hour it is, whom they have beaten.</summary>
public sealed partial class WorldStore
{
    /// <summary>The most that can be kept under one key, in characters.</summary>
    public const int Largest = 200_000;

    /// <summary>Keys only the server writes: which set is out isn't for the page to say, nor which cards it has sold.</summary>
    static readonly HashSet<string> Kept = [ReleasedKey, RegretModule.At];

    [GeneratedRegex("^[a-z-]{1,32}$")]
    private static partial Regex Key();

    public string State(int player, string key) => Together(w => w.State(player, key));

    /// <summary>Keeps something for the client, in place of what was under that key.</summary>
    public void Keep(int player, string key, JsonElement value)
    {
        if (!Key().IsMatch(key ?? "") || Kept.Contains(key))
            throw new RefusedException("Nothing can be kept under that name.");
        var json = value.GetRawText();
        if (json.Length > Largest)
            throw new RefusedException("That is too much to keep.");
        if (Player(player) is null)
            throw new RefusedException("There is no such game.");
        Together(w => w.Put(player, key, json));
    }

    /// <summary>The latest set that is out in a player's game, by its place in the order.</summary>
    public int Released(int player) => Together(w => w.Released(player));
}

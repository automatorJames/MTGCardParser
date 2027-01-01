using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MTGWorld.Server;

/// <summary>What the client keeps here for a player, each thing under a key of its own: where they stand, what hour it is, whom they have beaten.</summary>
public sealed partial class WorldStore
{
    /// <summary>The most that can be kept under one key, in characters.</summary>
    public const int Largest = 200_000;

    /// <summary>Keys only the server writes: which set is out isn't for the page to say, nor which cards it has sold.</summary>
    static readonly HashSet<string> Kept = [ReleasedKey, RegretModule.At, Stir.Key, PocketModule.At];

    [GeneratedRegex("^[a-z-]{1,32}$")]
    private static partial Regex Key();

    public string State(int player, string key) => Together(w => w.State(player, key));

    /// <summary>The page that last kept something, and the how manieth of what it has sent that was. What is under way as a server stops is lost with it, so it is enough to know this here.</summary>
    readonly ConcurrentDictionary<(int Player, string Key), (string Page, long Nth)> _sent = new();

    /// <summary>Keeps something for the client, in place of what was under that key. A page that counts what it sends never has something older of its own take the place of something newer.</summary>
    public void Keep(int player, string key, JsonElement value, string page = null, long nth = 0)
    {
        if (!Key().IsMatch(key ?? "") || Kept.Contains(key))
            throw new RefusedException("Nothing can be kept under that name.");
        var json = value.GetRawText();
        if (json.Length > Largest)
            throw new RefusedException("That is too much to keep.");
        if (Player(player) is null)
            throw new RefusedException("There is no such game.");
        Together(w =>
        {
            // Whoever else would keep something here waits for this one to be done.
            w.State(player, key);
            if (page is not null && _sent.TryGetValue((player, key), out var last) && last.Page == page && last.Nth > nth)
                return;
            w.Put(player, key, json);
            _sent[(player, key)] = (page, nth);
        });
    }

    /// <summary>With how many lands in play both begin a duel on the road: two, or none where the player has chosen that in the settings, which the page keeps here.</summary>
    public int RoadLands(int player) => State(player, "lands") == "0" ? 0 : Balance.RoadLands;

    /// <summary>The latest set that is out in a player's game, by its place in the order.</summary>
    public int Released(int player) => Together(w => w.Released(player));
}

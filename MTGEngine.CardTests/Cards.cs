using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Text.Json;

namespace MTGEngine.CardTests;

/// <summary>
/// The cards the plays use, each read when a play first asks for it. They stand in Cards/cards.jsonl, which <c>tools/validate/fixture.py</c> writes from
/// the lowered corpus for the names the tests ask for. While tests are being written, CARD_CORPUS names the whole corpus instead (nothing to
/// add), and CARD_NAMES a file that gets the name of each card asked for.
/// </summary>
public static class Cards
{
    static readonly Lazy<Dictionary<string, string>> _lines = new(() =>
    {
        var lines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in new[] { Path.Combine(AppContext.BaseDirectory, "Cards", "cards.jsonl"), Environment.GetEnvironmentVariable("CARD_CORPUS") })
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
                foreach (var line in File.ReadLines(path))
                    lines[NameIn(line)] = line;
        return lines;
    });

    static readonly ConcurrentDictionary<string, Lazy<CardDefinition>> _cards = new(StringComparer.OrdinalIgnoreCase);

    static readonly Lock _writing = new();

    /// <summary>Every record begins with its name.</summary>
    static string NameIn(string line)
    {
        var reader = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(line[..Math.Min(line.Length, 400)]), isFinalBlock: false, default);
        reader.Read();
        reader.Read();
        reader.Read();
        return reader.GetString();
    }

    public static CardDefinition Named(string name) => _cards.GetOrAdd(name, x => new(() => Read(x))).Value;

    static CardDefinition Read(string name)
    {
        if (!_lines.Value.TryGetValue(name, out var line))
            throw new KeyNotFoundException($"No card named {name}: add it with tools/validate/fixture.py, or set CARD_CORPUS");
        if (Environment.GetEnvironmentVariable("CARD_NAMES") is { Length: > 0 } names)
            lock (_writing)
                File.AppendAllText(names, name + "\n");
        return CardDefinition.From(IrJson.Deserialize<CardRules>(Muted(name, line)));
    }

    /// <summary>
    /// For tools/validate/mute.py: with CARD_MUTE set to n, the cards named in the file CARD_MUTED lose what their nth line does (counted through both
    /// faces). A test that shows the line must then fail.
    /// </summary>
    static string Muted(string name, string line)
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("CARD_MUTE"), out var muted) || muted < 0 || !_muted.Value.Contains(name))
            return line;
        var card = System.Text.Json.Nodes.JsonNode.Parse(line);
        foreach (var text in new[] { card, card["Back"] }.Where(x => x is not null).SelectMany(x => x["Lines"].AsArray()).Skip(muted).Take(1))
            text["Abilities"] = new System.Text.Json.Nodes.JsonArray();
        return card.ToJsonString();
    }

    static readonly Lazy<HashSet<string>> _muted = new(() => new(File.ReadLines(Environment.GetEnvironmentVariable("CARD_MUTED")), StringComparer.OrdinalIgnoreCase));

    public static CardDefinition Vanilla(string name, string cost, int power, int toughness, params string[] subtypes) =>
        new(name, ManaCost.Parse(cost), [], ["Creature"], [.. subtypes], power, toughness, null, [], [], ManaCost.Parse(cost).Colored.Keys.ToImmutableHashSet());

    public static CardDefinition Basic(string name) =>
        new(name, ManaCost.Free, ["Basic"], ["Land"], [name], null, null, null, [], [], []);

    public static Deck DeckOf(string player, params (CardDefinition Card, int Count)[] cards) =>
        new(player, cards.SelectMany(x => Enumerable.Repeat(x.Card, x.Count)).ToImmutableList());
}

public static class GameExtensions
{
    public static PlayerState P0(this Game game) => game.State.Player(new PlayerId(0));

    public static PlayerState P1(this Game game) => game.State.Player(new PlayerId(1));

    public static GameObject Find(this Game game, string name, Zone? zone = null) =>
        game.State.Objects.Values.FirstOrDefault(x => x.Card.Name == name && (zone is null || x.Zone == zone));
}

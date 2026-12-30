using System.Reflection;
using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>So much less damage from every source of these sorts: a color, a creature type, Artifact, Flying, or Any.</summary>
public sealed record GearWard(int By, string[] From);

/// <summary>
/// What a piece of equipment does, or all that a player wears together. The numbers of two pieces are added up. Those with a percentage are in
/// hundredths. What the server has no part in (speed, road, wade, seen, light, chart, calm, stun) is the client's to do (src/world/systems/gear.ts).
/// </summary>
/// <param name="Life">More life in every duel on the road and in every dungeon.</param>
/// <param name="Deep">More life in dungeons alone.</param>
/// <param name="FoeLife">Less life for whoever one duels.</param>
/// <param name="Card">Cards more in the opening hand.</param>
/// <param name="Land">Lands more in play.</param>
/// <param name="Play">What is in play besides.</param>
/// <param name="RollYours">How often one may draw one's own stake anew before a duel, and the other's (RollTheirs).</param>
/// <param name="Keep">How likely one keeps the card that was staked when a duel is lost.</param>
/// <param name="PayOff">How much less it costs to be let off a duel.</param>
/// <param name="Coins">How much more a won duel pays, and a bounty (Bounty).</param>
/// <param name="Buy">How much less cards cost in shops, and how much more shops give for them (Sell).</param>
/// <param name="Theft">How likely a robber comes away with nothing.</param>
/// <param name="Flask">How often one can drink in a dungeon besides the fountain.</param>
/// <param name="Mend">How much life a duel won in a dungeon gives back.</param>
/// <param name="Find">How much likelier one finds equipment.</param>
public sealed record Does(int Life = 0, int Deep = 0, int FoeLife = 0, int Card = 0, int Land = 0, string[] Play = null, int RollYours = 0, int RollTheirs = 0, int Keep = 0, int PayOff = 0,
    int Coins = 0, int Bounty = 0, int Buy = 0, int Sell = 0, int Theft = 0, int Flask = 0, int Mend = 0, int Find = 0, GearWard Ward = null, string Charm = null, string Rule = null)
{
    public static Does operator +(Does a, Does b) => new(a.Life + b.Life, a.Deep + b.Deep, a.FoeLife + b.FoeLife, a.Card + b.Card, a.Land + b.Land, [.. a.Play ?? [], .. b.Play ?? []], a.RollYours + b.RollYours, a.RollTheirs + b.RollTheirs,
        Math.Min(100, a.Keep + b.Keep), Math.Min(90, a.PayOff + b.PayOff), a.Coins + b.Coins, a.Bounty + b.Bounty, a.Buy + b.Buy, a.Sell + b.Sell, Math.Min(100, a.Theft + b.Theft), a.Flask + b.Flask, a.Mend + b.Mend, a.Find + b.Find);

    /// <summary>Whether there is a rule to it that the duel itself plays by (decks/gear.jsonl, which tools/world/gear_rules.py writes).</summary>
    public bool Rules => Ward is not null || Charm is not null || Rule is not null;
}

/// <summary>A piece of equipment: one of the artifacts of the cards, of which there is one to a game.</summary>
/// <param name="Name">The card's. What it does in a duel goes by that too.</param>
/// <param name="Tier">From 1, common, to 4, a wonder.</param>
/// <param name="Start">The color that begins with it, or null.</param>
public sealed record Gear(string Key, string Name, int Tier, int Price, string Says, Does Does, int? Start = null)
{
    /// <summary>All there is, from gear.json, which the client reads too.</summary>
    public static readonly IReadOnlyList<Gear> All = Read();
    static readonly Dictionary<string, Gear> ByKey = All.ToDictionary(x => x.Key);
    public static Gear Of(string key) => ByKey.GetValueOrDefault(key ?? "");

    /// <summary>How much one can wear.</summary>
    public const int Slots = 2;

    /// <summary>What the vendor gives for one.</summary>
    public int Fetches => Price / 2;

    static Gear[] Read()
    {
        using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("gear.json");
        return JsonSerializer.Deserialize<Gear[]>(file, JsonSerializerOptions.Web);
    }

    /// <summary>What a player wears, held for this work.</summary>
    public static IReadOnlyList<Gear> Worn(Work w, int player) =>
        [.. w.Query<string>("select [Key] from WorldGear with (updlock) where PlayerId = @player and Slot is not null order by Slot", new { player }).Select(Of).Where(x => x is not null)];
    public static Does Sum(IEnumerable<Gear> worn) => worn.Aggregate(new Does(), (a, b) => a + b.Does);
    public static Does On(Work w, int player) => Sum(Worn(w, player));

    /// <summary>
    /// Whether it does anything in a duel: in every one that begins as on the road does, two lands in play and a short life, in dungeons too.
    /// Guardians are played by the rules of the table, and in a town (the Duelists' Hall) and at drafts everybody has only their cards.
    /// </summary>
    public static bool Works(string kind, string place) => kind != Balance.Guardian && place?.StartsWith("hall/") != true;

    /// <summary>What both begin a duel with, once what the player wears has had its say. Whoever they play is left with half their life at least.</summary>
    /// <param name="carried">Whether the life is what the player had left, in which theirs is counted already.</param>
    public static (SideView Yours, SideView Theirs) Dress(IReadOnlyList<Gear> worn, SideView yours, SideView theirs, bool carried)
    {
        if (worn.Count == 0)
            return (yours, theirs);
        var x = Sum(worn);
        return (yours with { Life = yours.Life + (carried ? 0 : x.Life), Lands = yours.Lands + x.Land, Cards = yours.Cards + x.Card, InPlay = [.. yours.InPlay, .. x.Play ?? []], Worn = worn.Where(g => g.Does.Rules).Select(g => g.Name).ToList() is { Count: > 0 } rules ? rules : null },
            theirs with { Life = Math.Max((theirs.Life + 1) / 2, theirs.Life - x.FoeLife) });
    }

    /// <summary>What is given for a card worth so much, with what the player wears: more, but never beyond the best that any shop gives, or one could live off carrying cards about.</summary>
    public static int Sells(int gives, int worth, int percent) => percent <= 0 || gives <= 0 ? gives : Math.Max(gives, Math.Min(gives * (100 + percent) / 100, worth * Terms.Best / 100));

    /// <summary>What a card worth so much is sold for to somebody who wears that: less, but four for the price of three must still cost more than any shop gives for them.</summary>
    public static int Asks(int asks, int worth, int percent) => percent <= 0 ? asks : Math.Min(asks, Math.Max(2, Math.Max((asks * (100 - percent) + 99) / 100, (worth * Floor + 99) / 100)));
    public const int Floor = 87;
}

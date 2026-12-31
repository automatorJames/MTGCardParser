using System.Text.Json.Serialization;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>Someone at a constructed tournament: a townsperson with a look of their own (land and number, which the page painted them by), how well they play and with which deck. Seat 0 is the player's.</summary>
public sealed class CupSeat
{
    public string Name { get; set; }
    public int Region { get; set; }
    public int Variant { get; set; }
    public int Skill { get; set; }
    public string Deck { get; set; }
    public List<DeckEntry> Main { get; set; } = [];
    public List<DeckEntry> Side { get; set; } = [];
}

/// <summary>
/// A constructed tournament in a town's card shop, for eight, with decks everyone has brought. The decks are written down as one signs up, and played like
/// that to the end, whatever becomes of the cards or of the format meanwhile.
/// </summary>
public sealed class Cup : Bracket
{
    public string Town { get; set; }
    public int TownId { get; set; }
    /// <summary>The game's day it was held on: there is one a day in each town.</summary>
    public int Day { get; set; }
    /// <summary>The latest set that was out, which the format went by.</summary>
    public int Released { get; set; }
    public int Fee { get; set; }
    public List<CupSeat> Table { get; set; } = [];
    /// <summary>Whether the prize for the place has been handed over.</summary>
    public bool Paid { get; set; }
    /// <summary>The cards the winner has the choice of, and which they chose.</summary>
    public List<string> Keepsakes { get; set; }
    public string Chosen { get; set; }
    [JsonIgnore] public bool Choosing => Keepsakes is not null && Chosen is null;

    protected override string NameOf(int seat) => Table[seat].Name;

    public static Cup Begin(string town, int id, int day, int released, int fee, int seed, CupSeat player, IEnumerable<CupSeat> others)
    {
        var cup = new Cup { Town = town, TownId = id, Day = day, Released = released, Fee = fee, Seed = seed, Games = 3, Table = [player, .. others] };
        cup.Call();
        return cup;
    }

    public static Cup Load(string text) => Load<Cup>(text);
}

/// <summary>
/// What a place in a constructed tournament is worth: packs of the latest set for everybody who has won a match, and for the winner also one of
/// <see cref="Keepsakes"/> cards of their choice. A middling player who sells it all gets about
/// their fee back, and one who loses every match nothing.
/// </summary>
public static class CupPrizes
{
    public const int Keepsakes = 3;

    /// <summary>It costs three quarters of a pack to enter, or of two where they are small.</summary>
    public static int Fee(CardSet set, Market market) => (int)Math.Round(Pack.Price(set, market) * (Pack.IsSmall(set) ? 2 : 1) * 0.15) * 5;

    /// <param name="small">Whether the packs are eights: then there are twice as many.</param>
    public static Prize Of(int place, bool small) => new(place, (place switch { 1 => 3, 2 => 2, < 8 => 1, _ => 0 }) * (small ? 2 : 1), 0, place switch
    {
        1 => "First place! They\u2019ll be talking about your deck all week.",
        2 => "Second place. Only one deck here was better.",
        3 or 4 => "A respectable finish.",
        8 => "Last place. Somebody has to, and there\u2019s another one tomorrow.",
        _ => "You won a match. There\u2019s a pack in it.",
    });

    /// <summary>What to choose from: cards of the format that are worth something, though none beyond anybody's means.</summary>
    public static IReadOnlyList<string> Draw(Random chance, Formats formats, Market market, int released, int fee)
    {
        List<string> keepsakes = [];
        while (keepsakes.Count < Keepsakes && market.Draw(chance, keepsakes.Count == 0 ? 1 : 2, released, x => x.Price >= Math.Min(12, fee / 8) && x.Price <= Math.Max(40, fee) && !keepsakes.Contains(x.Name) && formats.Legal(x.Name, released)) is { } card)
            keepsakes.Add(card.Name);
        return keepsakes;
    }
}

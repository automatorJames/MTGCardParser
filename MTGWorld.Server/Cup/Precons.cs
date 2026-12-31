using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>A deck on a shop's shelf. Until is the set whose coming out takes a card of it out of the format, going by the sets alone, or null if none does. Deck is one's own of that name, if one has bought it.</summary>
public sealed record PreconView(string Name, string Kind, string Word, string Colors, string Set, int Price, int Alone, string Until, IReadOnlyList<DeckEntry> Main, IReadOnlyList<DeckEntry> Side, bool Had);
public sealed record PreconShelf(int Coins, IReadOnlyList<PreconView> Decks);
public sealed record PreconDeal(string Name, int Price, int Town, int Day, int Grade, string Where);
/// <summary>What was bought: the player as they are now, and the deck in their list.</summary>
public sealed record PreconBought(PlayerView Player, PreconShelf Shelf, int Deck, string Name);

/// <summary>The decks that are sold ready made in the card shops: the very cards of one, and with them the deck in the list of decks.</summary>
public sealed class Precons(WorldStore store, WorldGame game, Calendar calendar, Market market, Formats formats, CupDecks decks)
{
    public const string Kind = "precon";

    WorldPlayer Need(int player) => store.Player(player) ?? throw new RefusedException("There is no such game.");

    public PreconShelf Shelf(int player, int town, int day, int grade)
    {
        var (who, released) = (Need(player), store.Released(player));
        var had = store.Together(w => w.Query<string>("select distinct Subject from WorldDeed where PlayerId = @player and Kind = @Kind", new { player, Kind })).ToHashSet();
        return new(who.Coins, [.. decks.Shelf(who.Seed, town, day, grade, released).Select(x => new PreconView(x.Name, x.Kind, x.Word, x.Colors, calendar.Sets[decks.First(x)].Name, decks.Price(x), decks.Worth(x),
            formats.Until([.. x.Main.Keys, .. x.Side?.Keys ?? []], released)?.Name, x.Cards, x.Beside, had.Contains(x.Name)))]);
    }

    public PreconBought Buy(int player, PreconDeal deal)
    {
        var (who, released) = (Need(player), store.Released(player));
        var deck = decks.Shelf(who.Seed, deal.Town, deal.Day, deal.Grade, released).FirstOrDefault(x => x.Name == deal.Name) ?? throw new RefusedException("That one is gone from the shelf.");
        var price = decks.Price(deck);
        if (deal.Price != price)
            throw new RefusedException("The price has changed. Have another look.");
        var names = store.Decks(player).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = Enumerable.Range(1, names.Count + 1).Select(n => n == 1 ? deck.Name : $"{deck.Name} ({n})").First(x => !names.Contains(x));
        var id = store.Together(w =>
        {
            w.Coins(player, -price);
            // Each copy has cost its part, and this shop never gives more than that for it again.
            var copies = deck.Cards.Concat(deck.Beside).Where(x => !Starters.IsFree(x.Name)).SelectMany(x => Enumerable.Repeat(x.Name, x.Count)).ToList();
            var (all, sum, gone) = (decks.Worth(deck), 0, 0);
            foreach (var card in copies)
            {
                sum += market.Of(card).Price;
                var paid = (int)((long)price * sum / all) - gone;
                gone += paid;
                Receipts.Write(w, player, w.Gain(player, new NewCopy(card, "bought", deal.Where), deal.Town, -paid), deal.Town, paid);
            }
            w.Deed(player, Kind, deck.Name, 1, new { shop = deal.Town, coins = price, tuned = deck.Kind == CupDecks.Tuned });
            return WorldStore.Write(w, player, null, name, deck.Word, deck.Cards, deck.Beside);
        });
        return new(game.Now(player), Shelf(player, deal.Town, deal.Day, deal.Grade), id, name);
    }
}

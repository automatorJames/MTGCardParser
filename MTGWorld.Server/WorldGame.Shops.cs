namespace MTGWorld.Server;

public sealed partial class WorldGame
{
    public ShopView Shop(int id, int shop, int grade)
    {
        Need(id);
        var does = store.Together(w => Gear.On(w, id));
        grade = Math.Clamp(grade, 0, Market.Grades.Length - 1);
        var kind = Market.Grades[grade];
        // The better case stays locked, but anyone may sell there.
        var needs = kind.Worth > 0 && market.Worth(store.Copies(id)) < kind.Worth ? kind.Worth : (int?)null;
        var (cards, stocked) = store.Shop(id, shop, grade, TimeSpan.FromMinutes(Market.RestockMinutes), () => market.Stock(_chance, grade, store.Released(id), store.Printings));
        var left = (int)Math.Ceiling((stocked.AddMinutes(Market.RestockMinutes) - DateTime.UtcNow).TotalMinutes);
        // Copies that are alike lie on one pile.
        ShopCard[] wares = needs is not null ? [] :
            [.. cards.Where(x => market.Of(x.Name) is not null).GroupBy(x => (x.Name, x.Set, x.Foil, x.Wear)).Select(x => new ShopCard(x.First().Id, x.Key.Name, x.Count(), Gear.Asks(Asks(x.First()), Asks(x.First()), does.Buy), x.Key.Set, x.Key.Foil, x.Key.Wear, Condition.Of(x.Key.Wear).Name))];
        return new ShopView(shop, grade, kind.Name, wares, Math.Max(1, left), needs, [.. Condition.Sleeves.Select((x, kind) => (x, kind)).Where(s => s.kind > 0 && s.x.From == Swag.Shop).Select(s => new SleeveView(s.kind, s.x.Name, s.x.Price, s.x.Duels))]);
    }

    int Asks(Shelved x) => market.Worth(x.Name, x.Wear, x.Foil);

    public TradeView Buy(int id, int shop, Deal deal) => Trade(id, shop, deal, card =>
    {
        if (Shop(id, shop, store.Grade(id, shop) ?? 0).Needs is not null)
            throw new RefusedException("That case is locked.");
        var does = store.Together(w => Gear.On(w, id));
        store.Buy(id, shop, card.Name, deal.Ware, deal.Price, x => Gear.Asks(Asks(x), Asks(x), does.Buy), deal.Where);
    });

    public TradeView Sell(int id, int shop, Deal deal) => Trade(id, shop, deal, card =>
    {
        if (deal.Count < 1)
            throw new RefusedException("Sell how many?");
        var does = store.Together(w => Gear.On(w, id));
        store.Sell(id, shop, card.Name, deal.Count, deal.Copies, deal.Price, x => market.Worth(x) is var worth ? Gear.Sells(Market.Gives(worth), worth, does.Sell) : 0);
    });

    /// <summary>Puts the carried deck in sleeves: the copies it would be played with, the ragged ones among them.</summary>
    public TradeView Sleeve(int id, int shop, Sleeving wanted)
    {
        var grade = store.Grade(id, shop) ?? throw new RefusedException("There is no one here to trade with.");
        if (wanted.Kind <= 0 || wanted.Kind >= Condition.Sleeves.Length || Condition.Sleeves[wanted.Kind].From != Swag.Shop)
            throw new RefusedException("There are no sleeves like that.");
        var deck = Carried(id, true) ?? throw new RefusedException("You carry no deck to put in them.");
        store.Sleeve(id, [.. deck.Copies.Concat(deck.Side).Select(x => x.Id)], wanted.Kind);
        return new TradeView(View(Need(id)), Shop(id, shop, grade));
    }

    TradeView Trade(int id, int shop, Deal deal, Action<CardValue> make)
    {
        Need(id);
        var grade = store.Grade(id, shop) ?? throw new RefusedException("There is no one here to trade with.");
        make(market.Of(deal.Name ?? "") ?? throw new RefusedException("No shop buys that card."));
        return new TradeView(View(Need(id)), Shop(id, shop, grade));
    }
}

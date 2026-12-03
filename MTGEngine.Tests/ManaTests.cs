using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

public sealed class ManaTests
{
    [Fact]
    public void ParsesGenericColoredHybridAndX()
    {
        var cost = ManaCost.Parse("{X}{2}{W}{W}{G/U}");

        Assert.Equal(2, cost.Generic);
        Assert.Equal(2, cost.Colored[Color.White]);
        Assert.Single(cost.Hybrid);
        Assert.Equal(1, cost.X);
        Assert.Equal(5, cost.ManaValue);
        Assert.Equal("{X}{2}{W}{W}{G/U}", cost.ToString());
    }

    [Fact]
    public void PoolPaysColoredBeforeGeneric()
    {
        var pool = ManaPool.Empty.Add(Color.Red).Add(Color.Green, 2);

        var remaining = pool.Pay(ManaCost.Parse("{1}{G}"));

        Assert.NotNull(remaining);
        Assert.Equal(1, remaining.Total);
        Assert.Null(pool.Pay(ManaCost.Parse("{R}{R}")));
    }

    [Fact]
    public void BasicLandsPayForASpell()
    {
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Basic("Forest"), 2), (Cards.Basic("Mountain"), 1), (Cards.Named("Giant Growth"), 1), (Cards.Basic("Forest"), 10)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 14)),
            new PassiveAgent());
        var you = new PlayerId(0);
        foreach (var land in game.P0().Hand.Where(id => game.State.Object(id).Card.IsLand).Take(3).ToList())
            game.MoveToZone(land, Zone.Battlefield, you);

        Assert.True(ManaPayment.CanPay(game.State, you, ManaCost.Parse("{1}{G}")));
        Assert.True(ManaPayment.CanPay(game.State, you, ManaCost.Parse("{R}{G}{G}")));
        Assert.False(ManaPayment.CanPay(game.State, you, ManaCost.Parse("{R}{R}")));
        Assert.Equal(3, ManaPayment.MaxX(game.State, you, ManaCost.Parse("{X}")));
    }

    [Fact]
    public void APainLandPaysForItsColorsAndHurtsOnlyForThem()
    {
        var you = new PlayerId(0);
        var rat = Cards.Vanilla("Rat", "{1}{B}", 2, 1);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Underground River"), 1), (Cards.Named("City of Brass"), 1), (rat, 1), (Cards.Basic("Island"), 17)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)),
            new HeuristicAgent(1, abilityChance: 0), new PassiveAgent());
        void Put(string name, Zone zone) =>
            game.MoveToZone(game.State.Player(you).Hand.Concat(game.State.Player(you).Library).Select(game.State.Object).First(x => x.Card.Name == name).Id, zone, you);
        foreach (var card in game.P0().Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Put("Underground River", Zone.Battlefield);
        Put("Island", Zone.Battlefield);

        // Black only from the river's painful ability; generic from its painless one.
        Assert.True(ManaPayment.CanPay(game.State, you, ManaCost.Parse("{1}{B}")));
        Assert.False(ManaPayment.CanPay(game.State, you, ManaCost.Parse("{B}{B}")));
        var plan = ManaPayment.Plan(game.State, you, ManaCost.Parse("{2}"));
        Assert.All(plan, x => Assert.Null(x.Source.RiderFor(x.Color)));

        Put("Rat", Zone.Hand);
        game.Run(maxTurns: 1);

        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Rat");
        Assert.Equal(19, game.State.Player(you).Life);
    }

    /// <summary>A search agent once activated Wall of Roots 10,000 times in a turn: the -0/-1 counter didn't lower its toughness, and "activate only once each turn" didn't count a mana ability.</summary>
    [Fact]
    public void WallOfRootsIsActivatedOnceEachTurnAndItsCounterLowersToughness()
    {
        var you = new PlayerId(0);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Wall of Roots"), 1), (Cards.Basic("Forest"), 19)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)),
            new PassiveAgent(), new PassiveAgent());
        var wall = game.State.Player(you).Hand.Concat(game.State.Player(you).Library).First(id => game.State.Object(id).Card.Name == "Wall of Roots");
        game.MoveToZone(wall, Zone.Battlefield, you);

        var activate = Assert.Single(game.LegalActions(you).OfType<ActivateAbility>(), x => x.Source == wall);
        game.Take(activate, you);

        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(wall)).Toughness);
        Assert.Equal(1, game.State.Player(you).Pool.Of(Color.Green));
        Assert.DoesNotContain(game.LegalActions(you).OfType<ActivateAbility>(), x => x.Source == wall);
    }
}

namespace MTGEngine.Tests;

/// <summary>
/// "Whenever you activate a loyalty ability of enchanted planeswalker": Elspeth's Talent ("creatures you control get +2/+2 and
/// gain vigilance until end of turn") and Rowan's Talent ("copy that ability"), written as Kurkesh, Onakke Ancient's activate
/// trigger for a loyalty ability of the planeswalker the aura enchants, not of any other.
/// </summary>
public sealed class ReactiveLoyaltyTalentTests
{
    static readonly PlayerId P0 = new(0);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0, attachTo: attachTo);
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>Jace Beleren's +2 ("each player draws a card").</summary>
    static void PlusTwo(Game game, ObjectId jace)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == jace && x.Index == 0), P0);
        Settle(game);
    }

    static int Hand(Game game) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 2)] // the talent is on the other planeswalker
    public void Elspeths_talent_pumps_your_creatures_when_the_enchanted_planeswalker_activates(bool enchanted, int power)
    {
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"));
        var other = Put(game, Cards.Named("Ajani Goldmane"));
        Put(game, Cards.Named("Elspeth's Talent"), enchanted ? jace : other);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2));
        Settle(game);
        PlusTwo(game, jace);
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(power, traits.Power);
        Assert.Equal(enchanted, traits.Keywords.Contains("Vigilance"));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Rowans_talent_copies_the_enchanted_planeswalkers_loyalty_ability(bool enchanted, int drawn)
    {
        var game = Started();
        var jace = Put(game, Cards.Named("Jace Beleren"));
        var other = Put(game, Cards.Named("Ajani Goldmane"));
        Put(game, Cards.Named("Rowan's Talent"), enchanted ? jace : other);
        Settle(game);
        var hand = Hand(game);
        PlusTwo(game, jace);
        Assert.Equal(hand + drawn, Hand(game));
    }
}

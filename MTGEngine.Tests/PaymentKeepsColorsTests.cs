namespace MTGEngine.Tests;

public sealed class PaymentKeepsColorsTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    /// <summary>The names of the lands left untapped once Flesh Burrower ({1}{g}) is cast from two Mountains and two Forests, with these cards in hand too.</summary>
    static string Left(int moreMountains, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var land in Enumerable.Repeat("Mountain", 2 + moreMountains).Concat(["Forest", "Forest"]))
            game.Emit(new Untapped(Put(game, Cards.Basic(land), Zone.Battlefield)));
        foreach (var name in hand)
            Put(game, Cards.Named(name), Zone.Hand);
        var plan = ManaPayment.Plan(game.State, P0, Cards.Named("Flesh Burrower").ManaCost);
        var tapped = plan.Select(x => x.Source.Id).ToHashSet();
        return string.Join(", ", game.State.Battlefield.Where(x => x.Card.IsLand && !tapped.Contains(x.Id)).Select(x => x.Card.Name).Order());
    }

    // From a duel on 24 December 2026: both Forests paid, to keep {r}{r} for the Fear of Burning Alive that costs six.
    [Fact]
    public void Colors_are_kept_only_for_cards_that_can_still_be_cast_this_turn()
    {
        Assert.Equal("Forest, Mountain", Left(0));
        Assert.Equal("Forest, Mountain", Left(0, "Turn Inside Out", "Fear of Burning Alive"));
    }

    // A second red card that the two lands left can pay for with {r}{r} still keeps both Mountains.
    [Fact]
    public void Two_red_sources_are_kept_for_a_card_that_two_red_mana_casts() =>
        Assert.Equal("Mountain, Mountain", Left(0, "Searing Blaze"));
}

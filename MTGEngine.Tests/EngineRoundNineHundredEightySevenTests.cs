namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightySevenTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Paying_for_Dance_of_the_Skywise_keeps_a_Forest_and_a_Mountain_for_the_green_and_red_cards_in_hand()
    {
        static (ImmutableList<ObjectId> Tapped, ObjectId Forest, ObjectId Mountain) Pay(bool handWants)
        {
            var game = Start();
            var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
            var mountain = Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
            Put(game, Cards.Named("Swiftwater Cliffs"), P0, Zone.Battlefield);
            Put(game, Cards.Named("Tranquil Cove"), P0, Zone.Battlefield);
            foreach (var id in game.State.Battlefield.Select(x => x.Id).ToList())
                game.Emit(new Untapped(id));
            if (handWants)
            {
                Put(game, Cards.Named("Feed the Clan"), P0, Zone.Hand);
                Put(game, Cards.Named("Crater's Claws"), P0, Zone.Hand);
            }
            var plan = ManaPayment.Plan(game.State, P0, Cards.Named("Dance of the Skywise").ManaCost);
            return (plan.Select(x => x.Source.Id).ToImmutableList(), forest, mountain);
        }
        // Feed the Clan wants {G} and Crater's Claws {R}: the two lands that make blue pay, and the Forest and Mountain stay up.
        var (tapped, forest, mountain) = Pay(handWants: true);
        Assert.DoesNotContain(forest, tapped);
        Assert.DoesNotContain(mountain, tapped);

        // Negative case: with nothing in hand asking for colors, what's left keeps the most colors (a dual stays untapped).
        var (bare, bareForest, bareMountain) = Pay(handWants: false);
        Assert.True(bare.Contains(bareForest) || bare.Contains(bareMountain));
    }
}

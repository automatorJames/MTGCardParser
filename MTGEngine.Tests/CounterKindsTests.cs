using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Put a +1/+1 counter, a reach counter, and a deathtouch counter on target creature. Untap it." (Gift of the Viper): each kind
/// on the one target, the keyword counters granting their keywords.
/// </summary>
public sealed class CounterKindsTests
{
    static readonly PlayerId P0 = new(0);

    [Fact]
    public void Gift_of_the_viper_puts_each_kind_on_the_target()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new GreedyAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        Put(Cards.Basic("Forest"), Zone.Battlefield);
        var ox = Put(Cards.Vanilla("Ox", "{1}{G}", 2, 4), Zone.Battlefield);
        game.Emit(new Tapped(ox));
        var gift = Put(Cards.Named("Gift of the Viper"), Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == gift), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        var target = game.State.Object(ox);
        Assert.Equal(1, target.CountersOf("+1/+1"));
        Assert.Equal(1, target.CountersOf("reach"));
        Assert.Equal(1, target.CountersOf("deathtouch"));
        Assert.False(target.Tapped);
        var characteristics = Characteristics.Of(game.State, target);
        Assert.True(characteristics.HasKeyword("Reach"));
        Assert.True(characteristics.HasKeyword("Deathtouch"));
        Assert.Equal(3, characteristics.Power);
    }
}

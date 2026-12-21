using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Void Mirror: "whenever a player casts a spell, if no colored mana was spent to cast it, counter that spell".</summary>
public sealed class ColoredManaSpentTests
{
    static readonly PlayerId P0 = new(0);

    [Theory]
    [InlineData("Wastes", true)]
    [InlineData("Island", false)]
    public void Void_mirror_counters_a_spell_cast_with_no_colored_mana(string land, bool countered)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        Put(Cards.Named("Void Mirror"), Zone.Battlefield);
        Put(Cards.Named(land), Zone.Battlefield);
        var splitter = Put(Cards.Named("Bonesplitter"), Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == splitter), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }

        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, game.State.Object(splitter).Zone);
    }
}

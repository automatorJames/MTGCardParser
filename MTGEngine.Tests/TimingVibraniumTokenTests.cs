using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "When this artifact enters, create two tapped vibranium tokens" (Shuri's Fabricator): a predefined token, an artifact with
/// indestructible and "{t}: add {c}. this mana can't be spent to cast a nonartifact spell."
/// </summary>
public sealed class TimingVibraniumTokenTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Shuris_fabricator_makes_two_tapped_indestructible_vibranium_tokens()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Shuri's Fabricator"), 0);
        Settle(game);

        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, token =>
        {
            Assert.True(token.Tapped);
            Assert.Contains("Artifact", token.Card.Types);
            Assert.Contains("Vibranium", token.Card.Subtypes);
            Assert.True(Characteristics.Of(game.State, token).HasKeyword("Indestructible"));
        });

        // Untapped, they pay for an artifact spell but not a creature spell.
        foreach (var token in tokens)
            game.Emit(new Untapped(token.Id));
        var bear = Put(game, new CardDefinition("Bear", ManaCost.Parse("{1}"), [], ["Creature"], [], 2, 2, null, [], [], []), 0, Zone.Hand);
        var relic = Put(game, new CardDefinition("Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Hand);
        var castable = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.DoesNotContain(bear, castable);
        Assert.Contains(relic, castable);
    }
}

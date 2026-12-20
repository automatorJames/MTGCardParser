using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Goad: until your next turn, the creature attacks each combat if able (and a player other than you if able, which with two
/// players there never is). Disrupt Decorum: "goad all creatures you don't control".
/// </summary>
public sealed class GoadTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    [Fact]
    public void Goaded_creatures_attack_on_their_controllers_turn()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1);
        game.Emit(new SummoningSicknessCleared(P1));

        var decorum = Cards.Named("Disrupt Decorum").Abilities.OfType<SpellAbility>().Single();
        Interpreter.Execute(decorum.Effect, new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.Contains(game.State.Temporary, x => x.Target == theirs && x.Restrictions?.Contains("Goaded") == true);
        Assert.DoesNotContain(game.State.Temporary, x => x.Target == mine && x.Restrictions?.Contains("Goaded") == true);

        game.PlayTurn(P1);

        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void Enchanted_creature_that_is_goaded_attacks()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1);
        var impetus = Put(game, Cards.Named("Shiny Impetus"), P0);
        game.Emit(new Attached(impetus, theirs));
        game.Emit(new SummoningSicknessCleared(P1));

        // Shiny Impetus: enchanted creature gets +2/+2 and is goaded.
        game.PlayTurn(P1);

        Assert.Equal(16, game.State.Player(P0).Life);
    }
}

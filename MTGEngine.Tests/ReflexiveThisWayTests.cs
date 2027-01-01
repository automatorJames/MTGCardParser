using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"When you reveal a creature card this way, …", "when you exile a card this way, …": reflexive triggers on what the steps before them did, not triggers waiting for a later reveal or exile.</summary>
public sealed class ReflexiveThisWayTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: false),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Bear) Started()
    {
        // Seven Grizzly Bears to draw, then three Mountains, then more Bears (mana value 2): a reveal passes the lands first.
        var deck = Cards.DeckOf("A", (Cards.Named("Grizzly Bears"), 7), (Cards.Basic("Mountain"), 3), (Cards.Named("Grizzly Bears"), 20));
        var game = GameExtensions.Started(deck, deck, new Agent(), new PassiveAgent(), 7);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bear = game.State.Player(P0).Hand[0];
        game.MoveToZone(bear, Zone.Battlefield, P0);
        return (game, bear);
    }

    static EffectContext Context(Game game, ObjectId? source = null) =>
        new(game, P0, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static void Run(string card, Game game)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(card), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Graveyard);
        var ctx = Context(game, id);
        foreach (var effect in Cards.Named(card).Abilities.Select(a => a is LabeledAbility { Ability: var inner } ? inner : a)
            .Select(a => a switch { SpellAbility spell => spell.Effect, TriggeredAbility trigger => trigger.Effect, _ => null }).Where(x => x is not null))
            ctx = Interpreter.Execute(effect, ctx);
        // (What was done sets off a trigger of its own, which goes on the stack and resolves: 603.12.)
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    [Fact]
    public void Yunas_whistle_counts_the_revealed_creatures_mana_value()
    {
        var (game, bear) = Started();
        var hand = game.State.Player(P0).Hand.Count;

        Run("Yuna's Whistle", game);

        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(2, game.State.Object(bear).Counters.GetValueOrDefault("+1/+1"));
    }

    [Fact]
    public void Cait_sith_pumps_by_the_exiled_cards_mana_value()
    {
        var (game, bear) = Started();
        var exiled = game.State.Player(P0).Exile.Count;

        Run("Cait Sith, Fortune Teller", game);

        Assert.Equal(exiled + 1, game.State.Player(P0).Exile.Count);
        var card = game.State.Object(game.State.Player(P0).Exile[^1]);
        Assert.Equal(card.Card.Name == "Grizzly Bears" ? 4 : 2, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }
}

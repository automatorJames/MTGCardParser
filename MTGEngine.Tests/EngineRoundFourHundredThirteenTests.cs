using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirteen (override batch 302): Mirror Golem - protection from each card type of the card it exiled.
/// </summary>
public sealed class EngineRoundFourHundredThirteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    /// <summary>The golem's damage from an instant and from a creature, with <paramref name="exiled"/> in the opponent's graveyard as it enters.</summary>
    static (int FromInstant, int FromCreature) Damage(CardDefinition exiled)
    {
        var game = Started();
        if (exiled is not null)
            Put(game, exiled, 1, Zone.Graveyard);
        var golem = Put(game, Cards.Named("Mirror Golem"), 0);
        Settle(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        game.DealDamage(bolt, TargetRef.Of(golem), 1, false);
        var fromInstant = game.State.Object(golem).Damage;
        game.DealDamage(ogre, TargetRef.Of(golem), 1, false);
        return (fromInstant, game.State.Object(golem).Damage - fromInstant);
    }

    [Fact]
    public void AnExiledInstantProtectsFromInstants() => Assert.Equal((0, 1), Damage(Cards.Named("Lightning Bolt")));

    [Fact]
    public void AnExiledCreatureProtectsFromCreatures() => Assert.Equal((1, 0), Damage(Creature("Bear", "{1}{G}", 2, 2)));

    [Fact]
    public void NothingExiledNothingPrevented() => Assert.Equal((1, 1), Damage(null));
}

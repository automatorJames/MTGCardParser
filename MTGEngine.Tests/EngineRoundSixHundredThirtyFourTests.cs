using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and thirty-four (override batch 522): Imprison - the enchanted creature's {T} abilities are countered for {1},
/// and its attacks or blocks undone for {1}; unpaid, the aura is destroyed.
/// </summary>
public sealed class EngineRoundSixHundredThirtyFourTests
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

    static (Game Game, ObjectId Imprison, ObjectId Sorcerer) Ready(bool mana)
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        if (mana)
            Put(game, Cards.Basic("Island"), 0);
        var sorcerer = Put(game, Cards.Named("Prodigal Sorcerer"), 1);
        var imprison = Put(game, Cards.Named("Imprison"), 0);
        game.Emit(new Attached(imprison, sorcerer));
        Settle(game);
        return (game, imprison, sorcerer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItsTapAbilityCounteredOrTheAuraGoes(bool mana)
    {
        var (game, imprison, sorcerer) = Ready(mana);
        var before = game.Log.Count;

        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == sorcerer), P1);
        Settle(game);

        Assert.Equal(mana ? Zone.Battlefield : Zone.Graveyard, game.State.Object(imprison).Zone);
        Assert.Equal(!mana, game.Log.Skip(before).Any(x => x is DamageDealt));
    }

    [Fact]
    public void ItsAttackUndone()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Basic("Island"), 0);
        var ogre = Put(game, Creature("Ogre", "{3}", 3, 3), 1);
        var imprison = Put(game, Cards.Named("Imprison"), 0);
        game.Emit(new Attached(imprison, ogre));
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));

        game.Emit(new AttackersDeclared(P1, [ogre]));
        Settle(game);

        Assert.True(game.State.Object(ogre).Tapped);
        Assert.False(game.State.Object(ogre).Attacking);
        Assert.Equal(Zone.Battlefield, game.State.Object(imprison).Zone);
    }
}

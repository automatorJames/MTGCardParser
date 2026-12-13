using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and thirty-eight (override batch 526): Eriette, the Beguiler - your aura attached to an opponent's nonland
/// permanent of no greater mana value takes control of it while it stays attached.
/// </summary>
public sealed class EngineRoundSixHundredThirtyEightTests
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

    [Theory]
    [InlineData("{1}", true)]
    [InlineData("{2}", true)]
    [InlineData("{3}", false)]
    public void StolenWhileAttached(string cost, bool stolen)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Eriette, the Beguiler"), 0);
        var ogre = Put(game, Creature("Ogre", cost, 3, 3), 1);
        Settle(game);

        var pacifism = Put(game, Cards.Named("Pacifism"), 0);
        game.Emit(new Attached(pacifism, ogre));
        Settle(game);
        Assert.Equal(stolen ? P0 : P1, game.State.Object(ogre).Controller);

        game.Destroy(pacifism);
        Settle(game);
        Assert.Equal(P1, game.State.Object(ogre).Controller);
    }

    [Fact]
    public void NotOnItsOwn()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Eriette, the Beguiler"), 0);
        var bear = Put(game, Creature("Bear", "{1}", 2, 2), 0);
        Settle(game);
        var before = game.State.ControlEffectList.Count;

        var pacifism = Put(game, Cards.Named("Pacifism"), 0);
        game.Emit(new Attached(pacifism, bear));
        Settle(game);

        Assert.Equal(before, game.State.ControlEffectList.Count);
    }
}

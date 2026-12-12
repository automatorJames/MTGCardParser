using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty (override batch 349): Molten Exhale - cast as though it had flash by beholding a dragon as an
/// additional cost (CastAsThoughFlash.ExtraCost).
/// </summary>
public sealed class EngineRoundFourHundredSixtyTests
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

    /// <summary>On the opponent's turn, at their first main phase: whether the exhale is offered, and casts it at the ogre if so.</summary>
    sealed class Exhaler : IDecisionMaker
    {
        public ObjectId Exhale, Ogre;
        public int Turn = -1;
        public bool? Offered;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when state.Turn == Turn && state.Step == Step.Main1 && Offered is null:
                {
                    var cast = choose.Options.OfType<CastSpell>().FirstOrDefault(x => x.Card == Exhale);
                    Offered = cast is not null;
                    return cast is null ? DecisionResponse.Pass : DecisionResponse.Choose(choose.Options.IndexOf(cast));
                }
                case ChooseTargets targets:
                    return DecisionResponse.Of([targets.Candidates.Contains(TargetRef.Of(Ogre)) ? TargetRef.Of(Ogre) : targets.Candidates[0]]);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Exhaler You) OnTheirTurn(bool dragon)
    {
        var you = new Exhaler();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        if (dragon)
            Put(game, Creature("Whelp", "{1}{R}", 2, 2, "Dragon"), 0);
        you.Ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        you.Exhale = Put(game, Cards.Named("Molten Exhale"), 0, Zone.Hand);
        Settle(game);
        you.Turn = game.State.Turn + 1;
        game.PlayTurn(P1);
        return (game, you);
    }

    [Fact]
    public void FlashByBeholdingADragon()
    {
        var (game, you) = OnTheirTurn(dragon: true);

        Assert.True(you.Offered);
        Assert.Equal(Zone.Graveyard, game.State.Object(you.Ogre).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(you.Exhale).Zone);
    }

    [Fact]
    public void NoDragonNoFlash()
    {
        var (_, you) = OnTheirTurn(dragon: false);

        Assert.False(you.Offered);
    }

    [Fact]
    public void YourMainPhaseNeedsNoDragon()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        var exhale = Put(game, Cards.Named("Molten Exhale"), 0, Zone.Hand);
        Settle(game);

        Assert.Contains(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == exhale);
    }
}

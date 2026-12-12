using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifty (override batch 339): Ojer Axonil, Deepest Might - a red source's noncombat damage to an
/// opponent of less than Ojer's power becomes his power - and Temple of Power transforming back once red sources dealt 4 or more
/// noncombat damage this turn.
/// </summary>
public sealed class EngineRoundFourHundredFiftyTests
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

    sealed class Aimer : IDecisionMaker
    {
        public TargetRef Want;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of([targets.Candidates.Contains(Want) ? Want : targets.Candidates[0]]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, Aimer You, ObjectId Ojer) Board(int mountains = 2)
    {
        var you = new Aimer { Want = TargetRef.Of(P1) };
        var game = Started(you, new PassiveAgent());
        var ojer = Put(game, Cards.Named("Ojer Axonil, Deepest Might // Temple of Power"), 0);
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        return (game, you, ojer);
    }

    [Fact]
    public void ShockDealsFour()
    {
        var (game, _, _) = Board();

        Cast(game, Put(game, Cards.Named("Shock"), 0, Zone.Hand));

        Assert.Equal(16, game.State.Player(P1).Life);
    }

    // At 6 power, Lightning Bolt deals 6.
    [Fact]
    public void ItsPowerAsItIsNow()
    {
        var (game, _, ojer) = Board();
        game.Emit(new CountersChanged(ojer, "+1/+1", 2));

        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));

        Assert.Equal(14, game.State.Player(P1).Life);
    }

    // To a creature it's unchanged.
    [Fact]
    public void NotToCreatures()
    {
        var (game, you, _) = Board();
        var ogre = Put(game, Creature("Ogre", "{4}{G}", 5, 5), 1);
        Settle(game);
        you.Want = TargetRef.Of(ogre);

        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));

        Assert.Equal(3, game.State.Object(ogre).Damage);
    }

    // Its second ability ({T}: add {R} is the first).
    static bool CanTransform(Game game, ObjectId temple) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == temple && x.Index == 1);

    [Fact]
    public void TempleTransformsAfterFourNoncombatDamage()
    {
        var (game, _, temple) = Board(5);
        game.Emit(new Transformed(temple));
        Settle(game);
        Assert.True(game.State.Object(temple).Transformed);

        Assert.False(CanTransform(game, temple));
        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));
        game.Emit(new Untapped(temple));
        Assert.False(CanTransform(game, temple));
        Cast(game, Put(game, Cards.Named("Shock"), 0, Zone.Hand));
        Assert.Equal(15, game.State.Player(P1).Life);
        // The payments may have tapped the temple itself for {R}.
        game.Emit(new Untapped(temple));
        Assert.True(CanTransform(game, temple));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == temple && x.Index == 1), P0);
        Settle(game);
        Assert.False(game.State.Object(temple).Transformed);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-nine (override batch 358): Taster of Wares - the opponent reveals cards, exiles the one you choose,
/// and an instant or sorcery exiled that way may be cast by you while you control the taster, with mana of any type.
/// </summary>
public sealed class EngineRoundFourHundredSixtyNineTests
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

    sealed class Taster : IDecisionMaker
    {
        public ObjectId Want;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Want)) => DecisionResponse.Of([TargetRef.Of(Want)]),
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Taster, ObjectId Bolt, ObjectId Forest) Taste(bool wantBolt)
    {
        var you = new Taster();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), 1, Zone.Hand);
        you.Want = wantBolt ? bolt : forest;
        Settle(game);
        var taster = Put(game, Cards.Named("Taster of Wares"), 0);
        Settle(game);
        return (game, taster, bolt, forest);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);

    [Fact]
    public void TheirBoltIsYoursToCastWithAnyMana()
    {
        var (game, _, bolt, forest) = Taste(wantBolt: true);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(forest).Zone);
        Assert.True(Castable(game, bolt));
    }

    [Fact]
    public void NotOnceTheTasterIsGone()
    {
        var (game, taster, bolt, _) = Taste(wantBolt: true);

        game.MoveToZone(taster, Zone.Graveyard);
        Settle(game);

        Assert.False(Castable(game, bolt));
    }

    [Fact]
    public void ALandIsOnlyExiled()
    {
        var (game, _, bolt, forest) = Taste(wantBolt: false);

        Assert.Equal(Zone.Exile, game.State.Object(forest).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand land && land.Card == forest);
    }
}

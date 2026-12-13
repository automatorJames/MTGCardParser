using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-one (override batch 607): Perplexing Chimera - whenever an opponent casts a spell, you may exchange
/// control of this creature and that spell (you gain the spell, they gain the Chimera), then choose new targets for it.
/// </summary>
public sealed class EngineRoundSevenHundredTwentyOneTests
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

    // The opponent bolts you.
    sealed class AtYou : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(t => t.IsPlayer && t.Player == P0).Take(1)),
            _ => new DecisionResponse(),
        };
    }

    // Takes the swap and sends the bolt at the opponent.
    sealed class Swapper(bool swap) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: swap),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(t => t.IsPlayer && t.Player == P1).DefaultIfEmpty(targets.Candidates.FirstOrDefault()).Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Chimera) Bolted(bool swap)
    {
        var game = Started(new Swapper(swap), new AtYou());
        var chimera = Put(game, Cards.Named("Perplexing Chimera"), 0);
        Put(game, Cards.Basic("Mountain"), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        return (game, chimera);
    }

    [Fact]
    public void SwappedTheBoltIsYoursAndTheChimeraTheirs()
    {
        var (game, chimera) = Bolted(swap: true);

        Assert.Equal(P1, game.State.Object(chimera).Controller);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void DecliningKeepsBoth()
    {
        var (game, chimera) = Bolted(swap: false);

        Assert.Equal(P0, game.State.Object(chimera).Controller);
        Assert.Equal(17, game.State.Player(P0).Life);
    }
}

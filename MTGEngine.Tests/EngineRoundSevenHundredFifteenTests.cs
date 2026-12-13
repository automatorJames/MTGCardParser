using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifteen (override batch 601): Spellweaver Volute - whenever you cast a sorcery spell, copy the enchanted
/// instant card and you may cast the copy free; if you do, the card is exiled and the aura moves to another instant card in a graveyard.
/// </summary>
public sealed class EngineRoundSevenHundredFifteenTests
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

    static (Game Game, ObjectId Volute, ObjectId Bolt, ObjectId Shock) Setup(bool cast)
    {
        var game = Started(new EagerAgent(yesNo: _ => cast), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var volute = Put(game, Cards.Named("Spellweaver Volute"), 0, Zone.Hand);
        var spike = Put(game, Cards.Named("Lava Spike"), 0, Zone.Hand);
        Settle(game);
        Cast(game, volute);
        Assert.Equal(bolt, game.State.Object(volute).AttachedTo);
        Cast(game, spike);
        return (game, volute, bolt, shock);
    }

    static int Life(Game game) => game.State.Player(P0).Life + game.State.Player(P1).Life;

    [Fact]
    public void TheCopyIsCastAndTheAuraMovesOn()
    {
        var (game, volute, bolt, shock) = Setup(cast: true);

        // Lava Spike's 3 and the Bolt copy's 3.
        Assert.Equal(40 - 6, Life(game));
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(volute).Zone);
        Assert.Equal(shock, game.State.Object(volute).AttachedTo);
    }

    [Fact]
    public void DecliningLeavesItWhereItWas()
    {
        var (game, volute, bolt, _) = Setup(cast: false);

        Assert.Equal(40 - 3, Life(game));
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(bolt, game.State.Object(volute).AttachedTo);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and twelve (override batch 400): "creatures banded with it" - the other members of the band the source attacks in
/// (Icatian Skirmishers' first strike, Urza's Engine's trample).
/// </summary>
public sealed class EngineRoundFiveHundredTwelveTests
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

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    static void Attack(Game game, ImmutableList<ObjectId> attackers, ImmutableList<ObjectId> band)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        foreach (var id in attackers)
            game.Emit(new Tapped(id));
        game.Emit(new BandFormed(band));
        game.Emit(new AttackersDeclared(P0, attackers));
        Settle(game);
    }

    [Fact]
    public void SkirmishersGiveTheirBandFirstStrike()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var skirmishers = Put(game, Cards.Named("Icatian Skirmishers"), 0);
        var banded = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var alone = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0);
        Settle(game);

        Attack(game, [skirmishers, banded, alone], [skirmishers, banded]);

        Assert.True(Has(game, banded, "FirstStrike"));
        Assert.False(Has(game, alone, "FirstStrike"));
    }

    [Fact]
    public void EngineTramplesItsBand()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var engine = Put(game, Cards.Named("Urza's Engine"), 0);
        var banded = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var alone = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0);
        Settle(game);
        Attack(game, [engine, banded, alone], [engine, banded]);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));

        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == engine).ToList();
        Assert.Equal(2, offered.Count);
        game.Take(offered[1], P0);
        Settle(game);

        Assert.True(Has(game, banded, "Trample"));
        Assert.False(Has(game, alone, "Trample"));
    }
}

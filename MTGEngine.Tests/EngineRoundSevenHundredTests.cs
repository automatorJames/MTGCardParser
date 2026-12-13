using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred (override batch 587): Beamsplitter Mage - an instant or sorcery that targets only it is copied once, the
/// copy targeting one other creature you control the spell could target, chosen (CopySpell ForEachTarget counted as one).
/// </summary>
public sealed class EngineRoundSevenHundredTests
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

    sealed class TargetingAgent(Func<ChooseTargets, ObjectId?> pick) : IDecisionMaker
    {
        readonly EagerAgent _eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && pick(targets) is { } chosen ? DecisionResponse.Of([TargetRef.Of(chosen)]) : _eager.Decide(state, decision);
    }

    static (Game Game, ObjectId Mage, ObjectId First, ObjectId Second) Growth(int others, bool second = true)
    {
        ObjectId mage = default, first = default, secondOne = default;
        var game = Started(new TargetingAgent(q => q.Prompt == "Choose the copy's target" && second ? secondOne : q.Candidates.Any(x => x.IsObject && x.Object == mage) && q.Prompt != "Choose the copy's target" ? mage : null), new PassiveAgent());
        Put(game, Cards.Basic("Forest"), 0);
        mage = Put(game, Cards.Named("Beamsplitter Mage"), 0);
        if (others > 0)
            first = Put(game, Creature("Elk", "{G}", 2, 2, "Elk"), 0);
        if (others > 1)
            secondOne = Put(game, Creature("Moose", "{G}", 3, 3, "Moose"), 0);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);
        return (game, mage, first, secondOne);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    [Fact]
    public void TheCopyPumpsTheChosenCreature()
    {
        var (game, mage, first, second) = Growth(others: 2);

        Assert.Equal(5, Power(game, mage));
        Assert.Equal(6, Power(game, second));
        Assert.Equal(2, Power(game, first));
    }

    [Fact]
    public void WithOneOtherItIsTheTarget()
    {
        var (game, mage, first, _) = Growth(others: 1);

        Assert.Equal(5, Power(game, mage));
        Assert.Equal(5, Power(game, first));
    }

    [Fact]
    public void WithNoOtherCreatureNoCopy()
    {
        var (game, mage, _, _) = Growth(others: 0);

        Assert.Equal(5, Power(game, mage));
        Assert.Empty(game.State.Stack);
    }
}

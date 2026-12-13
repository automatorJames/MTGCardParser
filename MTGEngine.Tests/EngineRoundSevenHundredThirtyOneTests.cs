using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-one (override batch 617): Firebender Ascension - whenever a creature you control attacking causes
/// a triggered ability of that creature to trigger, a quest counter; with four or more, you may copy that ability (an ObjectEvent
/// "AttackingCausesItsTrigger" fired by Game.PutTriggersOnStack).
/// </summary>
public sealed class EngineRoundSevenHundredThirtyOneTests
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

    static (Game Game, ObjectId Ascension, ObjectId Soldier) Setup(int quest)
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var ascension = Put(game, Cards.Named("Firebender Ascension"), 0);
        Settle(game);
        if (quest > 0)
            game.Emit(new CountersChanged(ascension, "quest", quest, P0));
        var soldier = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P0).Id;
        return (game, ascension, soldier);
    }

    static int Red(Game game) => game.Log.OfType<ManaAdded>().Where(x => x.Player == P0 && x.Color == Color.Red).Sum(x => x.Amount);

    [Fact]
    public void AnAttackTriggerAddsAQuestCounter()
    {
        var (game, ascension, soldier) = Setup(0);

        game.Emit(new AttackersDeclared(P0, [soldier]));
        Settle(game);

        Assert.Equal(1, game.State.Object(ascension).CountersOf("quest"));
        Assert.Equal(1, Red(game));
    }

    [Fact]
    public void AtFourTheAbilityIsCopied()
    {
        var (game, ascension, soldier) = Setup(3);

        game.Emit(new AttackersDeclared(P0, [soldier]));
        Settle(game);

        Assert.Equal(4, game.State.Object(ascension).CountersOf("quest"));
        Assert.Equal(2, Red(game));
    }

    [Fact]
    public void AnOpponentsAttackerDoesNotCount()
    {
        var (game, ascension, _) = Setup(3);
        var theirs = Put(game, Cards.Named("Firebender Ascension"), 1);
        Settle(game);
        var enemy = game.State.Battlefield.Single(x => x.IsToken && x.Controller == P1).Id;

        game.Emit(new AttackersDeclared(P1, [enemy]));
        Settle(game);

        Assert.Equal(3, game.State.Object(ascension).CountersOf("quest"));
        Assert.Equal(1, game.State.Object(theirs).CountersOf("quest"));
    }
}

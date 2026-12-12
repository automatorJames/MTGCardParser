using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and eighty (override batch 369): Lolth, Spider Queen - [-8]: an emblem with "whenever an opponent is dealt
/// combat damage by one or more creatures you control, if that player lost less than 8 life this turn, they lose life equal to the difference."
/// </summary>
public sealed class EngineRoundFourHundredEightyTests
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

    static (Game Game, ObjectId Bear) Emblem()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var lolth = Put(game, Cards.Named("Lolth, Spider Queen"), 0);
        game.Emit(new CountersChanged(lolth, "loyalty", 8));
        var bear = Put(game, Creature("Bear", "{1}{G}", 3, 3, "Bear"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == lolth && x.Text.StartsWith("[-8]")), P0);
        Settle(game);
        return (game, bear);
    }

    [Fact]
    public void CombatDamageTopsTheLossUpToEight()
    {
        var (game, bear) = Emblem();
        Assert.Contains(game.State.Objects.Values, x => x.Zone == Zone.Command && x.Controller == P0);

        game.DealDamage(bear, TargetRef.Of(P1), 3, true);
        Settle(game);

        Assert.Equal(12, game.State.Player(P1).Life);
    }

    [Fact]
    public void NothingOnceEightIsLost()
    {
        var (game, bear) = Emblem();
        game.Emit(new LifeChanged(P1, -9, "test"));

        game.DealDamage(bear, TargetRef.Of(P1), 3, true);
        Settle(game);

        Assert.Equal(8, game.State.Player(P1).Life);
    }

    [Fact]
    public void NotForNoncombatDamage()
    {
        var (game, bear) = Emblem();

        game.DealDamage(bear, TargetRef.Of(P1), 3, false);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }
}

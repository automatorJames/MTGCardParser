using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-three (override batch 570): Pygmy Hippo - attacking unblocked, it may drain the defending player's
/// mana; if it does it deals no combat damage, and its controller adds that much {C} at their next main phase.
/// </summary>
public sealed class EngineRoundSixHundredEightyThreeTests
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

    // Attacks with everything and answers yes/no as told.
    sealed class Attacker(bool drain) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            YesNo => new DecisionResponse(Yes: drain),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId[] Forests, int Life) Attack(bool drain)
    {
        var game = Started(new Attacker(drain), new PassiveAgent());
        Put(game, Cards.Named("Pygmy Hippo"), 0);
        var forests = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 1)).ToArray();
        Settle(game);
        var life = game.State.Player(P1).Life;
        game.PlayTurn(P0);
        return (game, forests, life);
    }

    [Fact]
    public void DrainingItDealsNoDamageAndGivesThatMuchColorlessLater()
    {
        var (game, forests, life) = Attack(drain: true);

        Assert.Equal(life, game.State.Player(P1).Life);
        Assert.All(forests, x => Assert.True(game.State.Object(x).Tapped));
        var main2 = game.Log.ToList().FindLastIndex(x => x is StepBegan { Step: Step.Main2 });
        Assert.Equal(3, game.Log.Skip(main2).OfType<ManaAdded>().Where(x => x.Player == P0 && x.Color is null).Sum(x => x.Amount));
    }

    [Fact]
    public void DecliningItDealsItsDamage()
    {
        var (game, forests, life) = Attack(drain: false);

        Assert.Equal(life - 2, game.State.Player(P1).Life);
        Assert.All(forests, x => Assert.False(game.State.Object(x).Tapped));
        Assert.DoesNotContain(game.Log, x => x is ManaAdded { Color: null } added && added.Player == P0);
    }
}

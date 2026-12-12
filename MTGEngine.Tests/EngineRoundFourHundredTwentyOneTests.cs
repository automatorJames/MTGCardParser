using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-one (override batch 310): The Kingpin of Crime - whenever you attack, you may pay 2 life; if you
/// do, your creatures with toughness greater than their power assign combat damage by toughness this turn.
/// </summary>
public sealed class EngineRoundFourHundredTwentyOneTests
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

    sealed class Raid : IDecisionMaker
    {
        public bool Pay;
        public ImmutableList<ObjectId> Attack = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: Pay),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (int Theirs, int Mine) Attack(bool kingpin, bool pay)
    {
        var raid = new Raid { Pay = pay };
        var game = Started(raid, raid);
        if (kingpin)
            Put(game, Cards.Named("The Kingpin of Crime"), 0);
        var tower = Put(game, Creature("Tower", "{1}{W}", 1, 4), 0);
        var raider = Put(game, Creature("Raider", "{1}{R}", 3, 1), 0);
        raid.Attack = [tower, raider];
        Settle(game);
        game.PlayTurn(P0);
        return (game.State.Player(P1).Life, game.State.Player(P0).Life);
    }

    [Fact]
    public void PayingMakesTougherCreaturesDealTheirToughness()
    {
        var (theirs, mine) = Attack(kingpin: true, pay: true);

        // Tower deals 4 rather than 1; Raider, power above toughness, still deals 3.
        Assert.Equal(20 - 4 - 3, theirs);
        Assert.Equal(18, mine);
    }

    [Fact]
    public void DecliningChangesNothing()
    {
        var (theirs, mine) = Attack(kingpin: true, pay: false);

        Assert.Equal(20 - 1 - 3, theirs);
        Assert.Equal(20, mine);
    }

    [Fact]
    public void WithoutItPowerIsDealt()
    {
        var (theirs, _) = Attack(kingpin: false, pay: true);

        Assert.Equal(20 - 1 - 3, theirs);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and forty-three (override batch 232): Conundrum Sphinx - as it attacks, you and then the opponent
/// (two players) each name a card and reveal their top card: to hand on a match, else to the bottom.
/// </summary>
public sealed class EngineRoundThreeHundredFortyThreeTests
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

    /// <summary>Names the card given; passes otherwise.</summary>
    sealed class Namer(string name) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one => new DecisionResponse(Math.Max(0, one.Options.ToList().IndexOf(name))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Mine, ObjectId Theirs) Attack(string youName, string theyName)
    {
        var game = Started(new Namer(youName), new Namer(theyName));
        var sphinx = Put(game, Cards.Named("Conundrum Sphinx"), 0);
        var mine = Put(game, Creature("Grizzly", "{1}{G}", 2, 2), 0, Zone.Library);
        var theirs = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1, Zone.Library);
        // Other names each could choose.
        Put(game, Creature("Elf", "{G}", 1, 1), 0, Zone.Graveyard);
        Put(game, Creature("Goblin", "{R}", 1, 1), 1, Zone.Graveyard);
        game.Emit(new AttackersDeclared(P0, [sphinx]));
        game.CheckStateAndTriggers();
        Settle(game);
        return (game, mine, theirs);
    }

    [Fact]
    public void EachRightGuessGoesToHand()
    {
        var (game, mine, theirs) = Attack("Grizzly", "Ogre");

        Assert.Equal(Zone.Hand, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(theirs).Zone);
    }

    [Fact]
    public void EachWrongGuessGoesToTheBottom()
    {
        var (game, mine, theirs) = Attack("Elf", "Goblin");

        Assert.Equal(mine, game.State.Player(P0).Library.Last());
        Assert.Equal(theirs, game.State.Player(P1).Library.Last());
    }

    [Fact]
    public void EachPlayerIsJudgedByTheirOwnName()
    {
        var (game, mine, theirs) = Attack("Grizzly", "Goblin");

        Assert.Equal(Zone.Hand, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Library, game.State.Object(theirs).Zone);
    }
}

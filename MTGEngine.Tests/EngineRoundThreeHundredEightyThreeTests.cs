using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-three (override batch 272): Guild Feud - each player reveals three, may put a creature from
/// among them onto the battlefield, and the rest go to the graveyard; two creatures put this way fight.
/// </summary>
public sealed class EngineRoundThreeHundredEightyThreeTests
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

    static List<ObjectId> Top(Game game, int player, params CardDefinition[] cards)
    {
        var ids = cards.Reverse().Select(c => Put(game, c, player, Zone.Library)).ToList();
        ids.Reverse();
        return ids;
    }

    static void Upkeep(Game game)
    {
        Put(game, Cards.Named("Guild Feud"), 0);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Settle(game);
    }

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    [Fact]
    public void TwoCreaturesPutThisWayFight()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var theirs = Top(game, 1, Creature("Their Ogre", "{2}{R}", 3, 3), Cards.Named("Shock"), Cards.Named("Shock"));
        var mine = Top(game, 0, Creature("My Bear", "{1}{G}", 2, 2), Cards.Named("Divination"), Cards.Named("Divination"));

        Upkeep(game);

        Assert.Equal(Zone.Battlefield, Where(game, theirs[0]));
        Assert.Equal(P1, game.State.Object(theirs[0]).Controller);
        Assert.Equal(2, game.State.Object(theirs[0]).Damage);
        Assert.Equal(Zone.Graveyard, Where(game, mine[0]));
        Assert.All(theirs.Skip(1).Concat(mine.Skip(1)), id => Assert.Equal(Zone.Graveyard, Where(game, id)));
    }

    [Fact]
    public void WithOnlyOneCreatureThereIsNoFight()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var theirs = Top(game, 1, Creature("Their Ogre", "{2}{R}", 3, 3), Cards.Named("Shock"), Cards.Named("Shock"));
        var mine = Top(game, 0, Cards.Named("Divination"), Cards.Named("Divination"), Cards.Named("Shock"));

        Upkeep(game);

        Assert.Equal(Zone.Battlefield, Where(game, theirs[0]));
        Assert.Equal(0, game.State.Object(theirs[0]).Damage);
        Assert.All(mine, id => Assert.Equal(Zone.Graveyard, Where(game, id)));
    }

    [Fact]
    public void DecliningPutsEverythingInTheGraveyards()
    {
        var game = Started(new EagerAgent(yesNo: _ => false), new EagerAgent(yesNo: _ => false));
        var theirs = Top(game, 1, Creature("Their Ogre", "{2}{R}", 3, 3), Cards.Named("Shock"), Cards.Named("Shock"));
        var mine = Top(game, 0, Creature("My Bear", "{1}{G}", 2, 2), Cards.Named("Divination"), Cards.Named("Divination"));

        Upkeep(game);

        Assert.All(theirs.Concat(mine), id => Assert.Equal(Zone.Graveyard, Where(game, id)));
    }
}

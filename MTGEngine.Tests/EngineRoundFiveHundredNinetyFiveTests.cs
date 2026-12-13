using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-five (override batch 483): Rickety Gazebo's mill four and up to two permanent cards back, and Misty
/// Salon's x/x flier for the unlocked doors.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyFiveTests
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

    static Game Ready(string basic)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 8; i++)
            Put(game, Cards.Basic(basic), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void CastDoor(Game game, ObjectId room, bool back)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && (x.Alternative == Game.BackFaceCast) == back), P0);
        Settle(game);
    }

    [Fact]
    public void TheGazeboReturnsTwoPermanents()
    {
        var game = Ready("Forest");
        var room = Put(game, Cards.Named("Greenhouse // Rickety Gazebo"), 0, Zone.Hand);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 0, Zone.Library);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Library);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0, Zone.Library);
        var top = game.State.Player(P0).Library.Take(4).ToList();
        Assert.Equal(4, new[] { bear, elk, growth, ogre }.Count(top.Contains));

        CastDoor(game, room, back: true);

        Assert.Equal(Zone.Graveyard, game.State.Object(growth).Zone);
        Assert.Equal(2, new[] { bear, elk, ogre }.Count(x => game.State.Object(x).Zone == Zone.Hand));
        Assert.Equal(1, new[] { bear, elk, ogre }.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
    }

    static ObjectId Spirit(Game game) => game.State.Battlefield.Single(x => x.Card.Subtypes.Contains("Spirit")).Id;

    [Fact]
    public void TheSalonCountsItsOwnDoor()
    {
        var game = Ready("Island");
        var room = Put(game, Cards.Named("Smoky Lounge // Misty Salon"), 0, Zone.Hand);

        CastDoor(game, room, back: true);

        var spirit = Characteristics.Of(game.State, game.State.Object(Spirit(game)));
        Assert.Equal(1, spirit.Power);
        Assert.True(spirit.HasKeyword("Flying"));
    }

    [Fact]
    public void TheSalonCountsOtherRoomsDoors()
    {
        var game = Ready("Island");
        var greenhouse = Put(game, Cards.Named("Greenhouse // Rickety Gazebo"), 0);
        game.Emit(new ChoiceRecorded(greenhouse, Game.DoorsChoice, "Front"));
        var room = Put(game, Cards.Named("Smoky Lounge // Misty Salon"), 0, Zone.Hand);
        Settle(game);

        CastDoor(game, room, back: true);

        var other = Game.UnlockedDoorsOf(game.State.Battlefield.First(x => x.Card.Name.StartsWith("Greenhouse")));
        Assert.True(other >= 1);
        Assert.Equal(1 + other, Characteristics.Of(game.State, game.State.Object(Spirit(game))).Power);
    }
}

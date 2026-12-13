using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and eighty (override batch 468): Close Encounter (engine: a ChooseEffect cost from a union of two pools,
/// and the Warped designation) - the chosen creature you control or warped card you own in exile deals damage equal to its power.
/// </summary>
public sealed class EngineRoundFiveHundredEightyTests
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

    sealed class Picker : IDecisionMaker
    {
        public HashSet<ObjectId> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Any(x => x.IsObject && Picks.Contains(x.Object.Value)) =>
                DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value)).Take(1)),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, Picker You, ObjectId Spell, ObjectId Elk) Ready()
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        var spell = Put(game, Cards.Named("Close Encounter"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, you, spell, elk);
    }

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);

    [Fact]
    public void TheChosenCreaturesPower()
    {
        var (game, you, spell, elk) = Ready();
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0);
        you.Picks = [ogre, elk];
        Cast(game, spell);

        Assert.Equal(Zone.Graveyard, game.State.Object(elk).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
    }

    [Fact]
    public void OrAWarpedCardInExile()
    {
        var (game, you, spell, elk) = Ready();
        var warped = Put(game, Creature("Wurm", "{4}{G}", 5, 5, "Wurm"), 0, Zone.Exile);
        game.Emit(new ChoiceRecorded(warped, "CastableFromExileAfter", "0"));
        you.Picks = [warped, elk];
        Assert.True(Castable(game, spell));
        Cast(game, spell);

        Assert.Equal(Zone.Graveyard, game.State.Object(elk).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(warped).Zone);
    }

    [Fact]
    public void NotJustAnyExiledCard()
    {
        var (game, _, spell, _) = Ready();
        Put(game, Creature("Wurm", "{4}{G}", 5, 5, "Wurm"), 0, Zone.Exile);

        Assert.False(Castable(game, spell));
    }

    [Fact]
    public void AWeakChoiceLeavesItStanding()
    {
        var (game, you, spell, elk) = Ready();
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        you.Picks = [bear, elk];
        Cast(game, spell);

        Assert.Equal(Zone.Battlefield, game.State.Object(elk).Zone);
        Assert.Equal(2, game.State.Object(elk).Damage);
    }
}

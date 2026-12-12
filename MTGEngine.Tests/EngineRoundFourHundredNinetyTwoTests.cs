using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ninety-two (override batch 380): Superior Foes of Spider-Man - casting a spell with mana value 4 or more
/// may exile your top card, playable until you exile another card with it.
/// </summary>
public sealed class EngineRoundFourHundredNinetyTwoTests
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

    static (Game Game, ObjectId Bear, ObjectId Ogre) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Superior Foes of Spider-Man"), 0);
        for (var i = 0; i < 12; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{G}", 3, 3, "Ogre"), 0, Zone.Library);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        Settle(game);
        return (game, bear, ogre);
    }

    static CardDefinition Big => Creature("Wurm", "{3}{G}", 4, 4, "Wurm");

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    [Fact]
    public void ABigSpellExilesTheTopCardToPlay()
    {
        var (game, bear, _) = Setup();

        Cast(game, Put(game, Big, 0, Zone.Hand));

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.True(Castable(game, bear));
    }

    [Fact]
    public void UntilAnotherIsExiled()
    {
        var (game, bear, ogre) = Setup();
        Cast(game, Put(game, Big, 0, Zone.Hand));

        Cast(game, Put(game, Big, 0, Zone.Hand));

        Assert.Equal(Zone.Exile, game.State.Object(ogre).Zone);
        Assert.False(Castable(game, bear));
        Assert.True(Castable(game, ogre));
    }

    [Fact]
    public void NotForASmallSpell()
    {
        var (game, bear, _) = Setup();

        Cast(game, Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0, Zone.Hand));

        Assert.Equal(Zone.Library, game.State.Object(bear).Zone);
    }
}

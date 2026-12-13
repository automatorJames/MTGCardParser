using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twelve (override batch 598): Expose the Culprit - exile any number of face-up creatures you control with
/// disguise, then cloak them (face down 2/2s with ward {2}).
/// </summary>
public sealed class EngineRoundSevenHundredTwelveTests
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

    // A face-down card in exile put onto the battlefield by anything else enters face up.
    [Fact]
    public void AFaceDownExiledCardReturnsFaceUp()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Exile);
        game.Emit(new TurnedFace(bear, FaceDown: true));

        game.MoveToZone(bear, Zone.Battlefield, P0);

        Assert.False(game.State.Object(bear).FaceDown);
    }

    static (Game Game, ObjectId Expose, ObjectId Bonebrute, ObjectId Bear) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var bonebrute = Put(game, Cards.Named("Hunted Bonebrute"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var expose = Put(game, Cards.Named("Expose the Culprit"), 0, Zone.Hand);
        Settle(game);
        return (game, expose, bonebrute, bear);
    }

    [Fact]
    public void DisguiseCreaturesAreCloaked()
    {
        var (game, expose, bonebrute, bear) = Setup();
        var dogs = game.State.Battlefield.Count(x => x.Controller == P1);

        Cast(game, expose);

        Assert.True(game.State.Object(bonebrute).FaceDown);
        // Face down as it enters: its own "when this creature enters" doesn't trigger.
        Assert.Equal(dogs, game.State.Battlefield.Count(x => x.Controller == P1));
        var cloaked = Assert.Single(game.State.Battlefield, x => x.FaceDown);
        Assert.Equal("Hunted Bonebrute", cloaked.Card.Name);
        Assert.Equal((2, 2), (Characteristics.Of(game.State, cloaked).Power, Characteristics.Of(game.State, cloaked).Toughness));
        Assert.True(Characteristics.Of(game.State, cloaked).HasKeyword("Ward"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.False(game.State.Object(bear).FaceDown);
    }
}

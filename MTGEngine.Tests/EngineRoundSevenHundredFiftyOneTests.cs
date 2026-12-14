using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-one (override batch 637): Illusionary Mask - {x}: a creature card from your hand whose mana cost the
/// mana spent on {x} could pay is cast face down as a 2/2 without paying its mana cost (CastFaceDownWithinManaSpent; a free FaceDownCast
/// "Masked"); not yet turned face up, it's turned face up first as it would become tapped, deal or be dealt damage (Game.Unmask).
/// </summary>
public sealed class EngineRoundSevenHundredFiftyOneTests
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

    static (Game Game, ObjectId Bear, ObjectId Drake) Masked(bool cast = true)
    {
        var game = Started(new EagerAgent(yesNo: _ => cast), new PassiveAgent());
        var mask = Put(game, Cards.Named("Illusionary Mask"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var drake = Put(game, Creature("Drake", "{U}", 1, 1, "Drake"), 0, Zone.Hand);
        var bear = Put(game, Creature("Bear", "{1}{G}", 3, 3, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mask), P0);
        Settle(game);
        return (game, bear, drake);
    }

    [Fact]
    public void ACreatureTheManaCouldPayForIsCastFaceDown()
    {
        var (game, bear, drake) = Masked();

        var down = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, down.Zone);
        Assert.True(down.FaceDown);
        Assert.Equal((2, 2), Stats(game, bear));
        Assert.Equal(Zone.Hand, game.State.Object(drake).Zone);
        Assert.True(game.State.Battlefield.Where(x => x.Card.Name == "Forest").All(x => x.Tapped));
    }

    [Fact]
    public void TappingTurnsItFaceUpFirst()
    {
        var (game, bear, _) = Masked();

        game.Emit(new Tapped(bear));

        var up = game.State.Object(bear);
        Assert.False(up.FaceDown);
        Assert.True(up.Tapped);
        Assert.Equal((3, 3), Stats(game, bear));
    }

    [Fact]
    public void DamageTurnsItFaceUpFirst()
    {
        var (game, bear, _) = Masked();

        game.Emit(new DamageDealt(null, TargetRef.Of(bear), 1, false));

        Assert.False(game.State.Object(bear).FaceDown);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void DecliningCastsNothing()
    {
        var (game, bear, _) = Masked(cast: false);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
    }
}

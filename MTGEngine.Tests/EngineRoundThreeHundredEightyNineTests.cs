using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-nine (override batch 278): Clone Shell - one of the top four exiled face down, the rest to the
/// bottom; when it dies, the exiled card turned face up and put onto the battlefield if it's a creature card.
/// </summary>
public sealed class EngineRoundThreeHundredEightyNineTests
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

    static (Game Game, ObjectId Shell, ObjectId Imprinted) Imprint(CardDefinition first)
    {
        var game = Started();
        // (Library puts go on top: the last put is the top card, which is the one exiled.)
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Forest"), 0, Zone.Library);
        var imprinted = Put(game, first, 0, Zone.Library);
        var shell = Put(game, Cards.Named("Clone Shell"), 0);
        Settle(game);
        return (game, shell, imprinted);
    }

    static void Kill(Game game, ObjectId shell)
    {
        game.Emit(new ZoneMoved(shell, Zone.Battlefield, Zone.Graveyard, P0));
        game.CheckStateAndTriggers();
        Settle(game);
    }

    [Fact]
    public void ExilesOneFaceDownAndTheRestGoToTheBottom()
    {
        var (game, _, imprinted) = Imprint(Creature("Hidden", "{3}{G}", 4, 4));

        Assert.Equal(Zone.Exile, game.State.Object(imprinted).Zone);
        Assert.True(game.State.Object(imprinted).FaceDown);
        Assert.Equal(3, game.State.Player(P0).Library.TakeLast(3).Count(id => game.State.Object(id).Card.Name == "Forest"));
    }

    [Fact]
    public void ACreatureCardComesBackWhenItDies()
    {
        var (game, shell, imprinted) = Imprint(Creature("Hidden", "{3}{G}", 4, 4));

        Kill(game, shell);

        Assert.Equal(Zone.Battlefield, game.State.Object(imprinted).Zone);
        Assert.Equal(P0, game.State.Object(imprinted).Controller);
        Assert.Equal(Zone.Graveyard, game.State.Object(shell).Zone);
    }

    [Fact]
    public void ANoncreatureCardIsOnlyTurnedFaceUp()
    {
        var (game, shell, imprinted) = Imprint(Cards.Named("Mountain"));

        Kill(game, shell);

        Assert.Equal(Zone.Exile, game.State.Object(imprinted).Zone);
        Assert.False(game.State.Object(imprinted).FaceDown);
        Assert.Equal(Zone.Graveyard, game.State.Object(shell).Zone);
    }
}

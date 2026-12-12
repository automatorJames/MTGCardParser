using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-two (override batch 271): Black Cat, Cunning Thief - two of the opponent's top nine exiled face
/// down, playable while they stay exiled, with mana of any type.
/// </summary>
public sealed class EngineRoundThreeHundredEightyTwoTests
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

    static (Game Game, List<ObjectId> Top) Steal()
    {
        var game = Started();
        // The opponent's top nine, top first: two green bears, then seven more.
        var top = Enumerable.Range(0, 9).Select(i => Creature($"Their Card {i}", "{1}{G}", 2, 2)).ToArray();
        var ids = top.Reverse().Select(c => Put(game, c, 1, Zone.Library)).ToList();
        ids.Reverse();
        Put(game, Cards.Named("Black Cat, Cunning Thief"), 0);
        Settle(game);
        return (game, ids);
    }

    [Fact]
    public void TwoAreExiledAndTheRestGoToTheBottom()
    {
        var (game, top) = Steal();

        var exiled = top.Where(x => game.State.Object(x).Zone == Zone.Exile).ToList();
        Assert.Equal(2, exiled.Count);
        Assert.All(exiled, x => Assert.True(game.State.Object(x).FaceDown));
        var library = game.State.Player(P1).Library;
        Assert.All(top.Except(exiled), x => Assert.Contains(x, library.TakeLast(7)));
    }

    [Fact]
    public void AnExiledCardCanBeCastWithAnyTypeOfMana()
    {
        var (game, top) = Steal();
        var stolen = top.First(x => game.State.Object(x).Zone == Zone.Exile);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));

        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == stolen);
        Cast(game, stolen);

        Assert.Equal(Zone.Battlefield, game.State.Object(stolen).Zone);
        Assert.Equal(P0, game.State.Object(stolen).Controller);
    }

    [Fact]
    public void TheOpponentCantCastTheirOwnExiledCards()
    {
        var (game, top) = Steal();
        var stolen = top.First(x => game.State.Object(x).Zone == Zone.Exile);
        game.Emit(new ManaAdded(P1, Color.Green, 2));

        Assert.DoesNotContain(game.LegalActions(P1).OfType<CastSpell>(), x => x.Card == stolen);
    }
}

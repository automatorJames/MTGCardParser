using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and nine (override batch 596): The Book of Vile Darkness - {T}, exile it and artifacts you control named Eye
/// of Vecna and Hand of Vecna: Vecna, a legendary 8/8 black Zombie God token with indestructible and the exiled cards' triggered abilities.
/// </summary>
public sealed class EngineRoundSevenHundredNineTests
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

    static (Game Game, ObjectId Book) Library(bool hand)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var book = Put(game, Cards.Named("The Book of Vile Darkness"), 0);
        Put(game, Cards.Named("Eye of Vecna"), 0);
        if (hand)
            Put(game, Cards.Named("Hand of Vecna"), 0);
        Settle(game);
        return (game, book);
    }

    static ActivateAbility Assemble(Game game, ObjectId book) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == book);

    [Fact]
    public void ExilingTheThreeCreatesVecnaWithTheirTriggers()
    {
        var (game, book) = Library(hand: true);

        game.Take(Assemble(game, book), P0);
        Settle(game);

        var vecna = Assert.Single(game.State.Battlefield, x => x.IsToken);
        var traits = Characteristics.Of(game.State, vecna);
        Assert.Equal("Vecna", vecna.Card.Name);
        Assert.Equal((8, 8), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Indestructible"));
        Assert.Equal(3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
        // The Book's end-step zombie, the Eye's upkeep draw, the Hand's combat pump: four triggered abilities among the three (Eye has two).
        Assert.True(Characteristics.AbilitiesOf(game.State, vecna).OfType<MTGRulesIR.Model.TriggeredAbility>().Count() >= 3);
    }

    [Fact]
    public void WithoutTheHandNoVecna()
    {
        var (game, book) = Library(hand: false);

        Assert.Null(Assemble(game, book));
    }
}

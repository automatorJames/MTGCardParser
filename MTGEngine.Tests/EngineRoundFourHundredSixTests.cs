using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and six (override batch 295): Quicksilver Elemental - blue mana may be spent as though it were mana of any
/// color on its own abilities' activation costs, the ones it gains too.
/// </summary>
public sealed class EngineRoundFourHundredSixTests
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

    /// <summary>The elemental, having taken a Shivan Dragon's "{r}: +1/+0" with one Island, and one more land of <paramref name="land"/>.</summary>
    static (Game Game, ObjectId Elemental, ObjectId Dragon) Borrowed(string land)
    {
        var game = Started();
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 1);
        var elemental = Put(game, Cards.Named("Quicksilver Elemental"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic(land), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(a => a.Source == elemental), P0);
        Settle(game);
        return (game, elemental, dragon);
    }

    static List<ActivateAbility> Firebreathing(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == source && a.Text.Contains("+1/+0", StringComparison.Ordinal)).ToList();

    [Fact]
    public void BlueManaPaysTheBorrowedRedCost()
    {
        var (game, elemental, _) = Borrowed("Island");

        game.Take(Assert.Single(Firebreathing(game, elemental)), P0);
        Settle(game);

        Assert.Equal(4, Stats(game, elemental).Power);
    }

    [Fact]
    public void OtherManaDoesNot()
    {
        var (game, elemental, _) = Borrowed("Forest");

        Assert.Empty(Firebreathing(game, elemental));
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.Single(Firebreathing(game, elemental));
    }

    [Fact]
    public void OnlyItsOwnAbilities()
    {
        var game = Started();
        Put(game, Cards.Named("Quicksilver Elemental"), 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Settle(game);

        Assert.Empty(Firebreathing(game, dragon));
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.Single(Firebreathing(game, dragon));
    }
}

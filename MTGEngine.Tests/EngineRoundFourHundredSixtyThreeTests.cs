using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-three (override batch 352): Painter's Servant - cards off the battlefield, spells and permanents
/// are the chosen color in addition to their other colors.
/// </summary>
public sealed class EngineRoundFourHundredSixtyThreeTests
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

    static ImmutableHashSet<Color> ColorsOf(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Colors;

    static (Game Game, Color Chosen) Painted()
    {
        var game = Started();
        var servant = Put(game, Cards.Named("Painter's Servant"), 0);
        Settle(game);
        var chosen = Colors.OfName(game.State.Object(servant).Chosen("Color"));
        Assert.NotNull(chosen);
        return (game, chosen.Value);
    }

    [Fact]
    public void CardsInEveryZoneTakeTheChosenColor()
    {
        var (game, chosen) = Painted();
        var golem = Creature("Golem", "{3}", 3, 3);
        var inHand = Put(game, golem, 1, Zone.Hand);
        var inGraveyard = Put(game, golem, 0, Zone.Graveyard);
        var inLibrary = Put(game, golem, 1, Zone.Library);
        var onBattlefield = Put(game, golem, 1);

        foreach (var id in new[] { inHand, inGraveyard, inLibrary, onBattlefield })
            Assert.Equal([chosen], ColorsOf(game, id).ToList());
    }

    [Fact]
    public void InAdditionToTheirOwnColors()
    {
        var (game, chosen) = Painted();
        var own = chosen == Color.Green ? Color.Red : Color.Green;
        var creature = Put(game, Creature("Beast", own == Color.Green ? "{1}{G}" : "{1}{R}", 2, 2), 1, Zone.Hand);

        Assert.Contains(own, ColorsOf(game, creature));
        Assert.Contains(chosen, ColorsOf(game, creature));
    }

    [Fact]
    public void WithoutTheServantAColorlessCardStaysColorless()
    {
        var game = Started();
        var golem = Put(game, Creature("Golem", "{3}", 3, 3), 1, Zone.Hand);
        Settle(game);

        Assert.Empty(ColorsOf(game, golem));
    }

    // The same reach, fixed with it: Mycosynth Lattice's off-battlefield half, for either player's cards.
    [Fact]
    public void LatticeMakesTheirHandColorless()
    {
        var game = Started();
        Put(game, Cards.Named("Mycosynth Lattice"), 0);
        var beast = Put(game, Creature("Beast", "{1}{R}", 2, 2), 1, Zone.Hand);
        Settle(game);

        Assert.Empty(ColorsOf(game, beast));
    }
}

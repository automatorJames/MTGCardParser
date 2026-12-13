using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-four (override batch 610): Balduvian Shaman - change a color word on a white enchantment you
/// control without cumulative upkeep (ChangeText), which then gains cumulative upkeep {1} for good (a Lasting GrantAbility, RestOfGame).
/// </summary>
public sealed class EngineRoundSevenHundredTwentyFourTests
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

    static (Game Game, ObjectId Crusade, ObjectId Knight, ObjectId Merfolk, ActivateAbility Change) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var shaman = Put(game, Cards.Named("Balduvian Shaman"), 0);
        var crusade = Put(game, Cards.Named("Crusade"), 0);
        var knight = Put(game, Creature("Knight", "{1}{W}", 2, 2, "Knight"), 0);
        var merfolk = Put(game, Creature("Merfolk", "{1}{U}", 2, 2, "Merfolk"), 0);
        Settle(game);
        return (game, crusade, knight, merfolk, game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == shaman));
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    [Fact]
    public void CrusadeNowPumpsBlueAndGainsCumulativeUpkeep()
    {
        var (game, crusade, knight, merfolk, change) = Setup();
        Assert.Equal(3, Power(game, knight));

        game.Take(change, P0);
        Settle(game);

        // White became the first other color word offered: blue.
        Assert.Equal(2, Power(game, knight));
        Assert.Equal(3, Power(game, merfolk));
        Assert.True(Characteristics.Of(game.State, game.State.Object(crusade)).HasKeyword("CumulativeUpkeep"));
    }

    [Fact]
    public void ItLastsPastTheTurn()
    {
        var (game, crusade, _, merfolk, change) = Setup();
        game.Take(change, P0);
        Settle(game);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));

        Assert.True(Characteristics.Of(game.State, game.State.Object(crusade)).HasKeyword("CumulativeUpkeep"));
        Assert.Equal(3, Power(game, merfolk));
    }

    [Fact]
    public void AnEnchantmentWithCumulativeUpkeepIsNoTarget()
    {
        var (game, crusade, _, _, change) = Setup();
        game.Take(change, P0);
        Settle(game);
        game.Emit(new Untapped(game.State.Battlefield.First(x => x.Card.Name == "Balduvian Shaman").Id));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => game.State.Object(x.Source).Card.Name == "Balduvian Shaman");
    }
}

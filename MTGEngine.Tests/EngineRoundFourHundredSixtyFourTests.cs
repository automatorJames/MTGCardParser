using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-four (override batch 353): Evolving Door - sacrifice a creature, search for a creature card with
/// exactly one more color than it had, exile it, and you may cast it (the new Colors characteristic, a color count).
/// </summary>
public sealed class EngineRoundFourHundredSixtyFourTests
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

    sealed class Searcher : IDecisionMaker
    {
        public ObjectId Fodder;
        public readonly List<ImmutableList<TargetRef>> Offered = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Fodder)):
                    return DecisionResponse.Of([TargetRef.Of(Fodder)]);
                case ChooseTargets targets:
                    Offered.Add(targets.Candidates);
                    return DecisionResponse.Of([targets.Candidates[0]]);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Searcher You, ObjectId Door) Board(string fodderCost)
    {
        var you = new Searcher();
        var game = Started(you, new PassiveAgent());
        var door = Put(game, Cards.Named("Evolving Door"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Island"), 0);
        you.Fodder = Put(game, Creature("Fodder", fodderCost, 1, 1), 0);
        Settle(game);
        return (game, you, door);
    }

    static void Open(Game game, ObjectId door)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == door), P0);
        Settle(game);
    }

    [Fact]
    public void AMonocoloredCreatureFindsATwoColoredOne()
    {
        var (game, you, door) = Board("{G}");
        var mono = Put(game, Creature("Elf", "{G}", 1, 1), 0, Zone.Library);
        var two = Put(game, Creature("Knight", "{G}{W}", 2, 2), 0, Zone.Library);
        var three = Put(game, Creature("Hydra", "{G}{W}{U}", 3, 3), 0, Zone.Library);

        Open(game, door);

        Assert.Equal(Zone.Graveyard, game.State.Object(you.Fodder).Zone);
        var searched = Assert.Single(you.Offered);
        Assert.Equal([TargetRef.Of(two)], searched);
        Assert.Equal(Zone.Library, game.State.Object(mono).Zone);
        Assert.Equal(Zone.Library, game.State.Object(three).Zone);
        // Exiled, and cast from there as the ability resolves.
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Exile } moved && moved.Object == two);
        Assert.Contains(game.Log, x => x is SpellCast cast && cast.Item.Spell == two);
    }

    [Fact]
    public void AColorlessCreatureFindsAMonocoloredOne()
    {
        var (game, you, door) = Board("{1}");
        var mono = Put(game, Creature("Elf", "{G}", 1, 1), 0, Zone.Library);
        Put(game, Creature("Knight", "{G}{W}", 2, 2), 0, Zone.Library);
        Put(game, Creature("Golem", "{2}", 2, 2), 0, Zone.Library);

        Open(game, door);

        Assert.Equal([TargetRef.Of(mono)], Assert.Single(you.Offered));
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Exile } moved && moved.Object == mono);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-six (override batch 355): Sphinx Ambassador - on combat damage to a player, you search their library
/// for a card; they name a card, and a creature card you found without that name may be put onto the battlefield under your control.
/// </summary>
public sealed class EngineRoundFourHundredSixtySixTests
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

    sealed class Seeker : IDecisionMaker
    {
        public ObjectId Want;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Want)) => DecisionResponse.Of([TargetRef.Of(Want)]),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    sealed class Namer(string name) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne one when one.Options.Contains(name) => new DecisionResponse(Index: one.Options.IndexOf(name)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Found) Hit(string named, bool creature = true)
    {
        var you = new Seeker();
        var game = Started(you, new Namer(named));
        var sphinx = Put(game, Cards.Named("Sphinx Ambassador"), 0);
        you.Want = Put(game, creature ? Creature("Giant", "{4}{G}", 7, 7, "Giant") : Cards.Basic("Forest"), 1, Zone.Library);
        Put(game, Creature("Elf", "{G}", 1, 1), 1, Zone.Library);
        Settle(game);
        game.DealDamage(sphinx, TargetRef.Of(P1), 5, true);
        Settle(game);
        return (game, you.Want);
    }

    [Fact]
    public void MisnamedTheCreatureIsYours()
    {
        var (game, giant) = Hit("Elf");

        Assert.Equal(Zone.Battlefield, game.State.Object(giant).Zone);
        Assert.Equal(P0, game.State.Object(giant).Controller);
    }

    [Fact]
    public void NamedItStaysInTheirLibrary()
    {
        var (game, giant) = Hit("Giant");

        Assert.Equal(Zone.Library, game.State.Object(giant).Zone);
    }

    [Fact]
    public void ANoncreatureCardStays()
    {
        var (game, forest) = Hit("Elf", creature: false);

        Assert.Equal(Zone.Library, game.State.Object(forest).Zone);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-eight (override batch 641): "target creature of an opponent's choice they control" (Preacher,
/// Evangelize, Arena) is a creature that opponent controls, and the opponent picks it (TargetSlot.ChosenBy from the filter's ChosenBy;
/// the filter's unbound "they" is the chooser); Echo Chamber's "an opponent chooses target creature they control" says so in its IR.
/// Before, "they" named no one at all and none of these could be activated or cast.
/// </summary>
public sealed class EngineRoundSevenHundredFiftyEightTests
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

    /// <summary>The opponent: picks the target named <paramref name="name"/>, declines everything else.</summary>
    sealed class PickAgent(string name) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(c => c.IsObject && state.Object(c.Object.Value)?.Card.Name == name).Take(1)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseNumber asked => new DecisionResponse(Number: asked.Min),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Big, ObjectId Small) Board(string card, out ObjectId source, int plains = 0, bool theirs = true)
    {
        var game = Started(new EagerAgent(), new PickAgent("Small"));
        source = Put(game, Cards.Named(card), 0, Cards.Named(card).Types.Contains("Sorcery") ? Zone.Hand : Zone.Battlefield);
        for (var i = 0; i < plains; i++)
            Put(game, Cards.Basic("Plains"), 0);
        // Our own creature, which isn't theirs to choose.
        Put(game, Creature("Ours", "{G}", 1, 1), 0);
        var big = theirs ? Put(game, Creature("Big", "{4}{G}", 5, 5), 1) : default;
        var small = theirs ? Put(game, Creature("Small", "{G}", 1, 1), 1) : default;
        Settle(game);
        return (game, big, small);
    }

    [Fact]
    public void PreacherGainsTheCreatureTheOpponentPicks()
    {
        var (game, big, small) = Board("Preacher", out var preacher);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == preacher), P0);
        Settle(game);

        Assert.Equal(P0, game.State.Object(small).Controller);
        Assert.Equal(P1, game.State.Object(big).Controller);
    }

    [Fact]
    public void PreacherHasNoTargetWhenTheOpponentHasNoCreature()
    {
        var (game, _, _) = Board("Preacher", out var preacher, theirs: false);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == preacher);
    }

    [Fact]
    public void EvangelizeTakesTheCreatureTheOpponentPicks()
    {
        var (game, big, small) = Board("Evangelize", out var evangelize, plains: 5);

        Cast(game, evangelize);

        Assert.Equal(P0, game.State.Object(small).Controller);
        Assert.Equal(P1, game.State.Object(big).Controller);
    }

    [Fact]
    public void EchoChamberCopiesTheCreatureTheOpponentPicks()
    {
        var (game, _, _) = Board("Echo Chamber", out var chamber, plains: 4);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chamber), P0);
        Settle(game);

        var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
        Assert.Equal("Small", token.Card.Name);
        Assert.Equal(P0, token.Controller);
    }

    [Fact]
    public void EchoChamberHasNoTargetWhenTheOpponentHasNoCreature()
    {
        var (game, _, _) = Board("Echo Chamber", out var chamber, plains: 4, theirs: false);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == chamber);
    }
}

using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-two (override batch 550): cards another player puts onto the battlefield from their own library enter
/// under that player's control - Clear the Land, Blessed Reincarnation, Dire-Strain Rampage, Gate to the Aether (and, the same way, Natural
/// Balance, Oath of Lieges, Krenko's Buzzcrusher).
/// </summary>
public sealed class EngineRoundSixHundredSixtyTwoTests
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

    // Aims at the other player's things and says yes.
    sealed class AtThem(PlayerId me) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets { Prompt: "Search: choose cards" } t => DecisionResponse.Of(t.Candidates.Take(t.Max)),
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Where(x => !x.IsObject || state.Object(x.Object.Value)?.Controller != me).Take(Math.Max(1, t.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static void ClearLibrary(Game game, PlayerId player)
    {
        foreach (var seeded in game.State.Player(player).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, player);
    }

    static void CastIt(Game game, ObjectId spell)
    {
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void ClearTheLandGivesEachPlayerTheirOwnLands()
    {
        var game = Started(new AtThem(P0), new AtThem(P1));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var spell = Put(game, Cards.Named("Clear the Land"), 0, Zone.Hand);
        ClearLibrary(game, P0);
        ClearLibrary(game, P1);
        var mine = Put(game, Cards.Basic("Plains"), 0, Zone.Library);
        var theirs = Put(game, Cards.Basic("Island"), 1, Zone.Library);
        Settle(game);

        CastIt(game, spell);

        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(P0, game.State.Object(mine).Controller);
        Assert.Equal(P1, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void BlessedReincarnationsCreatureIsTheirs()
    {
        var game = Started(new AtThem(P0), new AtThem(P1));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var spell = Put(game, Cards.Named("Blessed Reincarnation"), 0, Zone.Hand);
        var victim = Put(game, Creature("Victim", "{1}{G}", 2, 2), 1);
        ClearLibrary(game, P1);
        var found = Put(game, Creature("Found", "{G}", 1, 1), 1, Zone.Library);
        Settle(game);

        CastIt(game, spell);

        Assert.Equal(Zone.Exile, game.State.Object(victim).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(found).Zone);
        Assert.Equal(P1, game.State.Object(found).Controller);
    }

    [Fact]
    public void DireStrainRampagesLandsAreTheirs()
    {
        var game = Started(new AtThem(P0), new AtThem(P1));
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var spell = Put(game, Cards.Named("Dire-Strain Rampage"), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Island"), 1);
        ClearLibrary(game, P1);
        var basics = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), 1, Zone.Library)).ToList();
        Settle(game);

        CastIt(game, spell);

        Assert.Equal(Zone.Graveyard, game.State.Object(land).Zone);
        Assert.All(basics, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
        Assert.All(basics, x => Assert.Equal(P1, game.State.Object(x).Controller));
    }

    [Fact]
    public void DireStrainRampageOnANonlandFetchesOne()
    {
        var game = Started(new AtThem(P0), new AtThem(P1));
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var spell = Put(game, Cards.Named("Dire-Strain Rampage"), 0, Zone.Hand);
        var relic = Put(game, new CardDefinition("Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 1);
        ClearLibrary(game, P1);
        var basics = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Island"), 1, Zone.Library)).ToList();
        Settle(game);

        CastIt(game, spell);

        Assert.Equal(Zone.Graveyard, game.State.Object(relic).Zone);
        Assert.Single(basics, x => game.State.Object(x).Zone == Zone.Battlefield);
        Assert.Equal(Zone.Graveyard, game.State.Object(spell).Zone);
    }

    [Fact]
    public void GateToTheAetherPutsItUnderTheUpkeepPlayersControl()
    {
        var game = Started(new AtThem(P0), new AtThem(P1));
        Put(game, Cards.Named("Gate to the Aether"), 0);
        ClearLibrary(game, P1);
        var top = Put(game, Creature("Top", "{G}", 1, 1), 1, Zone.Library);
        Settle(game);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(top).Zone);
        Assert.Equal(P1, game.State.Object(top).Controller);
    }
}

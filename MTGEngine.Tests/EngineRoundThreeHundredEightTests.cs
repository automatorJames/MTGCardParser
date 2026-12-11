using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eight (override batch 197):
/// No Witnesses; Game Preserve; Petra Sphinx; Volo, Guide to Monsters;
/// Coalition Honor Guard; and Standard Bearer.
/// </summary>
public sealed class EngineRoundThreeHundredEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one when pickOne is not null => new DecisionResponse(pickOne(one)),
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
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

    [Fact]
    public void NoWitnessesInvestigatesForPlayerWithMostCreaturesThenDestroysAll()
    {
        var game = Started();
        var c0 = Put(game, Creature("P0 Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var c1a = Put(game, Creature("P1 Elf A", "{G}", 1, 1, "Elf"), 1);
        var c1b = Put(game, Creature("P1 Elf B", "{G}", 1, 1, "Elf"), 1);

        var nw = Put(game, Cards.Named("No Witnesses"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 4));
        game.Take(new CastSpell(nw), P0);
        Settle(game);

        // P1 controlled the most creatures (2 vs 1), so P1 investigated (got a Clue), not P0.
        Assert.Contains(game.State.Battlefield, o => o.Controller == P1 && o.Card.Subtypes.Contains("Clue"));
        Assert.DoesNotContain(game.State.Battlefield, o => o.Controller == P0 && o.Card.Subtypes.Contains("Clue"));
        Assert.Equal(Zone.Graveyard, game.State.Object(c0).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(c1a).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(c1b).Zone);
    }

    [Fact]
    public void GamePreservePutsBothTopCreaturesOntoBattlefieldAtUpkeep()
    {
        var game = Started();
        Put(game, Cards.Named("Game Preserve"), 0);
        var top0 = Put(game, Creature("Top Bear 0", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var top1 = Put(game, Creature("Top Bear 1", "{1}{G}", 2, 2, "Bear"), 1, Zone.Library);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(top0).Zone);
        Assert.Equal(P0, game.State.Object(top0).Controller);
        Assert.Equal(Zone.Battlefield, game.State.Object(top1).Zone);
        Assert.Equal(P1, game.State.Object(top1).Controller);
    }

    [Fact]
    public void PetraSphinxPutsMatchingNamedCardIntoHand()
    {
        var game = Started(new EagerAgent(
            pickTargets: t => [TargetRef.Of(P0)],
            pickOne: one => one.Options.IndexOf("Forest") is >= 0 and var i ? i : 0));
        var sphinx = Put(game, Cards.Named("Petra Sphinx"), 0);
        var topForest = game.State.Player(P0).Library[0];

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == sphinx);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(topForest).Zone);
    }

    [Fact]
    public void VoloCopiesCreatureSpellWithUniqueCreatureType()
    {
        var game = Started();
        Put(game, Cards.Named("Volo, Guide to Monsters"), 0);
        var bear = Put(game, Creature("Grizzly Bears", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));

        game.Take(new CastSpell(bear), P0);
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(o => o.Controller == P0 && o.Card.Subtypes.Contains("Bear")));
    }

    [Fact]
    public void CoalitionHonorGuardForcesOpponentSpellToTargetFlagbearer()
    {
        ObjectId dragon = default;
        var p1Agent = new EagerAgent(pickTargets: t => t.Candidates.Contains(TargetRef.Of(dragon)) ? [TargetRef.Of(dragon)] : t.Candidates.Take(1));
        var game = Started(second: p1Agent);
        var guard = Put(game, Cards.Named("Coalition Honor Guard"), 0);
        dragon = Put(game, Creature("Big Dragon", "{4}{R}{R}", 5, 5, "Dragon"), 0);

        var murder = Put(game, new CardDefinition(
            "Test Murder", ManaCost.Parse("{B}"), [], ["Instant"], [], null, null, null,
            [new SpellAbility(new Destroy(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]))))],
            [], [Color.Black]), 1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Black, 1));
        game.Take(new CastSpell(murder), P1);
        Settle(game);

        // Flagbearer forced P1 to target Coalition Honor Guard instead of Big Dragon.
        Assert.Equal(Zone.Graveyard, game.State.Object(guard).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(dragon).Zone);
    }

    [Fact]
    public void StandardBearerForcesOpponentAbilityToTargetFlagbearer()
    {
        ObjectId dragon = default;
        var p1Agent = new EagerAgent(pickTargets: t => t.Candidates.Contains(TargetRef.Of(dragon)) ? [TargetRef.Of(dragon)] : t.Candidates.Take(1));
        var game = Started(second: p1Agent);
        var bearer = Put(game, Cards.Named("Standard Bearer"), 0);
        dragon = Put(game, Creature("Big Dragon", "{4}{R}{R}", 5, 5, "Dragon"), 0);

        var assassin = Put(game, new CardDefinition(
            "Test Assassin", ManaCost.Parse("{2}"), [], ["Creature"], ["Assassin"], 1, 1, null,
            [new ActivatedAbility([new PayMana(["{1}"])], new Destroy(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]))))],
            [], []), 1);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Black, 1));
        var act = game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == assassin);
        game.Take(act, P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bearer).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(dragon).Zone);
    }
}

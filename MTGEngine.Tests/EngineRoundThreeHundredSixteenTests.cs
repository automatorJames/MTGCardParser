using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixteen (override batch 205):
/// Rally the Horde; Tainted Pact; Parker Luck; Spikeshell Harrier;
/// Stromgald Spy; and Truth or Tale.
/// </summary>
public sealed class EngineRoundThreeHundredSixteenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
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

    [Fact]
    public void RallyTheHordeExilesUntilLandAndCreatesWarriorTokens()
    {
        var game = Started();
        // Put 4 nonlands on top of the Forest library: first batch of 3 is all nonland (repeats),
        // second batch of 3 has 1 nonland + 2 Forests (last exiled is Forest -> stops).
        var c4 = Put(game, Creature("Scout D", "{R}", 1, 1, "Warrior"), 0, Zone.Library);
        var c3 = Put(game, Creature("Scout C", "{R}", 1, 1, "Warrior"), 0, Zone.Library);
        var c2 = Put(game, Creature("Scout B", "{R}", 1, 1, "Warrior"), 0, Zone.Library);
        var c1 = Put(game, Creature("Scout A", "{R}", 1, 1, "Warrior"), 0, Zone.Library);
        var rally = Put(game, Cards.Named("Rally the Horde"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 6));

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == rally);
        game.Take(cast, P0);
        Settle(game);

        Assert.All(new[] { c1, c2, c3, c4 }, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
        var warriors = game.State.Battlefield.Where(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Warrior")).ToList();
        Assert.Equal(4, warriors.Count);
    }

    [Fact]
    public void TaintedPactExilesUntilCardPutIntoHandOrDuplicateFound()
    {
        int asks = 0;
        var game = Started(first: new EagerAgent(yesNo: _ => ++asks >= 2));
        var second = Put(game, Creature("Beta", "{1}{B}", 2, 2, "Zombie"), 0, Zone.Library);
        var first = Put(game, Creature("Alpha", "{B}", 1, 1, "Zombie"), 0, Zone.Library);
        var pact = Put(game, Cards.Named("Tainted Pact"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == pact);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(first).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(second).Zone);
    }

    [Fact]
    public void ParkerLuckRevealsTopCardsCausesCrossManaValueLifeLossAndPutsIntoHand()
    {
        int pickIdx = 0;
        var game = Started(first: new EagerAgent(pickTargets: t =>
        {
            var chosen = pickIdx++ == 0 ? TargetRef.Of(P0) : TargetRef.Of(P1);
            return [chosen];
        }));
        Put(game, Cards.Named("Parker Luck"), 0);
        var p0Top = Put(game, Creature("Four Drop", "{3}{B}", 4, 4, "Demon"), 0, Zone.Library);
        var p1Top = Put(game, Creature("Two Drop", "{1}{W}", 2, 2, "Knight"), 1, Zone.Library);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(16, game.State.Player(P1).Life);
        Assert.Equal(Zone.Hand, game.State.Object(p0Top).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(p1Top).Zone);
    }

    [Fact]
    public void SpikeshellHarrierBouncesOpponentCreatureAndReducesHighestSpeed()
    {
        var game = Started();
        game.Emit(new SpeedChanged(P0, 1, game.State.Turn));
        game.Emit(new SpeedChanged(P1, 3, game.State.Turn));
        var target = Put(game, Creature("Racer", "{1}{R}", 2, 2, "Pilot"), 1);
        var harrier = Put(game, Cards.Named("Spikeshell Harrier"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 5));

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == harrier);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(target).Zone);
        Assert.Equal(2, game.State.Player(P1).Speed);
    }

    [Fact]
    public void StromgaldSpyDealsNoCombatDamageWhenUnblockedAndTriggered()
    {
        var game = Started();
        var spy = Put(game, Cards.Named("Stromgald Spy"), 0);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [spy]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, []));
        Settle(game);

        Assert.True(Characteristics.Of(game.State, game.State.Object(spy)).Cant("AssignCombatDamage"));
    }

    [Fact]
    public void TruthOrTalePutsOneCardIntoHandAndRestOnBottomOfLibrary()
    {
        var game = Started();
        var cards = Enumerable.Range(1, 5)
            .Select(i => Put(game, Creature($"Clue {i}", "{U}", 1, 1, "Illusion"), 0, Zone.Library))
            .ToList();
        var spell = Put(game, Cards.Named("Truth or Tale"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == spell);
        game.Take(cast, P0);
        Settle(game);

        Assert.Single(cards, id => game.State.Object(id).Zone == Zone.Hand);
        Assert.Equal(4, cards.Count(id => game.State.Object(id).Zone == Zone.Library));
    }
}

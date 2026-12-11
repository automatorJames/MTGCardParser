using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eleven (override batch 200):
/// Eureka; Spry and Mighty; Heirloom Epic; Storage Matrix;
/// Noxious Vapors; and Stronghold Gambit.
/// </summary>
public sealed class EngineRoundThreeHundredElevenTests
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
    public void EurekaRepeatsUntilNoOnePutsAPermanentCardOntoBattlefield()
    {
        var game = Started(first: new EagerAgent(true), second: new EagerAgent(true));
        // Clear starting hands so only our test permanents are in hand.
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);

        var p0a = Put(game, Creature("P0 Bear A", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var p0b = Put(game, Creature("P0 Bear B", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var p1a = Put(game, Creature("P1 Soldier", "{1}{W}", 2, 2, "Soldier"), 1, Zone.Hand);

        var eureka = Put(game, Cards.Named("Eureka"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Take(new CastSpell(eureka), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(p0a).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(p0b).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(p1a).Zone);
    }

    [Fact]
    public void SpryAndMightyDrawsAndPumpsByPowerDifferenceOfTwoChosenCreatures()
    {
        var game = Started();
        var small = Put(game, Creature("Small Elf", "{G}", 1, 1, "Elf"), 0);
        var big = Put(game, Creature("Big Beast", "{3}{G}", 4, 4, "Beast"), 0);

        var spry = Put(game, Cards.Named("Spry and Mighty"), 0, Zone.Hand);
        var handBefore = game.State.InZone(Zone.Hand, P0).Count();
        game.Emit(new ManaAdded(P0, Color.Green, 5));
        game.Take(new CastSpell(spry), P0);
        Settle(game);

        // Power difference is |4 - 1| = 3: P0 spent 1 card (Spry) and drew 3 -> net +2.
        Assert.Equal(handBefore + 2, game.State.InZone(Zone.Hand, P0).Count());
        var smallTraits = Characteristics.Of(game.State, game.State.Object(small));
        var bigTraits = Characteristics.Of(game.State, game.State.Object(big));
        Assert.Equal(4, smallTraits.Power);
        Assert.Equal(7, bigTraits.Power);
        Assert.True(smallTraits.HasKeyword("Trample"));
        Assert.True(bigTraits.HasKeyword("Trample"));
    }

    [Fact]
    public void HeirloomEpicAllowsConvokeToPayActivationCost()
    {
        var game = Started();
        var epic = Put(game, Cards.Named("Heirloom Epic"), 0);
        var c1 = Put(game, Creature("Elf 1", "{G}", 1, 1, "Elf"), 0);
        var c2 = Put(game, Creature("Elf 2", "{G}", 1, 1, "Elf"), 0);
        var c3 = Put(game, Creature("Elf 3", "{G}", 1, 1, "Elf"), 0);
        var c4 = Put(game, Creature("Elf 4", "{G}", 1, 1, "Elf"), 0);

        // With 0 mana in pool and no lands, P0 can activate Heirloom Epic by tapping 4 creatures (convoke).
        var handBefore = game.State.InZone(Zone.Hand, P0).Count();
        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == epic);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(handBefore + 1, game.State.InZone(Zone.Hand, P0).Count());
        Assert.All(new[] { epic, c1, c2, c3, c4 }, id => Assert.True(game.State.Object(id).Tapped));
    }

    [Fact]
    public void StorageMatrixLimitsUntapToChosenPermanentTypeWhenUntapped()
    {
        // P0 picks index 1 ("Creature") during untap step.
        var game = Started(first: new EagerAgent(pickOne: _ => 1));
        Put(game, Cards.Named("Storage Matrix"), 1);

        var land = Put(game, Cards.Basic("Forest"), 0);
        var artCard = new CardDefinition("Test Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []);
        var artifact = Put(game, artCard, 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        game.Emit(new Tapped(land));
        game.Emit(new Tapped(artifact));
        game.Emit(new Tapped(bear));

        game.PlayTurn(P0);

        // Only Creature untapped; Land and Artifact remained tapped.
        Assert.False(game.State.Object(bear).Tapped);
        Assert.True(game.State.Object(land).Tapped);
        Assert.True(game.State.Object(artifact).Tapped);
    }

    [Fact]
    public void NoxiousVaporsKeepsOneCardOfEachColorAndDiscardsOtherNonlands()
    {
        var game = Started();
        foreach (var card in game.State.InZone(Zone.Hand, P0).ToList())
            game.MoveToZone(card.Id, Zone.Library, P0);

        var r1 = Put(game, Creature("Red A", "{R}", 1, 1, "Goblin"), 0, Zone.Hand);
        var r2 = Put(game, Creature("Red B", "{1}{R}", 2, 1, "Goblin"), 0, Zone.Hand);
        var u1 = Put(game, Creature("Blue A", "{U}", 1, 1, "Merfolk"), 0, Zone.Hand);
        var c1 = Put(game, new CardDefinition("Colorless Relic", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Hand);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        var vapors = Put(game, Cards.Named("Noxious Vapors"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        game.Take(new CastSpell(vapors), P0);
        Settle(game);

        // Kept 1 Red card, the 1 Blue card, and the Land; discarded the other Red card and the Colorless artifact.
        Assert.Equal(1, new[] { r1, r2 }.Count(id => game.State.Object(id).Zone == Zone.Hand));
        Assert.Equal(1, new[] { r1, r2 }.Count(id => game.State.Object(id).Zone == Zone.Graveyard));
        Assert.Equal(Zone.Hand, game.State.Object(u1).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(land).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(c1).Zone);
    }

    [Fact]
    public void StrongholdGambitPutsLowestManaValueRevealedCreatureOntoBattlefield()
    {
        var game = Started(first: new EagerAgent(true), second: new EagerAgent(true));
        foreach (var card in game.State.InZone(Zone.Hand, P0).Concat(game.State.InZone(Zone.Hand, P1)).ToList())
            game.MoveToZone(card.Id, Zone.Library, card.Owner);

        var dragon = Put(game, Creature("Big Dragon", "{4}{R}", 5, 5, "Dragon"), 0, Zone.Hand);
        var bear = Put(game, Creature("Small Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Hand);

        var gambit = Put(game, Cards.Named("Stronghold Gambit"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Take(new CastSpell(gambit), P0);
        Settle(game);

        // Bear (MV 2) is lower than Dragon (MV 5): Bear enters battlefield under P1's control; Dragon stays in P0's hand.
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P1, game.State.Object(bear).Controller);
        Assert.Equal(Zone.Hand, game.State.Object(dragon).Zone);
    }
}

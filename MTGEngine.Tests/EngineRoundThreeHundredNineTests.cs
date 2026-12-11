using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and nine (override batch 198):
/// Carpet of Flowers; Furious Rise; Consuming Tide; Signal the Clans;
/// Oblivious Bookworm; and Gogo, Master of Mimicry.
/// </summary>
public sealed class EngineRoundThreeHundredNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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
    public void CarpetOfFlowersAddsManaInFirstMainPhaseOnlyOncePerTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Carpet of Flowers"), 0);
        Put(game, Cards.Basic("Island"), 1);
        Put(game, Cards.Basic("Island"), 1);

        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);

        Assert.Equal(2, game.State.Player(P0).Pool.Total);

        // Second main phase in the same turn: already added mana with Carpet of Flowers this turn, so pool stays at 2.
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);

        Assert.Equal(2, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void FuriousRiseExilesTopCardAndRevokesPermissionWhenAnotherExiled()
    {
        var game = Started();
        Put(game, Cards.Named("Furious Rise"), 0);
        Put(game, Creature("Big Beast", "{3}{G}", 4, 4, "Beast"), 0);
        var cardA = Put(game, Creature("Exiled First", "{G}", 1, 1, "Elf"), 0, Zone.Library);
        var cardB = Put(game, Creature("Exiled Second", "{G}", 2, 2, "Bear"), 0, Zone.Library);

        // First end step exiles top card (cardB) and grants play permission.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(cardB).Zone);
        Assert.Contains(game.State.Permissions, p => p.Card == cardB && p.Player == P0);

        // Next end step exiles cardA, revoking cardB's permission and granting permission for cardA.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(cardA).Zone);
        Assert.DoesNotContain(game.State.Permissions, p => p.Card == cardB);
        Assert.Contains(game.State.Permissions, p => p.Card == cardA && p.Player == P0);
    }

    [Fact]
    public void ConsumingTideBouncesUnchosenNonlandsAndDrawsForLargerOpponentHand()
    {
        var game = Started(
            first: new EagerAgent(pickTargets: t => t.Candidates.Take(1)),
            second: new EagerAgent(pickTargets: t => t.Candidates.Take(1)));
        var p0a = Put(game, Creature("P0 A", "{1}{U}", 2, 2, "Merfolk"), 0);
        var p0b = Put(game, Creature("P0 B", "{1}{U}", 2, 2, "Merfolk"), 0);
        var p0Land = Put(game, Cards.Basic("Island"), 0);
        var p1a = Put(game, Creature("P1 A", "{1}{W}", 2, 2, "Soldier"), 1);
        var p1b = Put(game, Creature("P1 B", "{1}{W}", 2, 2, "Soldier"), 1);

        // Give P1 extra cards in hand so P1 has more cards than P0 after Consuming Tide is cast.
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);

        var tide = Put(game, Cards.Named("Consuming Tide"), 0, Zone.Hand);
        var handBefore = game.State.InZone(Zone.Hand, P0).Count();
        game.Emit(new ManaAdded(P0, Color.Blue, 4));
        game.Take(new CastSpell(tide), P0);
        Settle(game);

        // Each player kept 1 nonland permanent; the other 2 bounced to owners' hands; land stayed.
        Assert.Equal(Zone.Battlefield, game.State.Object(p0Land).Zone);
        Assert.Equal(1, new[] { p0a, p0b }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
        Assert.Equal(1, new[] { p0a, p0b }.Count(id => game.State.Object(id).Zone == Zone.Hand));
        Assert.Equal(1, new[] { p1a, p1b }.Count(id => game.State.Object(id).Zone == Zone.Battlefield));
        Assert.Equal(1, new[] { p1a, p1b }.Count(id => game.State.Object(id).Zone == Zone.Hand));
        // P0 spent 1 card (Tide), got 1 bounced creature back, and drew 1 card for P1 having a larger hand -> net +1.
        Assert.Equal(handBefore + 1, game.State.InZone(Zone.Hand, P0).Count());
    }

    [Fact]
    public void SignalTheClansPutsOneOfThreeDistinctCreaturesIntoHand()
    {
        var game = Started(first: new EagerAgent(pickTargets: t => t.Candidates.Take(3)));
        var bear = Put(game, Creature("Alpha Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var wolf = Put(game, Creature("Beta Wolf", "{1}{G}", 2, 2, "Wolf"), 0, Zone.Library);
        var elf = Put(game, Creature("Gamma Elf", "{G}", 1, 1, "Elf"), 0, Zone.Library);

        var signal = Put(game, Cards.Named("Signal the Clans"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(new CastSpell(signal), P0);
        Settle(game);

        var trio = new[] { bear, wolf, elf };
        Assert.Equal(1, trio.Count(id => game.State.Object(id).Zone == Zone.Hand));
        Assert.Equal(2, trio.Count(id => game.State.Object(id).Zone == Zone.Library));
    }

    [Fact]
    public void ObliviousBookwormSkipsDiscardWhenFaceDownPermanentEnteredThisTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Oblivious Bookworm"), 0);

        // No face-down permanent entered this turn: draw 1, then discard 1 (net 0).
        var handBefore = game.State.InZone(Zone.Hand, P0).Count();
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(handBefore, game.State.InZone(Zone.Hand, P0).Count());

        // Now a permanent enters face down under P0's control this turn: draw 1, skip discard (net +1).
        var morphId = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(morphId, Creature("Hidden Morph", "{2}", 2, 2, "Construct"), P0, P0, Zone.Hand)));
        game.MoveToZone(morphId, Zone.Battlefield, P0);
        game.Emit(new TurnedFace(morphId, FaceDown: true));

        var handBeforeFaceDown = game.State.InZone(Zone.Hand, P0).Count();
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(handBeforeFaceDown + 1, game.State.InZone(Zone.Hand, P0).Count());
    }

    [Fact]
    public void GogoMasterOfMimicryCopiesControlledAbilityXTimesAndEnforcesXAtLeastOne()
    {
        var game = Started(first: new EagerAgent(pickNumber: n => Math.Min(2, n.Max)));
        var gogo = Put(game, Cards.Named("Gogo, Master of Mimicry"), 0);
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), 0);

        // Activate Prodigal Sorcerer targeting P1 (puts activated ability on the stack).
        var pingAction = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == pinger);
        game.Take(pingAction, P0);
        Assert.Single(game.State.Stack);

        // With 0 mana, Gogo cannot activate because X can't be 0.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == gogo);

        // With 4 mana (X = 2), Gogo activates and copies the ping ability twice -> 3 total damage to P1.
        game.Emit(new ManaAdded(P0, Color.Blue, 4));
        var gogoAction = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == gogo);
        game.Take(gogoAction, P0);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }
}

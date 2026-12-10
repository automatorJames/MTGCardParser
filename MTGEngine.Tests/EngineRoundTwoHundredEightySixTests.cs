using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-six: pure engine-tail mechanisms (no override batch) —
/// <c>PayLife</c> per-creature combat taxes (Heat Wave),
/// <c>DealsCombatDamageToOneOfYourOpponents</c> + immediate free <c>MayPlayFrom</c> for lands and spells (Gix, Yawgmoth Praetor),
/// and <c>MayPlayFrom</c> casting a card from graveyard as its Adventure until end of next turn (Mosswood Dreadknight // Dread Whispers).
/// </summary>
public sealed class EngineRoundTwoHundredEightySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    sealed class CombatAgent(bool yes, Func<GameState, ChooseAttackers, DecisionResponse> attack = null, Func<GameState, ChooseBlockers, DecisionResponse> block = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers atk when attack is not null => attack(state, atk),
                ChooseBlockers blk when block is not null => block(state, blk),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Heat Wave: PayLife per-creature block tax ----

    [Fact]
    public void HeatWaveChargesOneLifePerNonblueBlockerOrStopsTheBlock()
    {
        ObjectId attacker = default;
        ObjectId blocker = default;

        // Case 1: Defender pays 1 life to block the 2/2 with a nonblue 2/2 -> block succeeds (both die), defender at 19 life.
        var g1 = Started(
            new CombatAgent(true, attack: (_, _) => new DecisionResponse(Objects: [attacker])),
            new CombatAgent(true, block: (_, _) => new DecisionResponse(Blocks: [(blocker, attacker)])));
        Put(g1, Cards.Named("Heat Wave"), 0);
        Put(g1, Cards.Basic("Mountain"), 0);
        attacker = Put(g1, Cards.Vanilla("Attacker", "{1}{R}", 2, 2), 0);
        blocker = Put(g1, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        g1.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, g1.State.Object(blocker).Zone);
        Assert.Equal(19, g1.State.Player(P1).Life);

        // Case 2: Defender declines to pay 1 life -> block is cancelled, attacker deals 2 combat damage, defender at 18 life.
        var g2 = Started(
            new CombatAgent(true, attack: (_, _) => new DecisionResponse(Objects: [attacker])),
            new CombatAgent(false, block: (_, _) => new DecisionResponse(Blocks: [(blocker, attacker)])));
        Put(g2, Cards.Named("Heat Wave"), 0);
        Put(g2, Cards.Basic("Mountain"), 0);
        attacker = Put(g2, Cards.Vanilla("Attacker", "{1}{R}", 2, 2), 0);
        blocker = Put(g2, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        g2.PlayTurn(P0);

        Assert.Equal(Zone.Battlefield, g2.State.Object(blocker).Zone);
        Assert.Equal(18, g2.State.Player(P1).Life);
    }

    // ---- 2. Gix, Yawgmoth Praetor: combat damage trigger + free MayPlayFrom ----

    [Fact]
    public void GixTriggersOnCombatDamageToOpponentAndCastsExiledCardsFree()
    {
        var game = Started(new EagerAgent(true), new EagerAgent(false));
        Flush(game);
        var gix = Put(game, Cards.Named("Gix, Yawgmoth Praetor"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;

        // Deal combat damage from Gix to P1 -> trigger lets P0 pay 1 life and draw a card.
        game.DealDamage(gix, TargetRef.Of(P1), 3, combat: true);
        Settle(game);

        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);

        // Put a Lightning Bolt on top of P1's library, put a card in P0's hand to discard for X=1, and activate Gix!
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Library);
        Put(game, Cards.Basic("Swamp"), 0, Zone.Hand);
        var p1LifeBefore = game.State.Player(P1).Life;

        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == gix);
        game.Take(activate, P0);
        Settle(game);

        // Lightning Bolt was exiled from P1's library and cast free targeting P1!
        Assert.Equal(p1LifeBefore - 3, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    // ---- 3. Mosswood Dreadknight // Dread Whispers: cast from graveyard as an Adventure ----

    [Fact]
    public void MosswoodDreadknightCanBeCastFromGraveyardAsAdventureUntilEndOfNextTurn()
    {
        var game = Started();
        Flush(game);
        var knight = Put(game, Cards.Named("Mosswood Dreadknight // Dread Whispers"), 0);
        var handBefore = game.State.Player(P0).Hand.Count;

        // Mosswood Dreadknight dies -> triggers graveyard Adventure permission until end of next turn.
        game.MoveToZone(knight, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(knight).Zone);

        // Cast it from graveyard as Dread Whispers (back face Adventure): draws a card, loses 1 life, exiles on an adventure!
        var castAdv = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == knight && x.Alternative == Game.BackFaceCast);
        Assert.NotNull(castAdv);
        game.Take(castAdv, P0);
        Settle(game);

        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Exile, game.State.Object(knight).Zone);
        Assert.NotNull(game.State.Object(knight).Chosen(Game.OnAnAdventure));
    }
}

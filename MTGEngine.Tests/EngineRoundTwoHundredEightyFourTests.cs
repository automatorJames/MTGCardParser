using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-four: pure engine-tail mechanisms (no override batch) —
/// <c>UnlessPaid.HasYouAct</c> for opponent-offered draws (Research // Development),
/// Tomb of Annihilation dungeon + <c>CompletedTombOfAnnihilation</c> (Acererak the Archlich),
/// <c>ThisGame</c> cast history + <c>SeventhFromTheTop</c> library placement (Approach of the Second Sun),
/// and <c>CantPlay.Activate</c> on a countered permanent's activated abilities (Trickbind).
/// </summary>
public sealed class EngineRoundTwoHundredEightyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, int choice = 0) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne asked => new DecisionResponse(Math.Clamp(choice, 0, Math.Max(0, asked.Options.Count - 1))),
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

    // ---- 1. Research // Development: UnlessPaid with opponent having you draw ----

    [Fact]
    public void DevelopmentMakesThreeElementalsWhenOpponentDeclinesAndDrawsThreeWhenOpponentAccepts()
    {
        // Opponent declines: 3 Elemental tokens.
        var game1 = Started(new EagerAgent(true), new EagerAgent(false));
        Flush(game1);
        var dev1 = Put(game1, Cards.Named("Research // Development"), 0, Zone.Hand);
        var handBefore1 = game1.State.Player(P0).Hand.Count - 1;
        game1.Take(game1.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dev1 && x.Alternative != -1), P0);
        Settle(game1);

        Assert.Equal(3, game1.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Elemental")));
        Assert.Equal(handBefore1, game1.State.Player(P0).Hand.Count);

        // Opponent accepts: 0 tokens, P0 draws 3 cards.
        var game2 = Started(new EagerAgent(true), new EagerAgent(true));
        Flush(game2);
        var dev2 = Put(game2, Cards.Named("Research // Development"), 0, Zone.Hand);
        var handBefore2 = game2.State.Player(P0).Hand.Count - 1;
        game2.Take(game2.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dev2 && x.Alternative != -1), P0);
        Settle(game2);

        Assert.Equal(0, game2.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && x.Card.Subtypes.Contains("Elemental")));
        Assert.Equal(handBefore2 + 3, game2.State.Player(P0).Hand.Count);
    }

    // ---- 2. Acererak the Archlich: Tomb of Annihilation + CompletedTombOfAnnihilation ----

    [Fact]
    public void AcererakBouncesAndVenturesUntilTombOfAnnihilationIsCompleted()
    {
        // Choose index 1 ("Tomb of Annihilation", and Oubliette branch: 3 rooms total -> Trapped Entrance -> Oubliette -> Cradle).
        var game = Started(new EagerAgent(yes: false, choice: 1), new EagerAgent(yes: false));
        Flush(game);
        var acererak = Put(game, Cards.Named("Acererak the Archlich"), 0, Zone.Hand);

        // 1st cast: enters Trapped Entrance (room 1) and bounces to hand.
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == acererak), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(acererak).Zone);
        Assert.Equal(Game.TombOfAnnihilation, game.State.Player(P0).Dungeon);
        Assert.Equal(1, game.State.Player(P0).DungeonRoom);

        // 2nd cast: enters Oubliette (room 3) and bounces to hand (discard the spare Swamp, not Acererak).
        Flush(game);
        Put(game, Cards.Basic("Swamp"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == acererak), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(acererak).Zone);
        Assert.Equal(3, game.State.Player(P0).DungeonRoom);

        // 3rd cast: enters Cradle of the Death God (room 5), creates The Atropal, completes Tomb of Annihilation, bounces.
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == acererak), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(acererak).Zone);
        Assert.Contains(Game.TombOfAnnihilation, game.State.Player(P0).CompletedDungeonNames ?? []);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "The Atropal");

        // 4th cast: Tomb of Annihilation is now completed, so Acererak stays on the battlefield!
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == acererak), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(acererak).Zone);
    }

    // ---- 3. Approach of the Second Sun: SeventhFromTheTop + ThisGame cast history ----

    [Fact]
    public void ApproachOfTheSecondSunGoesSeventhFromTopFirstAndWinsOnSecondCastFromHand()
    {
        var game = Started();
        Flush(game);
        var approach = Put(game, Cards.Named("Approach of the Second Sun"), 0, Zone.Hand);

        // First cast: goes 7th from top (index 6) and gains 7 life.
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == approach), P0);
        Settle(game);

        Assert.Equal(27, game.State.Player(P0).Life);
        Assert.Equal(Zone.Library, game.State.Object(approach).Zone);
        Assert.Equal(approach, game.State.Player(P0).Library[6]);
        Assert.False(game.State.Over);

        // Draw 7 cards (bringing Approach back to hand) and cast the same card a second time: win the game!
        game.Draw(P0, 7);
        Assert.Equal(Zone.Hand, game.State.Object(approach).Zone);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == approach), P0);
        Settle(game);

        Assert.True(game.State.Over);
        Assert.Equal(P0, game.State.Winner);
    }

    // ---- 4. Trickbind: counters ability and stops that permanent's activated abilities this turn ----

    [Fact]
    public void TrickbindCountersActivatedAbilityAndPreventsFurtherActivationsThisTurn()
    {
        var game = Started();
        Flush(game, 0);
        Flush(game, 1);
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), 1);
        var trickbind = Put(game, Cards.Named("Trickbind"), 0, Zone.Hand);

        // P1 activates Prodigal Sorcerer, then untaps it so it could theoretically activate again.
        var activate = game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == pinger);
        game.Take(activate, P1);
        game.Emit(new Untapped(pinger));

        // P0 casts Trickbind targeting the ability on the stack.
        var castTrickbind = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == trickbind);
        game.Take(castTrickbind, P0);
        Settle(game);

        // Ability was countered (P0 still at 20 life) and P1 cannot activate Prodigal Sorcerer again this turn.
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == pinger);
    }
}

using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty (batch 175): missing replacement shapes —
/// <c>RedirectDamage</c> with <c>Special("X")</c> (Hazduhr the Abbot), <c>WouldHappen.GameOutcome</c> (Exquisite Archangel),
/// <c>WouldHappen.CounterSpell</c> (Guile), <c>WouldHappen.DealDamage</c> (Nefarious Lich, Eye for an Eye),
/// <c>Replacement[ObjectEvent]</c> for entering under an opponent's control (Gather Specimens) and dying with optional
/// payment (Valentin, Dean of the Vein), plus Storm Herald (any-number Aura return with leave-battlefield exile rider).
/// </summary>
public sealed class EngineRoundTwoHundredEightyTests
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
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    sealed class ScriptAgent : IDecisionMaker
    {
        public Func<GameState, ChooseTargets, DecisionResponse> OnTargets { get; set; }
        public int? ChooseX { get; set; }
        public bool Yes { get; set; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when OnTargets is not null => OnTargets(state, targets),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(ChooseX ?? asked.Max, asked.Min, asked.Max)),
                YesNo => new DecisionResponse(Yes: Yes),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 6));
    }

    static CardDefinition Bear(string name = "Bear", int power = 2, int toughness = 2) => Cards.Vanilla(name, "{1}{G}", power, toughness);

    static CardDefinition WhiteBear(string name = "Knight", int power = 2, int toughness = 2) => Cards.Vanilla(name, "{1}{W}", power, toughness);

    // ---- 1. Exquisite Archangel: WouldHappen.GameOutcome ----

    [Fact]
    public void ExquisiteArchangelReplacesLossWithExileAndStartingLifeThenSecondLossEndsGame()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Exquisite Archangel"), 0);

        game.Emit(new LifeChanged(P0, -20, "test"));
        game.CheckStateAndTriggers();

        Assert.False(game.State.Over);
        Assert.Equal(Zone.Exile, game.State.Object(angel).Zone);
        Assert.Equal(20, game.State.Player(P0).Life);

        // With the angel gone, losing again ends the game.
        game.Emit(new LifeChanged(P0, -20, "test"));
        game.CheckStateAndTriggers();

        Assert.True(game.State.Over);
        Assert.True(game.State.Player(P0).Lost);
    }

    // ---- 2. Guile: WouldHappen.CounterSpell ----

    [Fact]
    public void GuileExilesCounteredSpellAndLetsControllerCastItFree()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: true));
        Flush(game, 0);
        Flush(game, 1);
        Put(game, Cards.Named("Guile"), 0);

        // P1 casts a Bear onto the stack on P1's main phase.
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Flush(game, 0);
        Flush(game, 1);
        var bear = Put(game, Bear("Stolen Bear"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bear), P1);

        // P0 casts Counterspell targeting P1's Bear.
        var counter = Put(game, Cards.Named("Counterspell"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == counter), P0);
        Settle(game);

        // Guile exiled the Bear and P0 cast it for free under P0's control.
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    // ---- 3. Hazduhr the Abbot: RedirectDamage with Special("X") ----

    [Fact]
    public void HazduhrRedirectsXDamageFromWhiteCreatureToSelf()
    {
        var p0 = new ScriptAgent
        {
            ChooseX = 2,
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "White Knight").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        var hazduhr = Put(game, Cards.Named("Hazduhr the Abbot"), 0);
        var knight = Put(game, WhiteBear("White Knight", 2, 3), 0);
        var dealer = Put(game, Bear("Dealer", 3, 3), 1);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hazduhr);
        game.Take(act, P0);
        Settle(game);

        game.DealDamage(dealer, TargetRef.Of(knight), 3, combat: false);

        Assert.Equal(2, game.State.Object(hazduhr).Damage);
        Assert.Equal(1, game.State.Object(knight).Damage);
    }

    // ---- 4. Gather Specimens: Replacement[ObjectEvent] EntersTheBattlefield ----

    [Fact]
    public void GatherSpecimensStealsCreaturesEnteringUnderOpponentsControlThisTurn()
    {
        var game = Started();
        Flush(game, 0);
        Flush(game, 1);

        var gather = Put(game, Cards.Named("Gather Specimens"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == gather), P0);
        Settle(game);

        // A creature entering under P1's control this turn enters under P0's control instead.
        var bear = Put(game, Bear("Stolen"), 1, Zone.Hand);
        game.MoveToZone(bear, Zone.Battlefield, P1);
        Assert.Equal(P0, game.State.Object(bear).Controller);

        // A creature token created for P1 also enters under P0's control.
        var tok = game.CreateCopyToken(Bear("Stolen Token"), P1);
        Assert.Equal(P0, game.State.Object(tok).Controller);

        // Next turn, Gather Specimens has expired.
        game.PlayTurn(P1);
        var laterBear = Put(game, Bear("Later"), 1, Zone.Hand);
        game.MoveToZone(laterBear, Zone.Battlefield, P1);
        Assert.Equal(P1, game.State.Object(laterBear).Controller);
    }

    // ---- 5. Valentin, Dean of the Vein: Die replacement with optional payment ----

    [Fact]
    public void ValentinExilesOpponentsNontokenCreatureAndCreatesPestWhenPaid()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game, 0);
        Put(game, Cards.Named("Valentin, Dean of the Vein // Lisette, Dean of the Root"), 0);
        var bear = Put(game, Bear("Victim"), 1);

        game.Destroy(bear);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.IsToken && Characteristics.Of(game.State, x).Subtypes.Contains("Pest"));
    }

    [Fact]
    public void ValentinDoesNotExileOpponentsTokenCreature()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game, 0);
        Put(game, Cards.Named("Valentin, Dean of the Vein // Lisette, Dean of the Root"), 0);
        var token = game.CreateCopyToken(Bear("Token"), P1);

        game.Destroy(token);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Controller == P0 && x.IsToken && Characteristics.Of(game.State, x).Subtypes.Contains("Pest"));
    }

    // ---- 6. Nefarious Lich: WouldHappen.DealDamage exile-or-lose ----

    [Fact]
    public void NefariousLichExilesGraveyardCardsInsteadOfDamageAndLosesWhenShort()
    {
        var game = Started();
        Put(game, Cards.Named("Nefarious Lich"), 0);
        var c1 = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var c2 = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var c3 = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var dealer = Put(game, Bear("Dealer", 2, 2), 1);

        // 2 damage with 3 cards in graveyard: 2 exiled, 0 life lost, still alive.
        game.DealDamage(dealer, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(2, new[] { c1, c2, c3 }.Count(id => game.State.Object(id).Zone == Zone.Exile));
        Assert.False(game.State.Player(P0).Lost);

        // 2 more damage with only 1 card left in graveyard: cannot exile 2, loses the game.
        game.DealDamage(dealer, TargetRef.Of(P0), 2, combat: false);
        Assert.True(game.State.Player(P0).Lost);
    }

    // ---- 7. Eye for an Eye: WouldHappen.DealDamage keep-damage mirror ----

    [Fact]
    public void EyeForAnEyeKeepsDamageToYouAndMirrorsItToSourcesController()
    {
        var p0 = new ScriptAgent
        {
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Attacker").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        var attacker = Put(game, Bear("Attacker", 3, 3), 1);
        var bystander = Put(game, Bear("Bystander", 2, 2), 1);

        var eye = Put(game, Cards.Named("Eye for an Eye"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == eye), P0);
        Settle(game);

        // Damage from non-chosen source is NOT mirrored.
        game.DealDamage(bystander, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);

        // Damage from chosen source hits P0 AND Eye for an Eye deals that much to P1.
        game.DealDamage(attacker, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(15, game.State.Player(P0).Life);
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    // ---- 8. Storm Herald: AnyNumber Aura return with leave-battlefield exile rider ----

    [Fact]
    public void StormHeraldReturnsAuraAttachedAndExilesItIfItWouldLeave()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game);
        var bear = Put(game, Bear("Host"), 0);
        var aura = Put(game, Cards.Named("Holy Strength"), 0, Zone.Graveyard);

        var herald = Put(game, Cards.Named("Storm Herald"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == herald), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(aura).Zone);
        Assert.NotNull(game.State.Object(aura).AttachedTo);

        // If that Aura would leave the battlefield, it is exiled instead of going to the graveyard.
        game.Destroy(aura);
        Assert.Equal(Zone.Exile, game.State.Object(aura).Zone);
    }
}

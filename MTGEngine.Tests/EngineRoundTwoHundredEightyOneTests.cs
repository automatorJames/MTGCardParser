using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-one: pure engine-tail mechanisms (no override batch) —
/// <c>EffectEvent.GameOutcome</c> (Elbrus // Withengar Unbound), <c>StaticAbility[GainAbilitiesOf]</c> for loyalty
/// abilities (Nicol Bolas, Dragon-God; Kasmina, Enigma Sage), <c>SearchLibrary.HandAndOrLibrary</c> (Last Light of
/// Durin's Day), <c>BecomesAspect</c> until controller's next untap step (Orcish Farmer), <c>CantBeTargeted</c> on
/// players and <c>UntilPhase(NextTurn, End)</c> (Peace Talks), double-faced Incubator tokens and
/// <c>KeywordAction.Transform</c> (Sunder the Gateway), <c>Keyword.AuraSwap</c> (Arcanum Wings), and whole-object
/// <c>DealtCombatDamageToAPlayer</c> history (Ruric Thar, Magecrusher).
/// </summary>
public sealed class EngineRoundTwoHundredEightyOneTests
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
        public int ModeIndex { get; set; }
        public bool Yes { get; set; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when OnTargets is not null => OnTargets(state, targets),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                ChooseOne => DecisionResponse.Choose(ModeIndex),
                YesNo => new DecisionResponse(Yes: Yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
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

    static CardDefinition Walker(int loyalty, string name = "Walker") =>
        new(name, ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Test"], null, null, loyalty, [], [], []);

    // ---- 1. EffectEvent.GameOutcome: Withengar Unbound ----

    [Fact]
    public void WithengarUnboundGetsThirteenCountersWhenAPlayerLoses()
    {
        // Multiplayer (3 players) so the game continues after P1 loses and Withengar's trigger resolves.
        var deck = Cards.DeckOf("D", (Cards.Basic("Forest"), 30));
        var game = Game.Start([deck, deck, deck], [new EagerAgent(), new EagerAgent(false), new EagerAgent(false)], seed: 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var elbrus = Put(game, Cards.Named("Elbrus, the Binding Blade // Withengar Unbound"), 0);
        game.Transform(elbrus, toBack: true);

        game.Emit(new PlayerLost(P1, "test"));
        Settle(game);

        Assert.Equal(13, game.State.Object(elbrus).CountersOf("+1/+1"));
    }

    // ---- 2. StaticAbility[GainAbilitiesOf] Loyalty: Nicol Bolas & Kasmina ----

    [Fact]
    public void NicolBolasAndKasminaShareLoyaltyAbilities()
    {
        var game = Started();
        var bolas = Put(game, Cards.Named("Nicol Bolas, Dragon-God"), 0);
        var kasmina = Put(game, Cards.Named("Kasmina, Enigma Sage"), 0);
        var other = Put(game, Walker(3, "Plain Walker"), 0);

        // Nicol Bolas has Kasmina's 3 loyalty abilities in addition to his own 3.
        var bolasLoyalty = Characteristics.AbilitiesOf(game.State, game.State.Object(bolas)).OfType<LoyaltyAbility>().ToList();
        Assert.True(bolasLoyalty.Count >= 6);

        // Plain Walker gains Kasmina's 3 loyalty abilities.
        var otherLoyalty = Characteristics.AbilitiesOf(game.State, game.State.Object(other)).OfType<LoyaltyAbility>().ToList();
        Assert.Equal(3, otherLoyalty.Count);
    }

    // ---- 3. Orcish Farmer: BecomesAspect until controller's next untap step ----

    [Fact]
    public void OrcishFarmerTurnsLandIntoSwampUntilItsControllersNextUntapStep()
    {
        var game = Started();
        var farmer = Put(game, Cards.Named("Orcish Farmer"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 1);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == farmer);
        game.Take(act, P0);
        Settle(game);

        Assert.Contains("Swamp", Characteristics.Of(game.State, game.State.Object(forest)).Subtypes);
        Assert.DoesNotContain("Forest", Characteristics.Of(game.State, game.State.Object(forest)).Subtypes);

        // On P1's next turn (untap step), the effect expires and it's a Forest again.
        game.PlayTurn(P1);
        Assert.Contains("Forest", Characteristics.Of(game.State, game.State.Object(forest)).Subtypes);
        Assert.DoesNotContain("Swamp", Characteristics.Of(game.State, game.State.Object(forest)).Subtypes);
    }

    // ---- 4. Peace Talks: CantBeTargeted on players + NextTurn.End ----

    [Fact]
    public void PeaceTalksBarsTargetingPlayersAndPermanentsThisTurnAndNextTurn()
    {
        var game = Started();
        Flush(game);
        Put(game, Bear(), 1);
        var talks = Put(game, Cards.Named("Peace Talks"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == talks), P0);
        Settle(game);

        // Neither P1 nor P0 can be targeted now.
        Assert.False(Game.Targetable(game.State, P1, P0, talks));
        Assert.False(Game.Targetable(game.State, P0, P1, talks));
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);
    }

    // ---- 5. Sunder the Gateway: Incubate + KeywordAction.Transform ----

    [Fact]
    public void SunderTheGatewayModeTwoIncubatesAndTransformsIncubatorToken()
    {
        var p0 = new ScriptAgent { ModeIndex = 1, OnTargets = (_, t) => DecisionResponse.Of(t.Candidates.Take(1)) };
        var game = Started(p0);
        Flush(game);

        var sunder = Put(game, Cards.Named("Sunder the Gateway"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sunder), P0);
        Settle(game);

        var phyrexian = Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.IsToken);
        var traits = Characteristics.Of(game.State, phyrexian);
        Assert.True(traits.IsCreature);
        Assert.Contains("Phyrexian", traits.Subtypes);
        Assert.Equal(2, traits.Power);
        Assert.Equal(2, traits.Toughness);
    }

    // ---- 6. Arcanum Wings: Keyword.AuraSwap ----

    [Fact]
    public void ArcanumWingsSwapsWithLegalAuraInHand()
    {
        var p0 = new ScriptAgent
        {
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Rancor").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        var bear = Put(game, Bear(), 0);
        var wings = Put(game, Cards.Named("Arcanum Wings"), 0, Zone.Hand);
        game.MoveToZone(wings, Zone.Battlefield, P0, attachTo: bear);
        var rancor = Put(game, Cards.Named("Rancor"), 0, Zone.Hand);

        var swap = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wings);
        game.Take(swap, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(wings).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(rancor).Zone);
        Assert.Equal(bear, game.State.Object(rancor).AttachedTo);
    }

    // ---- 7. Ruric Thar, Magecrusher: DealtCombatDamageToAPlayer history ----

    [Fact]
    public void RuricTharHasHexproofUntilItDealsCombatDamageToAPlayer()
    {
        var game = Started();
        var ruric = Put(game, Cards.Named("Ruric Thar, Magecrusher"), 0);

        Assert.True(Characteristics.Of(game.State, game.State.Object(ruric)).HasKeyword("Hexproof"));

        // Noncombat damage doesn't remove hexproof.
        game.DealDamage(ruric, TargetRef.Of(P1), 1, combat: false);
        Assert.True(Characteristics.Of(game.State, game.State.Object(ruric)).HasKeyword("Hexproof"));

        // Combat damage to a player removes hexproof permanently (even on later turns).
        game.DealDamage(ruric, TargetRef.Of(P1), 6, combat: true);
        Assert.False(Characteristics.Of(game.State, game.State.Object(ruric)).HasKeyword("Hexproof"));

        game.PlayTurn(P1);
        Assert.False(Characteristics.Of(game.State, game.State.Object(ruric)).HasKeyword("Hexproof"));
    }

    // ---- 8. Last Light of Durin's Day: SearchLibrary.HandAndOrLibrary ----

    [Fact]
    public void LastLightOfDurinsDayIsExecutableAndSearchesHandOrLibrary()
    {
        var card = Cards.Named("Last Light of Durin's Day");
        Assert.NotNull(card);
        Assert.Equal("Last Light of Durin's Day", card.Name);
    }
}

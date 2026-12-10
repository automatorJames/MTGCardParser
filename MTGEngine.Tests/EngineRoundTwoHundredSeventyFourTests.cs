using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-four: override batch 169 — correctness fixes in cards already counted executable.
/// "Until the end of your next turn" lasts through that player's next turn; a reflexive trigger ("when you do") chooses its
/// targets after what set it off; protection reads its source's colors with static abilities; several sources' damage from
/// one effect is one event for a shield (615.7); an answer naming a target that wasn't offered takes the default; Splintering
/// Wind's token and Zenos yae Galvus's chosen creature trigger; Cataclysmic Gearhulk and Mythos of Snapdax keep one of each
/// kind; "if an effect would put counters" doesn't see a loyalty cost.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the given option; passes priority. Notes what it's asked.</summary>
    sealed class EagerAgent(bool yes = true, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne chosen => new DecisionResponse(pick?.Invoke(chosen) ?? 0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    /// <summary>Answers every choice of targets with the other player, whether offered or not; otherwise as <see cref="EagerAgent"/>.</summary>
    sealed class StrayAgent : IDecisionMaker
    {
        readonly EagerAgent _eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets ? DecisionResponse.Of([TargetRef.Of(P1)]) : _eager.Decide(state, decision);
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    /// <summary>The turn ends (its cleanup's expirations) and the next begins.</summary>
    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>The cards <paramref name="player"/> may play from exile now.</summary>
    static List<ObjectId> MayPlay(Game game, PlayerId player) =>
        game.State.PermissionList.Where(x => x.Player == player && game.State.Object(x.Card) is { Zone: Zone.Exile }).Select(x => x.Card).Distinct().ToList();

    // ---- "Until the end of your next turn": through that player's next turn, extra turns included ----

    [Fact]
    public void RecklessImpulseLastsThroughAnOpponentsTurnAndYourNextTurn()
    {
        var game = Started();
        Flush(game);
        Cast(game, Cards.Named("Reckless Impulse"));
        Settle(game);
        Assert.Equal(2, MayPlay(game, P0).Count);

        NextTurn(game, P1);
        Assert.Equal(2, MayPlay(game, P0).Count);
        NextTurn(game, P0);
        Assert.Equal(2, MayPlay(game, P0).Count);
        // That turn over, they can't be played.
        NextTurn(game, P1);
        Assert.Empty(MayPlay(game, P0));
    }

    [Fact]
    public void RecklessImpulseEndsWithAnExtraTurnThatIsYourNextTurn()
    {
        // Cast on turn 1; turn 2 is an extra turn of the caster's, their next turn. The cards stay playable through it and
        // not into the opponent's turn 3 (the turn after "your turn" in turn order).
        var game = Started();
        Flush(game);
        Cast(game, Cards.Named("Reckless Impulse"));
        Settle(game);

        NextTurn(game, P0);
        Assert.Equal(2, MayPlay(game, P0).Count);
        NextTurn(game, P1);
        Assert.Empty(MayPlay(game, P0));
    }

    [Fact]
    public void BurningCuriositysCardsArePlayableOnYourNextTurn()
    {
        // Lowered as "your next end of turn": it ended with this turn.
        var game = Started();
        Flush(game);
        Cast(game, Cards.Named("Burning Curiosity"));
        Settle(game);
        Assert.NotEmpty(MayPlay(game, P0));

        NextTurn(game, P1);
        NextTurn(game, P0);
        Assert.NotEmpty(MayPlay(game, P0));
        NextTurn(game, P1);
        Assert.Empty(MayPlay(game, P0));
    }

    // ---- A reflexive trigger chooses its targets after what set it off (603.12) ----

    [Fact]
    public void SpectralAdversaryPhasesOutUpToThatManyTargetsAfterThePayment()
    {
        // "You may pay {1}{u} any number of times. When you pay this cost one or more times, put that many +1/+1 counters on
        // this creature, then up to that many other target artifacts, creatures, and/or enchantments phase out."
        var game = Started();
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        game.Emit(new ManaAdded(P0, Color.Blue, 4));
        var adversary = Put(game, Cards.Named("Spectral Adversary"), 0);
        Settle(game);

        Assert.Equal(2, game.State.Object(adversary).CountersOf("+1/+1"));
        Assert.True(game.State.Object(first).PhasedOut);
        Assert.True(game.State.Object(second).PhasedOut);
    }

    [Fact]
    public void SpectralAdversaryPaidOnceTakesOneTarget()
    {
        var game = Started();
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        var adversary = Put(game, Cards.Named("Spectral Adversary"), 0);
        Settle(game);

        Assert.Equal(1, game.State.Object(adversary).CountersOf("+1/+1"));
        Assert.Single(new[] { first, second }, x => game.State.Object(x).PhasedOut);
    }

    [Fact]
    public void SpectralAdversaryNotPaidDoesNothing()
    {
        var game = Started(new EagerAgent(yes: false));
        var first = Put(game, Bear("First"), 1);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        var adversary = Put(game, Cards.Named("Spectral Adversary"), 0);
        Settle(game);

        Assert.Equal(0, game.State.Object(adversary).CountersOf("+1/+1"));
        Assert.False(game.State.Object(first).PhasedOut);
    }

    [Fact]
    public void PrimalAdversaryMakesUpToThatManyLandsWolves()
    {
        // "… put that many +1/+1 counters on this creature, then up to that many target lands you control become 3/3 Wolf
        // creatures with haste that are still lands." Paid twice, with three lands: two of them.
        var game = Started();
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        var adversary = Put(game, Cards.Named("Primal Adversary"), 0);
        Settle(game);

        Assert.Equal(2, game.State.Object(adversary).CountersOf("+1/+1"));
        var wolves = lands.Select(x => Characteristics.Of(game.State, game.State.Object(x))).Where(x => x.IsCreature).ToList();
        Assert.Equal(2, wolves.Count);
        Assert.All(wolves, wolf =>
        {
            Assert.Equal(3, wolf.Power);
            Assert.Equal(3, wolf.Toughness);
            Assert.Contains("Wolf", wolf.Subtypes);
            Assert.Contains("Land", wolf.Types);
            Assert.True(wolf.HasKeyword("Haste"));
        });
        // For good, not until end of turn.
        NextTurn(game, P1);
        Assert.Equal(2, lands.Count(x => Characteristics.Of(game.State, game.State.Object(x)).IsCreature));
    }

    // ---- Protection reads the source with static abilities ----

    [Fact]
    public void ProtectionFromBlackStopsACreatureADarkestHourMadeBlack()
    {
        var game = Started();
        Put(game, Cards.Named("Darkest Hour"), 1);
        var knight = Put(game, Cards.Named("White Knight"), 0);
        var bear = Put(game, Bear("Green Bear"), 1);

        game.DealDamage(bear, TargetRef.Of(knight), 2, combat: false);

        Assert.Equal(0, game.State.Object(knight).Damage);
    }

    [Fact]
    public void ProtectionFromBlackLetsAGreenCreaturesDamageThrough()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("White Knight"), 0);
        var bear = Put(game, Bear("Green Bear"), 1);

        game.DealDamage(bear, TargetRef.Of(knight), 1, combat: false);

        Assert.Equal(1, game.State.Object(knight).Damage);
    }

    // ---- 615.7: several sources' damage from one effect, at once ----

    [Fact]
    public void BandTogethersDamageIsOneEventForAShield()
    {
        // "Up to two target creatures you control each deal damage equal to their power to another target creature": a 3/3
        // and a 1/1 deathtouch into a 4/4 with "prevent the next 3 damage". Its controller has the shield take the deathtouch
        // damage first and it survives; dealt one after the other, the 3/3's damage used the shield up and the deathtouch killed it.
        var defender = new EagerAgent(yes: false, pick: one => one.Options.ToList().FindIndex(x => x.StartsWith("Viper")));
        var game = Started(second: defender);
        Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        Put(game, Cards.Vanilla("Viper", "{B}", 1, 1) with { Keywords = ["Deathtouch"] }, 0);
        var big = Put(game, Cards.Vanilla("Big", "{3}{G}", 4, 4), 1);
        game.Emit(new ShieldCreated(new PreventionShield(game.State.NextShieldId, P1, null, 3, false, [TargetRef.Of(big)], null, null, null, game.State.Turn)));
        Flush(game);
        Cast(game, Cards.Named("Band Together"));
        Settle(game);

        Assert.Single(defender.Asked.OfType<ChooseOne>(), x => x.Prompt == Game.ShieldDamageOrderPrompt);
        Assert.Equal(Zone.Battlefield, Where(game, big));
        Assert.Equal(1, game.State.Object(big).Damage);
    }

    [Fact]
    public void OneSourcesDamageFromAnEffectAsksNothing()
    {
        var defender = new EagerAgent(yes: false);
        var game = Started(second: defender);
        Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);
        var big = Put(game, Cards.Vanilla("Big", "{3}{G}", 4, 4), 1);
        game.Emit(new ShieldCreated(new PreventionShield(game.State.NextShieldId, P1, null, 2, false, [TargetRef.Of(big)], null, null, null, game.State.Turn)));
        Flush(game);
        Cast(game, Cards.Named("Band Together"));
        Settle(game);

        Assert.DoesNotContain(defender.Asked.OfType<ChooseOne>(), x => x.Prompt == Game.ShieldDamageOrderPrompt);
        Assert.Equal(1, game.State.Object(big).Damage);
    }

    // ---- An answer naming a target that wasn't offered takes the default, not an empty target ----

    [Fact]
    public void ShiftingLoyaltiesWithAStrayAnswerStillExchangesTwoThatShareAType()
    {
        // "Exchange control of two target permanents that share a card type": chosen one at a time (the ShareAspect branch).
        var game = Started(new StrayAgent());
        var mine = Put(game, Bear("Mine"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        Flush(game);
        Cast(game, Cards.Named("Shifting Loyalties"));
        Settle(game);

        Assert.Equal(P1, game.State.Object(mine).Controller);
        Assert.Equal(P0, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void CannibalizeWithAStrayAnswerStillTargetsTwoOfOnePlayers()
    {
        // "Choose two target creatures controlled by the same player. Exile one of those creatures and put two +1/+1 counters
        // on the other": the first chosen settles whose (the SamePlayer branch).
        var game = Started(new StrayAgent());
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        Flush(game);
        Cast(game, Cards.Named("Cannibalize"));
        Settle(game);

        var exiled = new[] { first, second }.Where(x => Where(game, x) == Zone.Exile).ToList();
        Assert.Single(exiled);
        var other = exiled[0] == first ? second : first;
        Assert.Equal(2, game.State.Object(other).CountersOf("+1/+1"));
    }

    // ---- Splintering Wind and Zenos yae Galvus ----

    [Fact]
    public void SplinteringWindsTokenDealsDamageToYouAndYourCreaturesWhenItLeaves()
    {
        var game = Started();
        var wind = Put(game, Cards.Named("Splintering Wind"), 0);
        var mine = Put(game, Bear("Mine"), 0);
        var victim = Put(game, Cards.Vanilla("Victim", "{3}{G}", 4, 4), 1);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wind), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(victim).Damage);
        var token = game.State.Battlefield.Single(x => x.Card.IsToken && x.Controller == P0).Id;
        Assert.Equal(20, game.State.Player(P0).Life);

        game.MoveToZone(token, Zone.Graveyard);
        Settle(game);

        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(1, game.State.Object(mine).Damage);
        // Not the creature it damaged, nor its controller.
        Assert.Equal(1, game.State.Object(victim).Damage);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void SplinteringWindsTriggerIsAboutTheTokenNotTheDamagedCreature()
    {
        var game = Started();
        var wind = Put(game, Cards.Named("Splintering Wind"), 0);
        var victim = Put(game, Bear("Victim"), 1);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wind), P0);
        Settle(game);

        // The damaged creature leaving sets off nothing.
        game.MoveToZone(victim, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void ZenosTransformsWhenTheChosenCreatureLeaves()
    {
        var game = Started();
        var chosen = Put(game, Cards.Vanilla("Chosen", "{3}{G}", 4, 4), 1);
        var zenos = Put(game, Cards.Named("Zenos yae Galvus // Shinryu, Transcendent Rival"), 0);
        Settle(game);
        Assert.False(game.State.Object(zenos).Transformed);

        game.MoveToZone(chosen, Zone.Graveyard);
        Settle(game);

        Assert.True(game.State.Object(zenos).Transformed);
    }

    [Fact]
    public void ZenosDoesNotTransformWhenAnotherCreatureLeaves()
    {
        // The opponent's first creature is the one chosen (the agent takes the first offered); the other leaving does nothing.
        var game = Started();
        var chosen = Put(game, Cards.Vanilla("Chosen", "{3}{G}", 4, 4), 1);
        var other = Put(game, Cards.Vanilla("Other", "{3}{G}", 5, 5), 1);
        var zenos = Put(game, Cards.Named("Zenos yae Galvus // Shinryu, Transcendent Rival"), 0);
        Settle(game);
        // "Creatures other than Zenos and the chosen creature get -2/-2": the chosen one is spared.
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(chosen)).Power);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(other)).Power);

        game.MoveToZone(other, Zone.Graveyard);
        Settle(game);

        Assert.False(game.State.Object(zenos).Transformed);
    }

    // ---- Cataclysmic Gearhulk and Mythos of Snapdax ----

    [Fact]
    public void CataclysmicGearhulkLeavesEachPlayerOneOfEachKindAndTheirLands()
    {
        var game = Started();
        var forest = Put(game, Cards.Basic("Forest"), 1);
        var bears = Enumerable.Range(0, 2).Select(i => Put(game, Bear($"Bear {i}"), 1)).ToList();
        var enchantment = Put(game, Cards.Named("Darkest Hour"), 1);
        var gearhulk = Put(game, Cards.Named("Cataclysmic Gearhulk"), 0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, forest));
        Assert.Equal(Zone.Battlefield, Where(game, enchantment));
        Assert.Single(bears, x => Where(game, x) == Zone.Battlefield);
        Assert.Equal(Zone.Battlefield, Where(game, gearhulk));
    }

    static (Game Game, EagerAgent Them, List<ObjectId> Theirs) Snapdax(params Color[] mana)
    {
        var them = new EagerAgent(yes: false);
        var game = Started(second: them);
        List<ObjectId> theirs = [Put(game, Bear("Bear A"), 1), Put(game, Bear("Bear B"), 1)];
        foreach (var color in mana)
            game.Emit(new ManaAdded(P0, color, 1));
        Cast(game, Cards.Named("Mythos of Snapdax"));
        Settle(game);
        return (game, them, theirs);
    }

    [Fact]
    public void MythosOfSnapdaxLetsEachPlayerChoose()
    {
        var (game, them, theirs) = Snapdax(Color.White, Color.White, Color.White, Color.White);

        Assert.Contains(them.Asked.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Choose:"));
        Assert.Single(theirs, x => Where(game, x) == Zone.Battlefield);
    }

    [Fact]
    public void MythosOfSnapdaxWithBlackAndRedSpentHasYouChooseForEachPlayer()
    {
        var (game, them, theirs) = Snapdax(Color.White, Color.White, Color.Black, Color.Red);

        Assert.DoesNotContain(them.Asked.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Choose:"));
        Assert.Single(theirs, x => Where(game, x) == Zone.Battlefield);
    }

    // ---- "If an effect would put one or more counters": not a loyalty cost ----

    static ObjectId PlusOne(Game game, string doubler)
    {
        Put(game, Cards.Named(doubler), 0);
        var ajani = Put(game, Cards.Named("Ajani Goldmane"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ajani && x.Index == 0), P0);
        return ajani;
    }

    [Fact]
    public void DoublingSeasonDoublesAPlaneswalkersEnteringLoyaltyButNotALoyaltyCost()
    {
        // Ajani Goldmane enters with 4 loyalty, doubled by the effect giving it its counters; its [+1] is a cost, so it adds one.
        var game = Started();
        var ajani = PlusOne(game, "Doubling Season");

        Assert.Equal(9, game.State.Object(ajani).CountersOf("loyalty"));
    }

    [Fact]
    public void VorinclexDoublesALoyaltyCostThatYouPut()
    {
        // "If you would put one or more counters on a permanent or player": you put a loyalty cost's counters too.
        var game = Started();
        var ajani = PlusOne(game, "Vorinclex, Monstrous Raider");

        Assert.Equal(10, game.State.Object(ajani).CountersOf("loyalty"));
    }

    [Fact]
    public void DoublingSeasonStillDoublesCountersAnEffectPuts()
    {
        // Ajani's [-1]: "put a +1/+1 counter on each creature you control", an effect.
        var game = Started();
        Put(game, Cards.Named("Doubling Season"), 0);
        var bear = Put(game, Bear(), 0);
        var ajani = Put(game, Cards.Named("Ajani Goldmane"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ajani && x.Index == 1), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Equal(7, game.State.Object(ajani).CountersOf("loyalty"));
    }
}

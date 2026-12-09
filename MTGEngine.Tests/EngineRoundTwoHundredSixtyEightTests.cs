using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-eight: override batch 163 — replacements on token creation (rule 614.1, 616.1):
/// a substitution chosen once for the event, "the first time you would create one or more tokens each turn", copies of
/// what an aura or equipment is on instead, and tokens an opponent would get created under your control; and excess
/// damage (rule 120.4a): beyond lethal given the damage already marked, any of it beyond the first from a source with
/// deathtouch, beyond a planeswalker's loyalty; the excess dealt to the creature's controller instead, a trigger for one or
/// more creatures dealt it together, and the turn's history of it.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes every target offered, the other player's first; answers yes/no as told (in turn, the last answer repeating),
    /// the given option, the largest number; passes priority. Notes the yes/no questions it's asked.
    /// </summary>
    sealed class EagerAgent(bool[] answers = null, int pick = 0) : IDecisionMaker
    {
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo asked)
            {
                Asked.Add(asked.Prompt);
                var answer = answers is { Length: > 0 } ? answers[Math.Min(Asked.Count - 1, answers.Length - 1)] : true;
                return new DecisionResponse(Yes: answer);
            }
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent([false]), 0);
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

    static ObjectId Cast(Game game, string name)
    {
        Flush(game);
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    /// <summary>A creature with keywords of its own ("trample", "deathtouch").</summary>
    static CardDefinition Beast(string name, int power, int toughness, params string[] keywords) =>
        CardDefinition.From(new CardRules(name, "Creature",
            [new LineRules(0, string.Join(", ", keywords).ToLowerInvariant(), [new KeywordLine([.. keywords.Select(k => new KeywordInstance(k))])], [])],
            new CardInfo("{3}{G}", Power: power.ToString(), Toughness: toughness.ToString())));

    static void NextTurn(Game game, PlayerId whose)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        game.Emit(new StepBegan(Step.Main1, whose));
    }

    static List<GameObject> Tokens(Game game, int player) => game.BattlefieldOf(player).Where(x => x.IsToken).ToList();

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>The damage the log shows dealt to <paramref name="target"/>, event by event.</summary>
    static List<int> DamageTo(Game game, TargetRef target) => game.Log.OfType<DamageDealt>().Where(x => x.Target == target).Select(x => x.Amount).ToList();

    static readonly TokenSpec Soldier = new(["Creature"], ["Soldier"], ["White"], new Fixed(1), new Fixed(1));

    // ---- Excess damage dealt to the controller instead ----

    [Fact]
    public void RamThroughWithTrampleDealsLethalDamageToTheCreatureAndTheExcessToItsController()
    {
        var game = Started();
        var wurm = Put(game, Beast("Wurm", 5, 5, "Trample"), 0);
        var bear = Put(game, Bear(), 1);
        Cast(game, "Ram Through");
        Assert.Equal([2], DamageTo(game, TargetRef.Of(bear)));
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(wurm).Zone);
    }

    [Fact]
    public void RamThroughWithoutTrampleDealsItAllToTheCreature()
    {
        var game = Started();
        Put(game, Beast("Ox", 5, 5), 0);
        var bear = Put(game, Bear(), 1);
        Cast(game, "Ram Through");
        Assert.Equal([5], DamageTo(game, TargetRef.Of(bear)));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void RamThroughWithDeathtouchAndTrampleNeedsDealOnlyOneDamageToTheCreature()
    {
        var game = Started();
        Put(game, Beast("Viper", 5, 5, "Trample", "Deathtouch"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        Cast(game, "Ram Through");
        Assert.Equal([1], DamageTo(game, TargetRef.Of(giant)));
        Assert.Equal(16, Life(game, P1));
        Assert.Equal(Zone.Graveyard, game.State.Object(giant).Zone);
    }

    [Fact]
    public void RamThroughCountsTheDamageAlreadyMarked()
    {
        var game = Started();
        Put(game, Beast("Wurm", 5, 5, "Trample"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        game.DealDamage(null, TargetRef.Of(giant), 3, combat: false);
        Cast(game, "Ram Through");
        Assert.Equal([3, 1], DamageTo(game, TargetRef.Of(giant)));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void RamThroughWithLifelinkGainsOnlyTheDamageDealt()
    {
        var game = Started();
        Put(game, Beast("Wurm", 5, 5, "Trample", "Lifelink"), 0);
        Put(game, Bear(), 1);
        Cast(game, "Ram Through");
        Assert.Equal(25, Life(game, P0));
        Assert.Equal(17, Life(game, P1));
    }

    /// <summary>An already-executable card: Pigment Storm dealt all 5 to the creature and the excess to its controller as well.</summary>
    [Fact]
    public void PigmentStormDealsTheCreatureOnlyWhatIsLethal()
    {
        var game = Started();
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        game.DealDamage(null, TargetRef.Of(giant), 2, combat: false);
        Cast(game, "Pigment Storm");
        Assert.Equal([2, 2], DamageTo(game, TargetRef.Of(giant)));
        Assert.Equal(17, Life(game, P1));
    }

    // ---- How much is excess ----

    /// <summary>An already-executable card: a planeswalker's excess is what's beyond its loyalty, and it was read as none.</summary>
    [Fact]
    public void ViolentEchoesReadsTheExcessBeyondAPlaneswalkersLoyalty()
    {
        var game = Started();
        var liliana = Put(game, Cards.Named("Liliana of the Veil"), 1);
        Assert.Equal(3, game.State.Object(liliana).CountersOf("loyalty"));
        Cast(game, "Violent Echoes");
        var jace = Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.IsPlaneswalker);
        Assert.Equal(3, jace.CountersOf("loyalty"));
    }

    /// <summary>An already-executable card: with deathtouch, all but 1 of a fighter's damage is excess, and none was read.</summary>
    [Fact]
    public void TheLastAgniKaiCountsADeathtouchFightersExcess()
    {
        var game = Started();
        Put(game, Cards.Named("Vampire Nighthawk"), 0);
        Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        var spell = Cast(game, "The Last Agni Kai");
        Assert.Equal(1, game.Log.OfType<ManaAdded>().Where(x => x.Source == spell && x.Color == Color.Red).Sum(x => x.Amount));
    }

    [Fact]
    public void TheLastAgniKaiWithoutDeathtouchHasNoExcessShortOfLethal()
    {
        var game = Started();
        Put(game, Bear("Cub"), 0);
        Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        var spell = Cast(game, "The Last Agni Kai");
        Assert.DoesNotContain(game.Log.OfType<ManaAdded>(), x => x.Source == spell);
    }

    // ---- Magmatic Galleon: one or more creatures dealt excess noncombat damage ----

    [Fact]
    public void MagmaticGalleonMakesATreasureForExcessNoncombatDamage()
    {
        var game = Started();
        Put(game, Cards.Named("Magmatic Galleon"), 0);
        Settle(game);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        game.DealDamage(null, TargetRef.Of(giant), 3, combat: false);
        Settle(game);
        Assert.Empty(Tokens(game, 0));
        // 2 more on 3 marked: 1 beyond lethal.
        game.DealDamage(null, TargetRef.Of(giant), 2, combat: false);
        Settle(game);
        Assert.Single(Tokens(game, 0), x => x.Card.Subtypes.Contains("Treasure"));
    }

    [Fact]
    public void MagmaticGalleonMakesOneTreasureForCreaturesDealtExcessTogether()
    {
        var game = Started();
        Put(game, Cards.Named("Magmatic Galleon"), 0);
        Settle(game);
        var first = Put(game, Bear("Cub"), 1);
        var second = Put(game, Bear("Pup"), 1);
        using (game.DamageEvent())
        {
            game.DealDamage(null, TargetRef.Of(first), 5, combat: false);
            game.DealDamage(null, TargetRef.Of(second), 5, combat: false);
        }
        Settle(game);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void MagmaticGalleonIgnoresExactlyLethalCombatAndOwnCreatures()
    {
        var game = Started();
        Put(game, Cards.Named("Magmatic Galleon"), 0);
        Settle(game);
        var exact = Put(game, Bear("Cub"), 1);
        var fought = Put(game, Bear("Pup"), 1);
        var mine = Put(game, Bear("Kit"), 0);
        game.DealDamage(null, TargetRef.Of(exact), 2, combat: false);
        game.DealDamage(null, TargetRef.Of(fought), 5, combat: true);
        game.DealDamage(null, TargetRef.Of(mine), 5, combat: false);
        Settle(game);
        Assert.Empty(Tokens(game, 0));
    }

    [Fact]
    public void ExcessFromADeathtouchSourceIsAllButOne()
    {
        var game = Started();
        Put(game, Cards.Named("Magmatic Galleon"), 0);
        Settle(game);
        var rats = Put(game, Cards.Named("Typhoid Rats"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 4, 4), 1);
        var other = Put(game, Cards.Vanilla("Ogre", "{4}{R}", 4, 4), 1);
        game.DealDamage(rats, TargetRef.Of(giant), 1, combat: false);
        Settle(game);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal(1, Assert.Single(game.Log.OfType<DamageDealt>(), x => x.Target == TargetRef.Of(giant)).Amount);
        // Any further damage to a creature with deathtouch damage marked on it is beyond lethal.
        var ogre = game.State.Object(other);
        Assert.Equal(0, Game.ExcessDamage(game.State, ogre, 1, deathtouch: true));
        Assert.Equal(1, Game.ExcessDamage(game.State, ogre, 2, deathtouch: true));
        game.Emit(new DamageDealt(rats, TargetRef.Of(other), 1, false, Deathtouch: true));
        Assert.Equal(2, Game.ExcessDamage(game.State, game.State.Object(other), 2, deathtouch: false));
    }

    // ---- Rith: a creature or planeswalker an opponent controlled was dealt excess damage this turn ----

    static Game RithAtEndStep(Action<Game> during)
    {
        var game = Started();
        Put(game, Cards.Named("Rith, Liberated Primeval"), 0);
        during(game);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        return game;
    }

    static int Dragons(Game game) => Tokens(game, 0).Count(x => x.Card.Subtypes.Contains("Dragon"));

    [Fact]
    public void RithMakesADragonAfterAnOpponentsCreatureWasDealtExcessDamage()
    {
        var game = RithAtEndStep(g => g.DealDamage(null, TargetRef.Of(Put(g, Bear(), 1)), 3, combat: true));
        Assert.Equal(1, Dragons(game));
    }

    [Fact]
    public void RithMakesADragonAfterAnOpponentsPlaneswalkerWasDealtMoreThanItsLoyalty()
    {
        Assert.Equal(0, Dragons(RithAtEndStep(g => g.DealDamage(null, TargetRef.Of(Put(g, Cards.Named("Liliana of the Veil"), 1)), 3, combat: false))));
        Assert.Equal(1, Dragons(RithAtEndStep(g => g.DealDamage(null, TargetRef.Of(Put(g, Cards.Named("Liliana of the Veil"), 1)), 4, combat: false))));
    }

    [Fact]
    public void RithMakesNoDragonForExactlyLethalOrItsOwnControllersCreature()
    {
        Assert.Equal(0, Dragons(RithAtEndStep(g => g.DealDamage(null, TargetRef.Of(Put(g, Bear(), 1)), 2, combat: false))));
        Assert.Equal(0, Dragons(RithAtEndStep(g => g.DealDamage(null, TargetRef.Of(Put(g, Bear(), 0)), 5, combat: false))));
    }

    // ---- Aegar: excess damage to an opponent's permanent a giant, wizard or spell of yours dealt damage to this turn ----

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    [Fact]
    public void AegarDrawsWhenYourSpellDealsExcessDamage()
    {
        var game = Started();
        Put(game, Cards.Named("Aegar, the Freezing Flame"), 0);
        var bear = Put(game, Bear(), 1);
        var before = Hand(game);
        Cast(game, "Lightning Bolt");
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(before + 1, Hand(game));
    }

    [Fact]
    public void AegarDrawsForAGiantsExcessDamageButNotAnotherCreatures()
    {
        var game = Started();
        Put(game, Cards.Named("Aegar, the Freezing Flame"), 0);
        var giant = Put(game, Cards.Vanilla("Hill Giant", "{3}{R}", 3, 3, "Giant"), 0);
        var cub = Put(game, Bear("Cub"), 0);
        var before = Hand(game);
        game.DealDamage(cub, TargetRef.Of(Put(game, Bear(), 1)), 3, combat: false);
        Settle(game);
        Assert.Equal(before, Hand(game));
        game.DealDamage(giant, TargetRef.Of(Put(game, Bear("Pup"), 1)), 3, combat: false);
        Settle(game);
        Assert.Equal(before + 1, Hand(game));
    }

    [Fact]
    public void AegarCountsYourSpellsEarlierDamageToThatPermanent()
    {
        var game = Started();
        Put(game, Cards.Named("Aegar, the Freezing Flame"), 0);
        var giant = Put(game, Cards.Vanilla("Ogre", "{4}{R}", 4, 4), 1);
        var other = Put(game, Cards.Vanilla("Brute", "{4}{R}", 4, 4), 1);
        Cast(game, "Shock");
        Assert.Equal([2], DamageTo(game, TargetRef.Of(giant)));
        var before = Hand(game);
        // Another source finishes it off with excess: the shock was the spell of yours.
        game.DealDamage(null, TargetRef.Of(giant), 3, combat: false);
        Settle(game);
        Assert.Equal(before + 1, Hand(game));
        // One no spell of yours touched: no card.
        game.DealDamage(null, TargetRef.Of(other), 5, combat: false);
        Settle(game);
        Assert.Equal(before + 1, Hand(game));
    }

    [Fact]
    public void AegarDrawsForATokenThatHasCeasedToExist()
    {
        var game = Started();
        Put(game, Cards.Named("Aegar, the Freezing Flame"), 0);
        var soldier = game.CreateToken(Soldier, P1);
        var before = Hand(game);
        Cast(game, "Lightning Bolt");
        Assert.Null(game.State.Object(soldier));
        Assert.Equal(before + 1, Hand(game));
    }

    // ---- Jinnie Fay: a substitution chosen once for the event ----

    [Fact]
    public void JinnieFayReplacesBothSoldiersWithCatsAskingOnce()
    {
        var agent = new EagerAgent();
        var game = Started(agent);
        Put(game, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        Cast(game, "Raise the Alarm");
        var tokens = Tokens(game, 0);
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, x => Assert.True(x.Card.Subtypes.Contains("Cat") && x.Card.Power == 2 && x.Card.Toughness == 2 && x.Card.Keywords.Contains("Haste")));
        Assert.Single(agent.Asked, x => x.Contains("Jinnie"));
    }

    [Fact]
    public void JinnieFayCanMakeDogsInsteadOrBeDeclined()
    {
        var game = Started(new EagerAgent(pick: 1));
        Put(game, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game, 0), x => Assert.True(x.Card.Subtypes.Contains("Dog") && x.Card.Power == 3 && x.Card.Toughness == 1));

        var declined = Started(new EagerAgent([false]));
        Put(declined, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        Cast(declined, "Raise the Alarm");
        Assert.Equal(2, Tokens(declined, 0).Count(x => x.Card.Subtypes.Contains("Soldier")));
    }

    [Fact]
    public void JinnieFayDoesntReplaceAnOpponentsTokens()
    {
        var game = Started();
        Put(game, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        game.CreateToken(Soldier, P1);
        Assert.Contains("Soldier", Assert.Single(Tokens(game, 1)).Card.Subtypes);
    }

    [Fact]
    public void JinnieFayWithDoublingSeasonMakesTwiceThatManyCats()
    {
        var game = Started();
        Put(game, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        Put(game, Cards.Named("Doubling Season"), 0);
        Cast(game, "Raise the Alarm");
        var tokens = Tokens(game, 0);
        Assert.Equal(4, tokens.Count);
        Assert.All(tokens, x => Assert.Contains("Cat", x.Card.Subtypes));
    }

    /// <summary>
    /// Xorn adds to treasure tokens and Jinnie Fay turns tokens into cats: the affected player applies Xorn first, then
    /// Jinnie Fay to the two treasures (616.1), rather than ending with one cat.
    /// </summary>
    [Fact]
    public void JinnieFayAfterXornMakesACatForEachTreasure()
    {
        var game = Started();
        Put(game, Cards.Named("Xorn"), 0);
        Put(game, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        var tokens = Tokens(game, 0);
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, x => Assert.Contains("Cat", x.Card.Subtypes));

        var declined = Started(new EagerAgent([false]));
        Put(declined, Cards.Named("Xorn"), 0);
        Put(declined, Cards.Named("Jinnie Fay, Jetmir's Second"), 0);
        declined.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(2, Tokens(declined, 0).Count(x => x.Card.Subtypes.Contains("Treasure")));
    }

    // ---- Moonlit Meditation and Mirrormind Crown: the first time each turn, copies instead ----

    [Fact]
    public void MoonlitMeditationMakesCopiesOfTheEnchantedCreatureTheFirstTimeEachTurn()
    {
        var game = Started();
        var bear = Put(game, Bear("Grizzly"), 0);
        Put(game, Cards.Named("Moonlit Meditation"), 0, attachTo: bear);
        Cast(game, "Raise the Alarm");
        var copies = Tokens(game, 0);
        Assert.Equal(2, copies.Count);
        Assert.All(copies, x => Assert.Equal("Grizzly", x.Card.Name));
        // The second time this turn, soldiers.
        Cast(game, "Raise the Alarm");
        Assert.Equal(2, Tokens(game, 0).Count(x => x.Card.Subtypes.Contains("Soldier")));
        // The first time the next turn, copies again.
        NextTurn(game, P1);
        game.CreateToken(Soldier, P0);
        Assert.Equal(3, Tokens(game, 0).Count(x => x.Card.Name == "Grizzly"));
    }

    [Fact]
    public void MoonlitMeditationDeclinedTheFirstTimeDoesntApplyLaterThatTurn()
    {
        var agent = new EagerAgent([false, true]);
        var game = Started(agent);
        var bear = Put(game, Bear("Grizzly"), 0);
        Put(game, Cards.Named("Moonlit Meditation"), 0, attachTo: bear);
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm");
        Assert.Equal(4, Tokens(game, 0).Count(x => x.Card.Subtypes.Contains("Soldier")));
        Assert.Single(agent.Asked, x => x.Contains("Moonlit"));
    }

    [Fact]
    public void MoonlitMeditationDoesntApplyAfterTokensWereCreatedEarlierThatTurn()
    {
        var game = Started();
        var bear = Put(game, Bear("Grizzly"), 0);
        game.CreateToken(Soldier, P0);
        Put(game, Cards.Named("Moonlit Meditation"), 0, attachTo: bear);
        Cast(game, "Raise the Alarm");
        Assert.Equal(3, Tokens(game, 0).Count(x => x.Card.Subtypes.Contains("Soldier")));
    }

    [Fact]
    public void MoonlitMeditationWithDoublingSeasonMakesTwiceThatManyCopies()
    {
        var game = Started();
        var bear = Put(game, Bear("Grizzly"), 0);
        Put(game, Cards.Named("Moonlit Meditation"), 0, attachTo: bear);
        Put(game, Cards.Named("Doubling Season"), 0);
        Cast(game, "Raise the Alarm");
        var copies = Tokens(game, 0);
        Assert.Equal(4, copies.Count);
        Assert.All(copies, x => Assert.Equal("Grizzly", x.Card.Name));
    }

    [Fact]
    public void MirrormindCrownCopiesTheEquippedCreatureOnlyWhileAttached()
    {
        var game = Started();
        var bear = Put(game, Bear("Grizzly"), 0);
        Put(game, Cards.Named("Mirrormind Crown"), 0, attachTo: bear);
        game.CreateToken(Soldier, P0);
        Assert.Equal("Grizzly", Assert.Single(Tokens(game, 0)).Card.Name);

        // Unattached the first time this turn, it doesn't apply later in the turn once attached.
        var loose = Started();
        var cub = Put(loose, Bear("Cub"), 0);
        var crown = Put(loose, Cards.Named("Mirrormind Crown"), 0);
        loose.CreateToken(Soldier, P0);
        loose.Emit(new Attached(crown, cub));
        loose.CreateToken(Soldier, P0);
        Assert.Equal(2, Tokens(loose, 0).Count(x => x.Card.Subtypes.Contains("Soldier")));
    }

    // ---- Ochre Jelly: a copy at the next end step, entering with half the counters ----

    static ObjectId Jelly(Game game, int counters)
    {
        var jelly = Put(game, Cards.Named("Ochre Jelly"), 0);
        game.Emit(new CountersChanged(jelly, "+1/+1", counters));
        return jelly;
    }

    static void EndStep(Game game)
    {
        game.Emit(new StepBegan(Step.End, game.State.ActivePlayer));
        Settle(game);
    }

    [Fact]
    public void OchreJellySplitsAtTheNextEndStepWithHalfItsCountersRoundedDown()
    {
        var game = Started();
        var jelly = Jelly(game, 5);
        game.Destroy(jelly);
        Settle(game);
        Assert.Empty(Tokens(game, 0));
        EndStep(game);
        var copy = Assert.Single(Tokens(game, 0));
        Assert.Equal("Ochre Jelly", copy.Card.Name);
        Assert.Equal(2, copy.CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, copy.Zone);

        // The token splits again, copied as it last existed: one counter, at the end step after.
        game.Destroy(copy.Id);
        Settle(game);
        NextTurn(game, P1);
        EndStep(game);
        var again = Assert.Single(Tokens(game, 0));
        Assert.Equal("Ochre Jelly", again.Card.Name);
        Assert.Equal(1, again.CountersOf("+1/+1"));
    }

    [Fact]
    public void OchreJellyWithFewerThanTwoCountersDoesntSplit()
    {
        var game = Started();
        var jelly = Jelly(game, 1);
        game.Destroy(jelly);
        Settle(game);
        EndStep(game);
        Assert.Empty(Tokens(game, 0));
    }

    // ---- Crafty Cutpurse: tokens an opponent would get, created under your control ----

    [Fact]
    public void CraftyCutpurseTakesTheTokensAnOpponentWouldCreateThisTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Crafty Cutpurse"), 0);
        Settle(game);
        game.CreateToken(Soldier, P1);
        Assert.Empty(Tokens(game, 1));
        Assert.Single(Tokens(game, 0));
        // Its controller's own tokens are theirs as ever.
        game.CreateToken(Soldier, P0);
        Assert.Equal(2, Tokens(game, 0).Count);
    }

    [Fact]
    public void CraftyCutpurseLastsOnlyTheTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Crafty Cutpurse"), 0);
        Settle(game);
        NextTurn(game, P1);
        game.CreateToken(Soldier, P1);
        Assert.Single(Tokens(game, 1));
    }

    /// <summary>The tokens come under the Cutpurse's controller first (the opponent orders it so): their Doubling Season applies, and the opponent's doesn't.</summary>
    [Fact]
    public void CraftyCutpurseWithDoublingSeasonsDoublesForItsController()
    {
        var game = Started();
        Put(game, Cards.Named("Crafty Cutpurse"), 0);
        Settle(game);
        Put(game, Cards.Named("Doubling Season"), 0);
        game.CreateToken(Soldier, P1);
        Assert.Equal(2, Tokens(game, 0).Count);

        var theirs = Started();
        Put(theirs, Cards.Named("Crafty Cutpurse"), 0);
        Settle(theirs);
        Put(theirs, Cards.Named("Doubling Season"), 1);
        theirs.CreateToken(Soldier, P1);
        Assert.Single(Tokens(theirs, 0));
        Assert.Empty(Tokens(theirs, 1));
    }
}

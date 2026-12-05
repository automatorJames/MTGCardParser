using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-five: mana spent as though it were mana of any color or type; abilities activated
/// any time an instant could be cast; replacements that stand for the turn (tokens doubled, counters plus one), that
/// double life lost and add to cards milled; a permanent's damage shields with an x, a threshold or a half, and its
/// damage modifier with an x; "proliferate twice", and something done before a creature connives or explores.
/// </summary>
public sealed class EngineRoundOneHundredFortyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>Remembers what its player was asked.</summary>
    sealed class Recording(IDecisionMaker inner) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return inner.Decide(state, decision);
        }
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    /// <summary>A planeswalker on the battlefield with loyalty to spare.</summary>
    static ObjectId Walker(Game game, string name)
    {
        var walker = Put(game, Cards.Named(name), 0);
        if (game.State.Object(walker).CountersOf("loyalty") < 6)
            game.Emit(new CountersChanged(walker, "loyalty", 6));
        return walker;
    }

    static void Loyalty(Game game, ObjectId walker, string change)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == walker && x.Text.StartsWith(change)), P0);
        Settle(game);
    }

    /// <summary>Player 0 attacks with everything or with nothing; player 1 blocks or doesn't.</summary>
    static Game Fighting(bool attacks = true, bool blocks = false) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: attacks), new GreedyAgent(attacks: false, blocks: blocks), 0);

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source, int? index = null)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (index is null || x.Index == index)), P0);
        Settle(game);
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    [Theory]
    [InlineData("Chromatic Orrery", 0)]
    [InlineData("Mycosynth Lattice", 1)]
    public void ManaIsSpentAsThoughItWereAnyColor(string name, int controller)
    {
        // "You may spend mana as though it were mana of any color"; "players may spend mana as though it were mana of any color".
        var game = Started();
        Lands(game, "Mountain", 4);
        var ox = Put(game, Ox, 0, Zone.Hand);
        Assert.False(CanCast(game, ox));

        Put(game, Cards.Named(name), controller);

        Assert.True(CanCast(game, ox));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(ox).Zone);
    }

    [Fact]
    public void OathOfNissaSpendsAnyColorOnPlaneswalkerSpellsOnly()
    {
        // "You may spend mana as though it were mana of any color to cast planeswalker spells."
        var game = Started();
        Lands(game, "Mountain", 4);
        var ox = Put(game, Ox, 0, Zone.Hand);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0, Zone.Hand);
        Assert.False(CanCast(game, jace));

        Put(game, Cards.Named("Oath of Nissa"), 0);
        Settle(game);

        Assert.True(CanCast(game, jace));
        Assert.False(CanCast(game, ox));
    }

    [Fact]
    public void VizierOfTheMenagerieSpendsAnyManaOnCreatureSpellsOnly()
    {
        // "You can spend mana of any type to cast creature spells."
        var game = Started();
        Lands(game, "Mountain", 4);
        var ox = Put(game, Ox, 0, Zone.Hand);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0, Zone.Hand);
        Assert.False(CanCast(game, ox));

        Put(game, Cards.Named("Vizier of the Menagerie"), 0);

        Assert.True(CanCast(game, ox));
        Assert.False(CanCast(game, jace));
    }

    [Fact]
    public void CaseFileAuditorLooksAgainWhenACaseIsSolved()
    {
        // "When this creature enters and whenever you solve a case, look at the top six cards of your library. You may reveal an enchantment card from among them and put it into your hand."
        var game = Started();
        Put(game, Cards.Named("Case File Auditor"), 0);
        Settle(game);
        var hand = Hand(game, P0);
        var enchantment = Put(game, Cards.Named("Oath of Nissa"), 0, Zone.Library);
        var solved = Put(game, Bear("Case"), 0);

        game.Emit(new ChoiceRecorded(solved, "Solved", "true"));
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(enchantment).Zone);
        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void BlackWidowExilesDownToANonlandCard()
    {
        // "Whenever Black Widow deals combat damage to a player, that player exiles cards from the top of their library until they exile a nonland card."
        var game = Fighting();
        Put(game, Cards.Named("Black Widow, Super Spy"), 0);
        var cub = Put(game, Cub, 1, Zone.Library);

        game.PlayTurn(P0);

        Assert.True(Life(game, P1) < 20);
        Assert.NotEqual(Zone.Library, game.State.Object(cub).Zone);
    }

    [Fact]
    public void LeoninShikariEquipsAtInstantSpeed()
    {
        // "You may activate equip abilities any time you could cast an instant."
        var game = Started();
        Lands(game, "Plains", 1);
        var bear = Put(game, Bear(), 0);
        var axe = Put(game, Cards.Named("Bonesplitter"), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.False(CanActivate(game, axe));

        Put(game, Cards.Named("Leonin Shikari"), 0);

        Assert.True(CanActivate(game, axe));
        Activate(game, axe);
        Assert.Equal(bear, game.State.Object(axe).AttachedTo);
    }

    [Fact]
    public void TeferiMasterOfTimeActivatesOutsideTheMainPhaseOnceATurn()
    {
        // "You may activate loyalty abilities of Teferi on any player's turn any time you could cast an instant."
        var game = Started();
        var teferi = Walker(game, "Teferi, Master of Time");
        var jace = Walker(game, "Jace Beleren");
        game.Emit(new StepBegan(Step.BeginCombat, P0));

        Assert.True(CanActivate(game, teferi));
        Assert.False(CanActivate(game, jace));
        Loyalty(game, teferi, "[+1]");
        Assert.False(CanActivate(game, teferi));
    }

    [Fact]
    public void JacesMachinationsLetsJaceActForTheTurn()
    {
        // "Until end of turn, you may activate loyalty abilities of Jace planeswalkers you control on any player's turn any time you could cast an instant."
        var game = Started();
        Lands(game, "Island", 8);
        var jace = Walker(game, "Jace Beleren");
        var teferi = Walker(game, "Teferi, Master of Time");
        var spell = Put(game, Cards.Named("Jace's Machinations"), 0, Zone.Hand);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.False(CanActivate(game, jace));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        Assert.True(CanActivate(game, jace));
        Assert.True(CanActivate(game, teferi));
    }

    [Fact]
    public void TheWanderingEmperorActsAtInstantSpeedTheTurnSheEnters()
    {
        // "As long as The Wandering Emperor entered this turn, you may activate her loyalty abilities any time you could cast an instant."
        var game = Started();
        var emperor = Walker(game, "The Wandering Emperor");
        var jace = Walker(game, "Jace Beleren");
        game.Emit(new StepBegan(Step.BeginCombat, P0));

        Assert.True(CanActivate(game, emperor));
        Assert.False(CanActivate(game, jace));
        Loyalty(game, emperor, "[-1]");
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.IsToken);

        // On a later turn she waits for a main phase like any other.
        game.Emit(new TurnBegan(game.State.Turn + 2, P0));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.False(CanActivate(game, emperor));
    }

    [Fact]
    public void BloodletterOfAclazotzDoublesLifeLostDuringYourTurn()
    {
        // "If an opponent would lose life during your turn, they lose twice that much life instead."
        var game = Started();
        Put(game, Cards.Named("Bloodletter of Aclazotz"), 0);
        var bear = Put(game, Bear(), 0);

        game.ChangeLife(P1, -2, "test");
        Assert.Equal(16, Life(game, P1));
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(10, Life(game, P1));
        game.ChangeLife(P0, -2, "test");
        Assert.Equal(18, Life(game, P0));

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.ChangeLife(P1, -2, "test");
        Assert.Equal(8, Life(game, P1));
    }

    [Fact]
    public void TheWaterCrystalAddsFourToWhatAnOpponentMills()
    {
        // "If an opponent would mill one or more cards, they mill that many cards plus four instead."
        var game = Started();
        Lands(game, "Island", 2);
        Put(game, Cards.Named("The Water Crystal"), 0);
        var library = game.State.Player(P1).Library.Count;

        Cast(game, Cards.Named("Tome Scour"));

        Assert.Equal(library - 9, game.State.Player(P1).Library.Count);
    }

    [Fact]
    public void KayaGeistHunterDoublesTokensForTheTurn()
    {
        // "[−2]: Until end of turn, if one or more tokens would be created under your control, twice that many of those tokens are created instead."
        var game = Started();
        Lands(game, "Plains", 2);
        var kaya = Walker(game, "Kaya, Geist Hunter");

        Loyalty(game, kaya, "[-2]");
        Cast(game, Cards.Named("Raise the Alarm"));

        Assert.Equal(4, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken));
    }

    [Fact]
    public void PrairieDogAddsACounterForTheTurn()
    {
        // "{4}{W}: Until end of turn, if you would put one or more +1/+1 counters on a creature you control, put that many plus one +1/+1 counters on it instead."
        var game = Started();
        Lands(game, "Plains", 5);
        var dog = Put(game, Cards.Named("Prairie Dog"), 0);
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
        Assert.Equal(1, game.State.Object(bear).CountersOf("+1/+1"));

        Activate(game, dog);
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));

        Assert.Equal(3, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Fact]
    public void CallousGiantShrugsOffThreeOrLess()
    {
        // "If a source would deal 3 or less damage to this creature, prevent that damage."
        var game = Started();
        var giant = Put(game, Cards.Named("Callous Giant"), 0);
        var bear = Put(game, Bear(), 1);

        game.DealDamage(bear, TargetRef.Of(giant), 3, combat: false);
        Assert.Equal(0, game.State.Object(giant).Damage);
        game.DealDamage(bear, TargetRef.Of(giant), 4, combat: false);
        Assert.Equal(4, game.State.Object(giant).Damage);
    }

    [Fact]
    public void CoverOfWinterPreventsCombatDamageByItsAgeCounters()
    {
        // "If a creature would deal combat damage to you and/or one or more creatures you control, prevent X of that damage, where X is the number of age counters on this enchantment."
        var game = Started();
        var cover = Put(game, Cards.Named("Cover of Winter"), 0);
        var ox = Put(game, Ox, 1);
        var mine = Put(game, Ox, 0);
        game.Emit(new CountersChanged(cover, "age", 2));

        game.DealDamage(ox, TargetRef.Of(P0), 4, combat: true);
        Assert.Equal(18, Life(game, P0));
        game.DealDamage(ox, TargetRef.Of(mine), 3, combat: true);
        Assert.Equal(1, game.State.Object(mine).Damage);
        game.DealDamage(ox, TargetRef.Of(P0), 4, combat: false);
        Assert.Equal(14, Life(game, P0));
    }

    [Fact]
    public void ShieldOfTheAvatarPreventsByTheCreaturesYouControl()
    {
        // "If a source would deal damage to equipped creature, prevent X of that damage, where X is the number of creatures you control."
        var game = Started();
        Lands(game, "Plains", 2);
        var ox = Put(game, Ox, 0);
        var shield = Put(game, Cards.Named("Shield of the Avatar"), 0);
        var theirs = Put(game, Bear(), 1);
        Activate(game, shield);
        Assert.Equal(ox, game.State.Object(shield).AttachedTo);

        game.DealDamage(theirs, TargetRef.Of(ox), 3, combat: false);

        Assert.Equal(2, game.State.Object(ox).Damage);
    }

    [Fact]
    public void BattletideAlchemistMayPreventDamageToAPlayer()
    {
        // "If a source would deal damage to a player, you may prevent X of that damage, where X is the number of Clerics you control."
        var game = Started();
        Put(game, Cards.Named("Battletide Alchemist"), 0);
        var theirs = Put(game, Bear(), 1);

        game.DealDamage(theirs, TargetRef.Of(P0), 3, combat: false);

        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void GiselaDoublesWhatOpponentsTakeAndHalvesWhatYouTake()
    {
        // "If a source would deal damage to an opponent or a permanent an opponent controls, that source deals double that damage …
        // If a source would deal damage to you or a permanent you control, prevent half that damage, rounded up."
        var game = Started();
        Put(game, Cards.Named("Gisela, Blade of Goldnight"), 0);
        var mine = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);

        game.DealDamage(mine, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(14, Life(game, P1));
        game.DealDamage(theirs, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal(19, Life(game, P0));
        game.DealDamage(theirs, TargetRef.Of(P0), 4, combat: true);
        Assert.Equal(17, Life(game, P0));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void TekuthalProliferatesTwice(bool tekuthal, int counters)
    {
        // "If you would proliferate, proliferate twice instead."
        var game = Started();
        Lands(game, "Island", 4);
        Put(game, Ox, 1);
        var clasp = Put(game, Cards.Named("Contagion Clasp"), 0);
        Settle(game);
        var bear = Put(game, Bear(), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        if (tekuthal)
            Put(game, Cards.Named("Tekuthal, Inquiry Dominus"), 0);

        Activate(game, clasp);

        Assert.Equal(counters, game.State.Object(bear).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void LeaderSuperGeniusDrawsBeforeACreatureConnives(bool leader, int more)
    {
        // "If a creature you control would connive, instead you draw a card, then that creature connives."
        var game = Started();
        if (leader)
            Put(game, Cards.Named("Leader, Super-Genius"), 0);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Raffine's Informant"), 0);
        Settle(game);

        Assert.Equal(hand + more, Hand(game, P0));
    }

    [Fact]
    public void TwistsAndTurnsScriesBeforeACreatureExplores()
    {
        // "If a creature you control would explore, instead you scry 1, then that creature explores."
        var asked = new Recording(new EagerAgent());
        var game = Started(asked);
        Put(game, Bear(), 0);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Twists and Turns // Mycoid Maze"), 0);
        Settle(game);

        Assert.Contains(asked.Asked, x => x.ToString().Contains("Scry"));
        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void HawkeyeAddsHisPowerToNoncombatDamage()
    {
        // "If a source you control would deal noncombat damage to an opponent or a permanent an opponent controls, instead it deals that much damage plus X, where X is Hawkeye's power."
        var game = Started();
        Lands(game, "Mountain", 1);
        var hawkeye = Put(game, Cards.Named("Hawkeye, Young Avenger"), 0);
        var power = game.State.Object(hawkeye).Card.Power ?? 0;
        Assert.True(power > 0);

        Cast(game, Cards.Named("Shock"));

        Assert.Equal(20 - 2 - power, Life(game, P1));
    }

    [Fact]
    public void ThunderstaffPreventsOnlyWhileUntapped()
    {
        // "As long as this artifact is untapped, if a creature would deal combat damage to you, prevent 1 of that damage."
        var game = Started();
        var staff = Put(game, Cards.Named("Thunderstaff"), 0);
        var theirs = Put(game, Bear(), 1);

        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(19, Life(game, P0));
        game.Tap(staff);
        game.DealDamage(theirs, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(17, Life(game, P0));
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Mycosynth Lattice", "Chromatic Orrery", "Oath of Nissa", "Vizier of the Menagerie", "Case File Auditor", "Black Widow, Super Spy", "Leonin Shikari", "Teferi, Master of Time",
                     "Jace's Machinations", "The Wandering Emperor", "Bloodletter of Aclazotz", "The Water Crystal", "Kaya, Geist Hunter", "Prairie Dog", "Callous Giant", "Cover of Winter",
                     "Shield of the Avatar", "Battletide Alchemist", "Gisela, Blade of Goldnight", "Tekuthal, Inquiry Dominus", "Leader, Super-Genius", "Twists and Turns // Mycoid Maze", "Hawkeye, Young Avenger",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}

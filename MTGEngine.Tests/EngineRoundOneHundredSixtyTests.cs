using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty: override batch 69 — attacking alone, coins flipped five at a time, opponents
/// who blight, and single lines — and, found on the way, "as long as it's attacking alone" never holding, and "spells
/// you control can't be countered this turn" reaching only the spells already on the stack.
/// </summary>
public sealed class EngineRoundOneHundredSixtyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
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

    /// <summary>Four mana of every color.</summary>
    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    /// <summary>Casts a split card's second half.</summary>
    static ObjectId CastBack(Game game, string name)
    {
        var spell = Put(game, Cards.Named(name), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        return spell;
    }

    /// <summary>Activates the source's last-listed ability it may (a planeswalker's ultimate, a creature's only one).</summary>
    static void ActivateLast(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).MaxBy(x => x.Index), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static ObjectId Walker(Game game, string name)
    {
        var walker = Put(game, Cards.Named(name), 0);
        game.Emit(new CountersChanged(walker, "loyalty", 10 - game.State.Object(walker).CountersOf("loyalty")));
        return walker;
    }

    static int FlipsWon(Game game) => game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip" && x.Choice == "won");

    /// <summary>Attacks with every creature it may; never blocks; records the blocks it was offered (none asked: no block was legal).</summary>
    sealed class CombatRecorder : IDecisionMaker
    {
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    static Game Recorded(CombatRecorder first, CombatRecorder second) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, second, 0);

    // --- Attacking alone -----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DreamProwlerIsUnblockableOnlyAlone(bool alone)
    {
        // "This creature can't be blocked as long as it's attacking alone": with a second attacker, it can be blocked.
        var defender = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), defender);
        var prowler = Put(game, Cards.Named("Dream Prowler"), 0);
        if (!alone)
            Put(game, Bear(), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{2}", 0, 4), 1);

        game.PlayTurn(P0);

        Assert.Equal(!alone, (defender.Legal ?? []).Contains((wall, prowler)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SecurityBypassHidesTheLoneAttacker(bool alone)
    {
        // "As long as enchanted creature is attacking alone, it can't be blocked."
        var defender = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), defender);
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Security Bypass"), 0, attachTo: bear);
        if (!alone)
            Put(game, Bear("Other Bear"), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{2}", 0, 4), 1);

        game.PlayTurn(P0);

        Assert.Equal(!alone, (defender.Legal ?? []).Contains((wall, bear)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CrowdOfTrueBelieversPumpsOnlyALoneAttacker(bool alone)
    {
        // "{t}: target creature you control that's attacking alone gets +1/+0 until end of turn. You gain 1 life."
        var game = Started();
        var crowd = Put(game, Cards.Named("Crowd of True Believers"), 0);
        var bear = Put(game, Bear(), 0);
        var other = Put(game, Bear("Other Bear"), 0);
        game.Emit(new AttackersDeclared(P0, alone ? [bear] : [bear, other]));

        var legal = game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == crowd);

        Assert.Equal(alone, legal);
        if (alone)
        {
            ActivateLast(game, crowd);
            Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(bear)).Power);
            Assert.Equal(21, Life(game, P0));
        }
    }

    // --- Coins ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void RalZarekTakesAnExtraTurnForEachHeads()
    {
        // "[−7]: Flip five coins. Take an extra turn after this one for each coin that comes up heads."
        var game = Started();
        var ral = Walker(game, "Ral Zarek");

        ActivateLast(game, ral);

        Assert.Equal(5, game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip"));
        Assert.Equal(FlipsWon(game), game.ExtraTurns.Count(x => x == P0));
    }

    [Fact]
    public void RalZarekGuestLecturerSkipsTheOpponentsTurnsForEachHeads()
    {
        // "[−7]: Flip five coins. Target opponent skips their next X turns, where X is the number of coins that came up heads."
        var game = Started();
        var ral = Walker(game, "Ral Zarek, Guest Lecturer");

        ActivateLast(game, ral);

        Assert.Equal(5, game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip"));
        Assert.Equal(FlipsWon(game), game.TurnsToSkip.GetValueOrDefault(P1));
    }

    // --- Opponents who blight ------------------------------------------------------------------------------------------

    [Fact]
    public void ChampionOfTheWeirdMakesTheOpponentBlight()
    {
        // "Pay 1 life, blight 2: target opponent blights 2": two -1/-1 counters on the opponent's only creature.
        var game = Started();
        var champion = Put(game, Cards.Named("Champion of the Weird"), 0);
        var bear = Put(game, Bear(), 1);

        ActivateLast(game, champion);

        Assert.Equal(19, Life(game, P0));
        Assert.Equal(2, game.State.Object(champion).CountersOf("-1/-1"));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void HighPerfectMorcantMakesEachOpponentBlight()
    {
        var game = Started();
        var courser = Put(game, Cards.Vanilla("Courser", "{2}{G}", 3, 3), 1);

        Put(game, Cards.Named("High Perfect Morcant"), 0);
        Settle(game);

        Assert.Equal(1, game.State.Object(courser).CountersOf("-1/-1"));
    }

    // --- Single lines --------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void GlissaSunseekerDestroysWhatMatchesTheUnspentMana(int floating, bool destroyed)
    {
        // "{t}: Destroy target artifact if its mana value is equal to the amount of unspent mana you have."
        var game = Started();
        var glissa = Put(game, Cards.Named("Glissa Sunseeker"), 0);
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        if (floating > 0)
            game.Emit(new ManaAdded(P0, Color.Green, floating));

        ActivateLast(game, glissa);

        Assert.Equal(destroyed ? Zone.Graveyard : Zone.Battlefield, Where(game, thopter));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void HeliodTheWarpedEclipseCostsLessForEachCardOpponentsDrew(int drawn, bool castable)
    {
        // "Spells you cast cost {1} less to cast for each card your opponents have drawn this turn."
        var game = Started();
        var heliod = Put(game, Cards.Named("Heliod, the Radiant Dawn // Heliod, the Warped Eclipse"), 0);
        game.Emit(new Transformed(heliod));
        if (drawn > 0)
            game.Draw(P1, drawn);
        var courser = Put(game, Cards.Vanilla("Courser", "{2}{G}", 3, 3), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        Assert.Equal(castable, CanCast(game, courser));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeterminedKeepsLaterSpellsFromBeingCountered(bool determined)
    {
        // "Other spells you control can't be countered this turn": a spell cast after it resolves too.
        var game = Started();
        Flush(game);
        if (determined)
            CastBack(game, "Bound // Determined");
        var bear = CastOnly(game, Bear());

        game.CounterSpell(bear);

        Assert.Equal(determined ? Zone.Stack : Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void VeilOfSummerKeepsLaterSpellsFromBeingCountered()
    {
        // "Spells you control can't be countered this turn" reached only the spells on the stack as it resolved.
        var game = Started();
        Flush(game);
        CastOnly(game, Cards.Named("Veil of Summer"));
        Settle(game);
        var bear = CastOnly(game, Bear());

        game.CounterSpell(bear);

        Assert.Equal(Zone.Stack, Where(game, bear));
    }

    [Fact]
    public void KatildasHumansTapForTheirOwnColors()
    {
        // "Human creatures you control have '{t}: add one mana of any of this creature's colors'": Katilda is a green and
        // white Human, the cleric a white one; neither makes blue.
        var game = Started();
        Put(game, Cards.Named("Katilda, Dawnhart Prime"), 0);
        Put(game, Cards.Vanilla("Cleric", "{W}", 1, 1, "Human"), 0);
        var white = Put(game, Cards.Vanilla("Knight", "{W}{W}", 2, 2), 0, Zone.Hand);
        var green = Put(game, Cards.Vanilla("Elf", "{G}{W}", 2, 2), 0, Zone.Hand);
        var blue = Put(game, Cards.Vanilla("Merfolk", "{U}", 1, 1), 0, Zone.Hand);

        Assert.True(CanCast(game, white));
        Assert.True(CanCast(game, green));
        Assert.False(CanCast(game, blue));
    }

    [Fact]
    public void PompousGadaboutCantBeBlockedByAFaceDownCreature()
    {
        var defender = new CombatRecorder();
        var game = Recorded(new CombatRecorder(), defender);
        var gadabout = Put(game, Cards.Named("Pompous Gadabout"), 0);
        var named = Put(game, Cards.Vanilla("Wall", "{2}", 0, 4), 1);
        var hidden = Put(game, Cards.Vanilla("Hidden", "{2}", 0, 4), 1);
        game.Emit(new TurnedFace(hidden, FaceDown: true));

        game.PlayTurn(P0);

        Assert.Contains((named, gadabout), defender.Legal);
        Assert.DoesNotContain((hidden, gadabout), defender.Legal);
    }

    /// <summary>Chooses the keyword told; at declare attackers, records whether the bear has it; attacks with nothing.</summary>
    sealed class KeywordWatcher(int pick, string keyword) : IDecisionMaker
    {
        public ObjectId Bear { get; set; }

        public bool? Had { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne one:
                    return new DecisionResponse(Math.Min(pick, one.Options.Count - 1));
                case ChooseAttackers:
                    Had = Characteristics.Of(state, state.Object(Bear)).HasKeyword(keyword);
                    return DecisionResponse.Of(ImmutableList<ObjectId>.Empty);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse(Blocks: []);
            }
        }
    }

    [Theory]
    [InlineData(0, "FirstStrike")]
    [InlineData(2, "Lifelink")]
    public void AngelicSkirmisherGivesTheChosenKeyword(int pick, string keyword)
    {
        // "At the beginning of each combat, choose first strike, vigilance, or lifelink. Creatures you control gain that ability until end of turn."
        var watcher = new KeywordWatcher(pick, keyword);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), watcher, new PassiveAgent(), 0);
        Put(game, Cards.Named("Angelic Skirmisher"), 0);
        watcher.Bear = Put(game, Bear(), 0);

        game.PlayTurn(P0);

        Assert.True(watcher.Had);
    }
}

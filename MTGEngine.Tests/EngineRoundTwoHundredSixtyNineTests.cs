namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-nine: override batch 164, coin flips and random choices — flipping until a flip is
/// lost or the flipper stops, that many times or until a loss, the flips won read after other steps, a coin each player
/// or each object flips (heads or tails, won by no one), and cards taken at random. Found on the way: "for each blocking
/// creature, flip a coin" read one flip for no creature in particular, and "choose a card at random exiled with this
/// enchantment" was the controller's choice.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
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

    /// <summary>
    /// A flipper who stops once they have won <see cref="StopAt"/> flips and chooses <see cref="Number"/> when asked for
    /// one. Each time it is asked whether to flip again it notes how many flips the game had made and how far its random
    /// stream had gone, so a test can see that the next flip wasn't made before the answer.
    /// </summary>
    sealed class Flipper(int stopAt = int.MaxValue, int number = 0, string name = null) : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public Game Game { get; set; }
        public int StopAt => stopAt;
        public List<(int Flips, long Samples)> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo again && again.Prompt.StartsWith("You have won", StringComparison.Ordinal))
            {
                Asked.Add((Flips(Game).Count, Game.Rng.Samples));
                return new DecisionResponse(Yes: Flips(Game).Count(x => x == "won") < stopAt);
            }
            if (decision is ChooseOne named && name is not null && named.Options.IndexOf(name) is >= 0 and var index)
                return new DecisionResponse(index);
            return decision is ChooseNumber ? new DecisionResponse(Number: number) : _rest.Decide(state, decision);
        }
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

    static Game Started(int seed = 1, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30))],
            [first ?? new EagerAgent(), second ?? new EagerAgent(false)], seed: seed, handSize: 0, shuffle: false);
        game.Emit(new StepBegan(Step.Main1, P0));
        if (first is Flipper flipper)
            flipper.Game = game;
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

    static ObjectId Cast(Game game, CardDefinition card, bool backFace = false)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell && (!backFace || x.Alternative == Game.BackFaceCast)), P0);
        Settle(game);
        return spell;
    }

    /// <summary>Activates the source's last ability.</summary>
    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).MaxBy(x => x.Index), P0);
        Settle(game);
    }

    /// <summary>The coins flipped so far, in order: "won" / "lost" for flips to win, "heads" / "tails" for the others.</summary>
    static List<string> Flips(Game game, int from = 0, PlayerId? by = null) =>
        game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "flip" && (by is null || x.Player == by)).Select(x => x.Choice).ToList();

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static EffectContext Context(Game game) => new(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    // --- Flip until you lose ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void FieryGambitPaysForTheFlipsWonUnlessOneIsLost(int stopAt)
    {
        // "Flip a coin until you lose a flip or choose to stop flipping. If you lose a flip, Fiery Gambit has no effect. If
        // you win one or more flips, it deals 3 damage to target creature. If you win two or more flips, it deals 6 damage
        // to each opponent. If you win three or more flips, draw nine cards and untap all lands you control."
        var outcomes = new HashSet<bool>();
        for (var seed = 0; seed < 24; seed++)
        {
            var flipper = new Flipper(stopAt);
            var game = Started(seed, flipper);
            var ox = Put(game, Cards.Vanilla("Ox", "{3}{W}", 4, 4), 1);
            var land = Put(game, Cards.Basic("Mountain"), 0);
            game.Emit(new Tapped(land));
            Flush(game);
            var hand = Hand(game, P0);

            Cast(game, Cards.Named("Fiery Gambit"));

            var flips = Flips(game);
            var lost = flips.Contains("lost");
            outcomes.Add(lost);
            // A loss ends the flipping; otherwise the flipper stopped at the flips they wanted.
            Assert.Equal(lost ? flips.Count - 1 : stopAt, flips.Count(x => x == "won"));
            Assert.Equal(lost ? "lost" : "won", flips[^1]);
            var won = lost ? 0 : stopAt;
            Assert.Equal(won >= 1 ? 3 : 0, game.State.Object(ox).Damage);
            Assert.Equal(won >= 2 ? 14 : 20, Life(game, P1));
            Assert.Equal(won >= 3 ? hand + 9 : hand, Hand(game, P0));
            Assert.Equal(won < 3, game.State.Object(land).Tapped);
        }
        Assert.Equal([false, true], outcomes.Order());
    }

    [Fact]
    public void FieryGambitAsksBeforeEachFlipItHasNotMade()
    {
        // Fair play: whether to flip again is asked after a flip is won and before the next coin is drawn.
        for (var seed = 0; seed < 12; seed++)
        {
            var flipper = new Flipper(3);
            var game = Started(seed, flipper);
            Put(game, Cards.Vanilla("Ox", "{3}{W}", 4, 4), 1);
            Flush(game);

            Cast(game, Cards.Named("Fiery Gambit"));

            var flips = Flips(game);
            // Asked once after each flip won but the last (the first flip is made unasked).
            var asked = flips.Contains("lost") ? flips.Count - 1 : flips.Count;
            Assert.Equal(asked, flipper.Asked.Count);
            for (var i = 0; i < flipper.Asked.Count; i++)
            {
                Assert.Equal(i + 1, flipper.Asked[i].Flips);
                Assert.Equal("won", flips[i]);
            }
            // The stream had gone no further than the flips made when each question was asked: one coin a flip.
            Assert.All(flipper.Asked.Zip(flipper.Asked.Skip(1)), x => Assert.Equal(1, x.Second.Samples - x.First.Samples));
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(7, 2)]
    public void FlippingUntilALossWithKrarksThumbKeepsAWonCoinEachFlip(int seed, int thumbs)
    {
        // "If you would flip a coin, instead flip two coins and ignore one": each flip of "until you lose a flip" is two
        // coins (four with two Thumbs), lost only when all come up tails.
        var game = Started(seed);
        for (var i = 0; i < thumbs; i++)
            Put(game, Cards.Named("Krark's Thumb"), 0);
        var coins = 1 << thumbs;
        var predict = game.Rng.Copy();
        var expected = 0;
        while (Enumerable.Range(0, coins).Select(_ => predict.Next(2) == 0).ToList().Any(x => x) && expected < 64)
            expected++;

        var done = Interpreter.Execute(new FlipCoin(new PlayerSelector(PlayerKind.You), UntilLost: true), Context(game));

        Assert.Equal(expected, done.LastAmount);
        Assert.Equal(expected, game.FlipsWon);
        Assert.Equal(predict.Samples, game.Rng.Samples);
        Assert.False(game.WonLastFlip);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void SqueesRevengeDrawsTwiceTheFlipsOnlyWhenAllAreWon(int number)
    {
        // "Choose a number. Flip a coin that many times or until you lose a flip, whichever comes first. If you win all the
        // flips, draw two cards for each flip."
        var outcomes = new HashSet<bool>();
        for (var seed = 0; seed < 30; seed++)
        {
            var game = Started(seed, new Flipper(number: number));
            Flush(game);
            var hand = Hand(game, P0);

            Cast(game, Cards.Named("Squee's Revenge"));

            var flips = Flips(game);
            var allWon = !flips.Contains("lost");
            outcomes.Add(allWon);
            Assert.Equal(allWon ? number : flips.IndexOf("lost") + 1, flips.Count);
            Assert.Equal(allWon ? hand + 2 * number : hand, Hand(game, P0));
        }
        Assert.Equal([false, true], outcomes.Order());
    }

    [Fact]
    public void MirrorMarchCopiesTheCreatureOnceForEachFlipWon()
    {
        // "Whenever a nontoken creature you control enters, flip a coin until you lose a flip. For each flip you won, create
        // a token that's a copy of that creature. Those tokens gain haste. Exile them at the beginning of the next end step."
        var counts = new HashSet<int>();
        for (var seed = 0; seed < 16; seed++)
        {
            var game = Started(seed);
            Put(game, Cards.Named("Mirror March"), 0);
            var start = game.Log.Count;
            Put(game, Bear(), 0, sick: true);
            Settle(game);

            var won = Flips(game, start).Count(x => x == "won");
            counts.Add(won);
            var copies = game.State.Battlefield.Where(x => x.IsToken && x.Card.Name == "Bear").ToList();
            Assert.Equal(won, copies.Count);
            Assert.All(copies, x => Assert.True(Characteristics.Of(game.State, x).HasKeyword("Haste")));
            // A token entering is no nontoken creature: no more flips.
            Assert.Equal(won + 1, Flips(game, start).Count);

            game.Emit(new StepBegan(Step.End, P0));
            Settle(game);
            Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
            Assert.Single(game.State.Battlefield, x => x.Card.Name == "Bear");
        }
        Assert.Contains(0, counts);
        Assert.Contains(counts, x => x > 0);
    }

    // --- Coins that come up heads or tails --------------------------------------------------------------------------------

    [Fact]
    public void ManaClashDamagesWhoeverGotTailsUntilBothGetHeads()
    {
        // "You and target opponent each flip a coin. Mana Clash deals 1 damage to each player whose coin comes up tails.
        // Repeat this process until both players' coins come up heads on the same flip."
        var passes = new HashSet<int>();
        for (var seed = 0; seed < 16; seed++)
        {
            var game = Started(seed);
            // No flip to win: "whenever you win a coin flip" doesn't hear these.
            var encounter = Put(game, Cards.Named("Chance Encounter"), 0);
            Flush(game);

            Cast(game, Cards.Named("Mana Clash"));

            var mine = Flips(game, by: P0);
            var theirs = Flips(game, by: P1);
            Assert.Equal(mine.Count, theirs.Count);
            var pairs = mine.Zip(theirs).ToList();
            Assert.Equal(("heads", "heads"), pairs[^1]);
            Assert.DoesNotContain(("heads", "heads"), pairs.SkipLast(1));
            Assert.Equal(20 - mine.Count(x => x == "tails"), Life(game, P0));
            Assert.Equal(20 - theirs.Count(x => x == "tails"), Life(game, P1));
            Assert.Equal(0, game.State.Object(encounter).CountersOf("luck"));
            passes.Add(pairs.Count);
        }
        Assert.Contains(1, passes);
        Assert.Contains(passes, x => x > 1);
    }

    [Fact]
    public void RakdosDestroysEachCreatureWhoseCoinCameUpTailsButNoDemon()
    {
        // "When Rakdos enters, flip a coin for each creature that isn't a Demon, Devil, or Imp. Destroy each creature whose
        // coin comes up tails."
        var destroyed = new HashSet<int>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            var bears = new[] { Put(game, Bear("A"), 0), Put(game, Bear("B"), 1), Put(game, Bear("C"), 1) };
            var imp = Put(game, Bear("Imp", "Imp"), 1);
            var start = game.Log.Count;

            var rakdos = Put(game, Cards.Named("Rakdos, the Showstopper"), 0);
            Settle(game);

            var flips = Flips(game, start);
            // One coin for each of the three bears; Rakdos (a Demon) and the Imp get none.
            Assert.Equal(3, flips.Count);
            for (var i = 0; i < 3; i++)
                Assert.Equal(flips[i] == "tails" ? Zone.Graveyard : Zone.Battlefield, Where(game, bears[i]));
            Assert.Equal(Zone.Battlefield, Where(game, imp));
            Assert.Equal(Zone.Battlefield, Where(game, rakdos));
            destroyed.Add(flips.Count(x => x == "tails"));
        }
        Assert.True(destroyed.Count > 1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RakdosWithKrarksThumbLetsTheFlipperKeepHeadsOrTails(bool keepHeads)
    {
        // With two coins for each creature, where they differ the flipper chooses which to ignore.
        var asked = false;
        for (var seed = 0; seed < 8; seed++)
        {
            var game = Started(seed, new EagerAgent(keepHeads));
            Put(game, Cards.Named("Krark's Thumb"), 0);
            var bears = Enumerable.Range(0, 4).Select(i => Put(game, Bear($"Bear {i}"), 1)).ToList();
            var predict = game.Rng.Copy();
            var coins = bears.Select(_ => (predict.Next(2) == 0, predict.Next(2) == 0)).ToList();
            var start = game.Log.Count;

            Put(game, Cards.Named("Rakdos, the Showstopper"), 0);
            Settle(game);

            for (var i = 0; i < bears.Count; i++)
            {
                var (first, second) = coins[i];
                var heads = first == second ? first : keepHeads;
                asked |= first != second;
                Assert.Equal(heads ? Zone.Battlefield : Zone.Graveyard, Where(game, bears[i]));
            }
            Assert.Equal(4, Flips(game, start).Count);
        }
        Assert.True(asked);
    }

    [Fact]
    public void FightingChancePreventsTheDamageOfEachBlockerWhoseFlipWasWon()
    {
        // "For each blocking creature, flip a coin. If you win the flip, prevent all combat damage that would be dealt by
        // that creature this turn." It flipped once for each and then read only the last flip, about no creature.
        var prevented = new HashSet<int>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            var attackers = Enumerable.Range(0, 3).Select(i => Put(game, Bear($"Attacker {i}"), 0)).ToList();
            var blockers = Enumerable.Range(0, 3).Select(i => Put(game, Bear($"Blocker {i}"), 1)).ToList();
            var idle = Put(game, Bear("Idle"), 1);
            game.Emit(new AttackersDeclared(P0, [.. attackers]));
            game.Emit(new BlockersDeclared(P1, [.. blockers.Zip(attackers)]));
            Flush(game);
            var start = game.Log.Count;

            Cast(game, Cards.Named("Fighting Chance"));

            var flips = Flips(game, start);
            Assert.Equal(3, flips.Count);
            for (var i = 0; i < 3; i++)
            {
                game.DealDamage(blockers[i], TargetRef.Of(attackers[i]), 1, combat: true);
                Assert.Equal(flips[i] == "won" ? 0 : 1, game.State.Object(attackers[i]).Damage);
            }
            // Only combat damage, and only by the blockers.
            game.DealDamage(blockers[0], TargetRef.Of(idle), 1, combat: false);
            Assert.Equal(1, game.State.Object(idle).Damage);
            prevented.Add(flips.Count(x => x == "won"));
        }
        Assert.True(prevented.Count > 1);
    }

    // --- At random ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void CrystallineGiantGetsAKindOfCounterItLacksAtRandom()
    {
        // "At the beginning of combat on your turn, choose a kind of counter at random that this creature doesn't have on it
        // from among flying, first strike, deathtouch, hexproof, lifelink, menace, reach, trample, vigilance, and +1/+1. Put
        // a counter of that kind on this creature."
        string[] had = ["flying", "first strike", "deathtouch", "hexproof", "lifelink", "menace", "trample", "vigilance"];
        var put = new HashSet<string>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            var giant = Put(game, Cards.Named("Crystalline Giant"), 0);
            foreach (var kind in had)
                game.Emit(new CountersChanged(giant, kind, 1));

            game.Emit(new StepBegan(Step.BeginCombat, P0));
            Settle(game);

            var counters = game.State.Object(giant);
            Assert.All(had, kind => Assert.Equal(1, counters.CountersOf(kind)));
            Assert.Equal(1, counters.CountersOf("reach") + counters.CountersOf("+1/+1"));
            put.Add(counters.CountersOf("reach") == 1 ? "reach" : "+1/+1");
        }
        Assert.Equal(2, put.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CrystallineGiantWithEveryKindGetsNoneAndOnlyOnItsControllersTurn(bool allKinds)
    {
        var game = Started();
        var giant = Put(game, Cards.Named("Crystalline Giant"), 0);
        if (allKinds)
            foreach (var kind in new[] { "flying", "first strike", "deathtouch", "hexproof", "lifelink", "menace", "reach", "trample", "vigilance", "+1/+1" })
                game.Emit(new CountersChanged(giant, kind, 1));
        var before = game.State.Object(giant).CounterMap.Values.Sum();

        game.Emit(new StepBegan(Step.BeginCombat, allKinds ? P0 : P1));
        Settle(game);

        Assert.Equal(before, game.State.Object(giant).CounterMap.Values.Sum());
    }

    [Fact]
    public void CodiePutsTheOtherExiledCardsOnTheBottom()
    {
        // "{4}, {T}: Add {W}{U}{B}{R}{G}. When you next cast a spell this turn, exile cards from the top of your library until
        // you exile an instant or sorcery card with lesser mana value. Until end of turn, you may cast that card without
        // paying its mana cost. Put each other card exiled this way on the bottom of your library in a random order."
        var game = Started(1, new Flipper(number: 0));
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var codie = Put(game, Cards.Named("Codie, Vociferous Codex"), 0);
        Flush(game);

        Activate(game, codie);
        Cast(game, Cards.Named("Squee's Revenge"));

        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.Equal(forest, game.State.Player(P0).Library[^1]);
        // The card found may be cast free; the others exiled may not (they were all granted it).
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == shock);
        Assert.DoesNotContain(game.State.PermissionList, x => x.Card == forest);
    }

    [Fact]
    public void OutlawsMerrimentCreatesOneOfTheThreeOutlawsAtRandom()
    {
        // "At the beginning of your upkeep, choose one at random. Create a red and white creature token with those
        // characteristics. • 3/1 Human Warrior with trample and haste. • 2/1 Human Cleric with lifelink and haste. • 1/2
        // Human Rogue with haste and 'When this token enters, it deals 1 damage to any target.'"
        var made = new HashSet<string>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            Put(game, Cards.Named("Outlaws' Merriment"), 0);

            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);

            var token = Assert.Single(game.State.Battlefield, x => x.IsToken);
            var traits = Characteristics.Of(game.State, token);
            Assert.True(traits.HasKeyword("Haste"));
            Assert.Contains(Color.Red, traits.Colors);
            Assert.Contains(Color.White, traits.Colors);
            Assert.Contains("Human", traits.Subtypes);
            var kind = traits.Subtypes.Single(x => x != "Human");
            made.Add(kind);
            Assert.Equal(kind switch { "Warrior" => (3, 1), "Cleric" => (2, 1), _ => (1, 2) }, (traits.Power, traits.Toughness));
            Assert.Equal(kind == "Warrior", traits.HasKeyword("Trample"));
            Assert.Equal(kind == "Cleric", traits.HasKeyword("Lifelink"));
            // The rogue's own trigger: 1 damage to the other player (the eager agent's first target).
            Assert.Equal(kind == "Rogue" ? 19 : 20, Life(game, P1));
        }
        Assert.Equal(3, made.Count);
    }

    [Fact]
    public void OmenpathJourneyPutsALandOntoTheBattlefieldAtRandom()
    {
        // "At the beginning of your end step, choose a card at random exiled with this enchantment and put it onto the
        // battlefield tapped." The controller chose it.
        var picked = new HashSet<string>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            foreach (var land in new[] { "Island", "Swamp", "Mountain" })
                Put(game, Cards.Basic(land), 0, Zone.Library);
            Put(game, Cards.Named("Omenpath Journey"), 0);
            Settle(game);
            // The Forests of the library are a fourth name.
            Assert.Equal(4, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));

            game.Emit(new StepBegan(Step.End, P0));
            Settle(game);

            var put = Assert.Single(game.State.Battlefield, x => x.Card.Name is "Island" or "Swamp" or "Mountain" or "Forest");
            Assert.True(put.Tapped);
            picked.Add(put.Card.Name);
        }
        Assert.True(picked.Count > 1);
    }

    [Fact]
    public void FallDiscardsEachNonlandCardOfTheTwoRevealed()
    {
        // "Target player reveals two cards at random from their hand, then discards each nonland card revealed this way."
        var game = Started();
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        var bear = Put(game, Bear(), 1, Zone.Hand);
        Flush(game);

        Cast(game, Cards.Named("Rise // Fall"), backFace: true);

        Assert.Equal(Zone.Hand, Where(game, land));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void FallRevealsOnlyTwoOfTheCards()
    {
        var discarded = new HashSet<int>();
        for (var seed = 0; seed < 16; seed++)
        {
            var game = Started(seed);
            var cards = Enumerable.Range(0, 4).Select(i => Put(game, Bear($"Bear {i}"), 1, Zone.Hand)).ToList();
            Flush(game);

            Cast(game, Cards.Named("Rise // Fall"), backFace: true);

            Assert.Equal(2, cards.Count(x => Where(game, x) == Zone.Graveyard));
            discarded.UnionWith(cards.Select((x, i) => (x, i)).Where(x => Where(game, x.x) == Zone.Graveyard).Select(x => x.i));
        }
        Assert.Equal(4, discarded.Count);
    }

    [Fact]
    public void IgniteMemoriesRevealsACardAtRandomNotTheFirst()
    {
        // "Target player reveals a card at random from their hand. Ignite Memories deals damage equal to that card's mana
        // value to that player." The first card of the hand was revealed every time.
        var dealt = new HashSet<int>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
            Put(game, Bear(), 1, Zone.Hand);
            Put(game, Cards.Vanilla("Ox", "{3}{W}", 4, 4), 1, Zone.Hand);
            Flush(game);

            Cast(game, Cards.Named("Ignite Memories"));

            dealt.Add(20 - Life(game, P1));
        }
        Assert.Equal([0, 2, 4], dealt.Order());
    }

    [Fact]
    public void NebuchadnezzarDiscardsOnlyTheNamedCardsItRevealed()
    {
        // "Target opponent reveals x cards at random from their hand. Then that player discards all cards with that name
        // revealed this way." With x of 1, one of two cards of the name: every card of the name was discarded.
        var game = Started(1, new Flipper(number: 1, name: "Shock"));
        var shocks = new[] { Put(game, Cards.Named("Shock"), 1, Zone.Hand), Put(game, Cards.Named("Shock"), 1, Zone.Hand) };
        // A name the activating player knows: one in a graveyard.
        Put(game, Cards.Named("Shock"), 1, Zone.Graveyard);
        var nebuchadnezzar = Put(game, Cards.Named("Nebuchadnezzar"), 0);
        Flush(game);

        Activate(game, nebuchadnezzar);

        Assert.Single(shocks, x => Where(game, x) == Zone.Graveyard);
        Assert.Single(shocks, x => Where(game, x) == Zone.Hand);
    }

    [Fact]
    public void MetzaliDestroysACreatureThatAttackedThisTurnAtRandom()
    {
        // "{2}{W}, {T}: Choose a creature at random that attacked this turn. Destroy that creature."
        var hit = new HashSet<int>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Started(seed);
            var metzali = Put(game, Cards.Named("Path of Mettle // Metzali, Tower of Triumph").Back, 0);
            var attackers = new[] { Put(game, Bear("A"), 1), Put(game, Bear("B"), 1) };
            var home = Put(game, Bear("Home"), 1);
            game.Emit(new AttackersDeclared(P1, [.. attackers]));
            Flush(game);

            Activate(game, metzali);

            var gone = attackers.Select((x, i) => (x, i)).Where(x => Where(game, x.x) == Zone.Graveyard).ToList();
            Assert.Single(gone);
            hit.Add(gone[0].i);
            Assert.Equal(Zone.Battlefield, Where(game, home));
        }
        Assert.Equal(2, hit.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlarggCastsTheCardFoundAndPutsTheRestOnTheBottom(bool cast)
    {
        // "{4}{R}, {T}: Reveal cards from the top of your library until you reveal a nonlegendary, nonland card with mana
        // value 3 or less. You may cast that card without paying its mana cost. Put all revealed cards not cast this way on
        // the bottom of your library in a random order."
        var game = Started(1, new EagerAgent(cast));
        var bear = Put(game, Bear(), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        var plargg = Put(game, Cards.Named("Plargg, Dean of Chaos // Augusta, Dean of Order"), 0);
        Flush(game);

        Activate(game, plargg);

        var library = game.State.Player(P0).Library;
        Assert.Equal(cast ? Zone.Battlefield : Zone.Library, Where(game, bear));
        HashSet<ObjectId> bottom = cast ? [forest] : [forest, bear];
        Assert.Equal(bottom, library.TakeLast(bottom.Count).ToHashSet());
        Assert.NotEqual(forest, library[0]);
    }
}

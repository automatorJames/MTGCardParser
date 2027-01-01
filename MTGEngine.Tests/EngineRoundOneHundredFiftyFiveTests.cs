using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and fifty-five: creatures that crewed or saddled a permanent this turn as targets; pack
/// tactics; a die more with the lowest ignored; a player's two zones exchanged; and single lines — the cards in hand
/// plus one, counters kept off four kinds of permanent, spells with {X} that can't be cast, creature cards with flash.
/// "A deck can have up to seven" is deck construction and does nothing in play, and a companion is played by its other lines in a deck.
/// </summary>
public sealed class EngineRoundOneHundredFiftyFiveTests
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

    /// <summary>Exactly this mana: the colored symbols as written, the generic part colorless.</summary>
    static void Mana(Game game, string symbols, int player = 0)
    {
        var cost = ManaCost.Parse(symbols);
        foreach (var (color, amount) in cost.Colored)
            game.Emit(new ManaAdded(new PlayerId(player), color, amount));
        if (cost.Generic + cost.Colorless > 0)
            game.Emit(new ManaAdded(new PlayerId(player), null, cost.Generic + cost.Colorless));
    }

    static ObjectId[] Lands(Game game, string name, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(name), player)).ToArray();

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = CastOnly(game, card);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanActivate(Game game, ObjectId source, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static CardDefinition Courser => Cards.Vanilla("Courser", "{2}{G}", 3, 3);

    static int Pool(Game game) => game.State.Player(P0).Pool.Total;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }
    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int Counters(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        Settle(game);
    }

    [Theory]
    [InlineData("Turtle", 2)]
    [InlineData("Bear", 1)]
    public void TurtleVanRewardsTheCreatureThatCrewedIt(string type, int counters)
    {
        // "Whenever this Vehicle attacks, put a +1/+1 counter on target creature that crewed it this turn. Then if that creature is a Mutant, Ninja, or Turtle, double the number of +1/+1 counters on it."
        var game = Started();
        var van = Put(game, Cards.Named("Turtle Van"), 0);
        var crew = Put(game, Bear("Crew", type), 0);
        var idle = Put(game, Bear(), 0);
        var theirs = Put(game, Cub, 1);
        game.Emit(new Crewed(crew, van));

        Attack(game, van);

        Assert.Equal(counters, Counters(game, crew));
        Assert.Equal(0, Counters(game, idle));
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void TurtleVanHasNoTargetWhenNothingCrewedIt()
    {
        var game = Started();
        var van = Put(game, Cards.Named("Turtle Van"), 0);
        var idle = Put(game, Bear(), 0);

        Attack(game, van);

        Assert.Equal(0, Counters(game, idle));
    }

    [Fact]
    public void GiantBeaverRewardsTheCreatureThatSaddledIt()
    {
        // "Whenever this creature attacks while saddled, put a +1/+1 counter on target creature that saddled it this turn."
        var game = Started();
        var beaver = Put(game, Cards.Named("Giant Beaver"), 0);
        var rider = Put(game, Courser, 0);
        var idle = Put(game, Bear(), 0);
        var theirs = Put(game, Cub, 1);
        game.Emit(new Crewed(rider, beaver, Saddle: true));
        game.Emit(new ChoiceRecorded(beaver, "SaddledTurn", game.State.Turn.ToString()));

        Attack(game, beaver);

        Assert.Equal(1, Counters(game, rider));
        Assert.Equal(0, Counters(game, idle));
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void SubterraneanSchoonersCrewExplores()
    {
        // "Whenever this Vehicle attacks, target creature that crewed it this turn explores."
        var game = Started();
        var schooner = Put(game, Cards.Named("Subterranean Schooner"), 0);
        var crew = Put(game, Bear(), 0);
        Put(game, Cub, 1);
        game.Emit(new Crewed(crew, schooner));
        var hand = Hand(game, P0);

        Attack(game, schooner);

        // The library is all Forests: the land goes to the hand, and no counter is put.
        Assert.Equal(hand + 1, Hand(game, P0));
        Assert.Equal(0, Counters(game, crew));
    }

    [Fact]
    public void GetawayCarReturnsItsCrewToTheHand()
    {
        // "Whenever this Vehicle attacks or blocks, return up to one target creature that crewed it this turn to its owner's hand."
        var game = Started();
        var car = Put(game, Cards.Named("Getaway Car"), 0);
        var crew = Put(game, Bear(), 0);
        var idle = Put(game, Bear(), 0);
        var theirs = Put(game, Cub, 1);
        game.Emit(new Crewed(crew, car));

        Attack(game, car);

        Assert.Equal(Zone.Hand, Where(game, crew));
        Assert.Equal(Zone.Battlefield, Where(game, idle));
        Assert.Equal(Zone.Battlefield, Where(game, theirs));
    }

    [Fact]
    public void GoldenArgosyExilesItsCrewUntilTheEndStep()
    {
        // "Whenever Golden Argosy attacks, exile each creature that crewed it this turn. Return them to the battlefield tapped under their owner's control at the beginning of the next end step."
        var game = Started();
        var argosy = Put(game, Cards.Named("Golden Argosy"), 0);
        var first = Put(game, Bear(), 0);
        var second = Put(game, Cub, 0);
        var idle = Put(game, Courser, 0);
        game.Emit(new Crewed(first, argosy));
        game.Emit(new Crewed(second, argosy));

        Attack(game, argosy);
        Assert.Equal(Zone.Exile, Where(game, first));
        Assert.Equal(Zone.Exile, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, idle));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (game.State.Object(first).Zone, game.State.Object(first).Tapped));
        Assert.Equal((Zone.Battlefield, true), (game.State.Object(second).Zone, game.State.Object(second).Tapped));
    }

    [Fact]
    public void WerewolfPackLeaderDrawsWhenThePackIsBigEnough()
    {
        // "Pack tactics — Whenever this creature attacks, if you attacked with creatures with total power 6 or greater this combat, draw a card."
        var alone = Started();
        var single = Put(alone, Cards.Named("Werewolf Pack Leader"), 0);
        var before = Hand(alone, P0);
        Attack(alone, single);
        Assert.Equal(before, Hand(alone, P0));

        var game = Started();
        var leader = Put(game, Cards.Named("Werewolf Pack Leader"), 0);
        var ox = Put(game, Ox, 0);
        before = Hand(game, P0);
        Attack(game, leader, ox);
        Assert.Equal(before + 1, Hand(game, P0));
    }

    [Fact]
    public void TargNarLeadsAPackOfSix()
    {
        // "Pack tactics — Whenever Targ Nar attacks, if you attacked with creatures with total power 6 or greater this combat, attacking creatures get +1/+0 until end of turn."
        var game = Started();
        var targ = Put(game, Cards.Named("Targ Nar, Demon-Fang Gnoll"), 0);
        var ox = Put(game, Ox, 0);
        var home = Put(game, Bear(), 0);

        Attack(game, targ, ox);

        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(targ)).Power);
        Assert.Equal(5, Characteristics.Of(game.State, game.State.Object(ox)).Power);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(home)).Power);

        var small = Started();
        var lone = Put(small, Cards.Named("Targ Nar, Demon-Fang Gnoll"), 0);
        var bear = Put(small, Bear(), 0);
        Attack(small, lone, bear);
        Assert.Equal(2, Characteristics.Of(small.State, small.State.Object(lone)).Power);
    }

    [Fact]
    public void TigerTribeHunterSacrificesForDamage()
    {
        // "Pack tactics — … you may sacrifice another creature. When you do, this creature deals damage equal to the sacrificed creature's power to target creature."
        var game = Started();
        var hunter = Put(game, Cards.Named("Tiger-Tribe Hunter"), 0);
        var fodder = Put(game, Courser, 0);
        var theirs = Put(game, Courser, 1);

        Attack(game, hunter, fodder);

        Assert.Equal(Zone.Graveyard, Where(game, fodder));
        Assert.Equal(Zone.Graveyard, Where(game, theirs));

        // Short of six power, nothing is offered.
        var small = Started();
        var lone = Put(small, Cards.Named("Tiger-Tribe Hunter"), 0);
        var kept = Put(small, Cub, 0);
        Attack(small, lone);
        Assert.Equal(Zone.Battlefield, Where(small, kept));
    }

    [Theory]
    [InlineData("Pixie Guide")]
    [InlineData("Barbarian Class")]
    public void AnAdvantageRollsOneMoreDieAndIgnoresTheLowest(string name)
    {
        // "If you would roll one or more dice, instead roll that many dice plus one and ignore the lowest roll."
        double Average(Game game, PlayerId roller)
        {
            var ctx = new EffectContext(game, roller, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            var sum = 0;
            for (var i = 0; i < 600; i++)
            {
                Interpreter.Execute(new RollDice(new PlayerSelector(PlayerKind.You), new Fixed(1), 20), ctx);
                Assert.InRange(game.LastDieRoll, 1, 20);
                sum += game.LastDieRoll;
            }
            return sum / 600.0;
        }

        var game = Started();
        Put(game, Cards.Named(name), 0);
        Assert.Equal(1, game.DiceIgnored(P0));
        Assert.Equal(0, game.DiceIgnored(P1));
        // One d20 averages 10.5; the higher of two, 13.825.
        Assert.InRange(Average(game, P0), 12.8, 14.8);
        Assert.InRange(Average(game, P1), 9.5, 11.5);

        Put(game, Cards.Named(name), 0);
        Assert.Equal(2, game.DiceIgnored(P0));
    }

    [Fact]
    public void MoralityShiftExchangesGraveyardAndLibrary()
    {
        // "Exchange your graveyard and library. Then shuffle your library."
        var game = Started();
        var buried = new[] { Put(game, Bear(), 0, Zone.Graveyard), Put(game, Cub, 0, Zone.Graveyard) };
        var library = game.State.Player(P0).Library;
        Assert.NotEmpty(library);
        Flush(game);
        Flush(game);

        var shift = Cast(game, Cards.Named("Morality Shift"));

        Assert.Equal(2, game.State.Player(P0).Library.Count);
        Assert.All(buried, x => Assert.Equal(Zone.Library, Where(game, x)));
        Assert.All(library, x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        Assert.Equal(Zone.Graveyard, Where(game, shift));
        // The opponent's zones are their own.
        Assert.Empty(game.State.Player(P1).Graveyard);
    }

    [Fact]
    public void HarnessInfinityExchangesHandAndGraveyard()
    {
        // "Exchange your hand and graveyard. Exile Harness Infinity."
        var game = Started();
        var held = new[] { Put(game, Bear(), 0, Zone.Hand), Put(game, Bear(), 0, Zone.Hand) };
        var buried = new[] { Put(game, Cub, 0, Zone.Graveyard), Put(game, Cub, 0, Zone.Graveyard), Put(game, Cub, 0, Zone.Graveyard) };
        Flush(game);
        Flush(game);

        var harness = Cast(game, Cards.Named("Harness Infinity"));

        Assert.All(held, x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        Assert.All(buried, x => Assert.Equal(Zone.Hand, Where(game, x)));
        Assert.Equal(3, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, harness));
    }

    [Fact]
    public void MordenkainenExchangesHandAndLibrary()
    {
        // "[−10]: Exchange your hand and library, then shuffle. You get an emblem with "You have no maximum hand size.""
        var game = Started();
        var walker = Put(game, Cards.Named("Mordenkainen"), 0);
        game.Emit(new CountersChanged(walker, "loyalty", 10 - game.State.Object(walker).CountersOf("loyalty")));
        var held = new[] { Put(game, Bear(), 0, Zone.Hand), Put(game, Cub, 0, Zone.Hand) };
        var library = game.State.Player(P0).Library;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == walker && x.Index == 2), P0);
        Settle(game);

        Assert.Equal(library.Count, Hand(game, P0));
        Assert.Equal(2, game.State.Player(P0).Library.Count);
        Assert.All(held, x => Assert.Equal(Zone.Library, Where(game, x)));
        Assert.Single(game.State.Emblems);
    }

    [Fact]
    public void SeaGateRestorationDrawsTheHandPlusOne()
    {
        // "Draw cards equal to the number of cards in your hand plus one. You have no maximum hand size for the rest of the game."
        var game = Started();
        Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear(), 0, Zone.Hand);
        Flush(game);
        Flush(game);

        Cast(game, Cards.Named("Sea Gate Restoration // Sea Gate, Reborn"));

        Assert.Equal(2 + 3, Hand(game, P0));
    }

    [Fact]
    public void SolemnityKeepsCountersOffPermanents()
    {
        // "Counters can't be put on artifacts, creatures, enchantments, or lands."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Assert.Equal(1, Counters(game, bear));

        Put(game, Cards.Named("Solemnity"), 0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new CountersChanged(forest, "charge", 1));

        Assert.Equal(1, Counters(game, bear));
        Assert.Equal(0, game.State.Object(forest).CountersOf("charge"));
    }

    [Fact]
    public void SolemnityLetsPlaneswalkersHaveLoyalty()
    {
        var game = Started();
        Put(game, Cards.Named("Solemnity"), 0);
        var walker = Put(game, Cards.Named("Mordenkainen"), 0);
        var loyalty = game.State.Object(walker).CountersOf("loyalty");
        game.Emit(new CountersChanged(walker, "loyalty", 2));
        Assert.Equal(loyalty + 2, game.State.Object(walker).CountersOf("loyalty"));
    }

    [Fact]
    public void GaddockTeegStopsNoncreatureSpellsWithX()
    {
        // "Noncreature spells with {X} in their mana costs can't be cast."
        var control = Started();
        Put(control, Cub, 1);
        var free = Put(control, Cards.Named("Breakthrough"), 0, Zone.Hand);
        Flush(control);
        Assert.True(CanCast(control, free));

        var game = Started();
        Put(game, Cards.Named("Gaddock Teeg"), 1);
        Put(game, Cub, 1);
        var domination = Put(game, Cards.Named("Breakthrough"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        Flush(game);
        Assert.False(CanCast(game, domination));
        Assert.True(CanCast(game, bear));
    }

    [Fact]
    public void TeferisControllerCastsCreaturesAtAnyTime()
    {
        // "Creature cards you own that aren't on the battlefield have flash."
        var control = Started();
        var slow = Put(control, Bear(), 0, Zone.Hand);
        NextTurn(control, P1);
        Flush(control);
        Assert.False(CanCast(control, slow));

        var game = Started();
        Put(game, Cards.Named("Teferi, Mage of Zhalfir"), 0);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var theirs = Put(game, Bear(), 1, Zone.Hand);
        NextTurn(game, P1);
        Flush(game);
        Assert.True(CanCast(game, bear));

        // The opponent gets no flash from it.
        NextTurn(game, P0);
        Flush(game, 1);
        Assert.False(CanCast(game, theirs, P1));
    }

    [Fact]
    public void SevenDwarvesCountTheirFellows()
    {
        // "This creature gets +1/+1 for each other creature named Seven Dwarves you control. A deck can have up to seven cards named Seven Dwarves."
        var game = Started();
        var first = Put(game, Cards.Named("Seven Dwarves"), 0);
        Put(game, Cards.Named("Seven Dwarves"), 0);
        Put(game, Cards.Named("Seven Dwarves"), 0);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(first)).Power);
    }

    [Fact]
    public void ACompanionInTheDeckIsACreatureLikeAnyOther()
    {
        // "Companion — Each permanent card in your starting deck has mana value 2 or less." Lifelink.
        var game = Started();
        var lurrus = Put(game, Cards.Named("Lurrus of the Dream-Den"), 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(lurrus)).HasKeyword("Lifelink"));
        game.DealDamage(lurrus, TargetRef.Of(P1), 3, combat: true);
        Assert.Equal(23, game.State.Player(P0).Life);
    }

    [Fact]
    public void GhostwayReturnsEveryCreatureItExiled()
    {
        // "Exile each creature you control. Return those cards to the battlefield under their owner's control at the beginning of the next end step."
        var game = Started();
        var mine = new[] { Put(game, Bear(), 0), Put(game, Cub, 0), Put(game, Courser, 0) };
        var theirs = Put(game, Cub, 1);
        Flush(game);

        Cast(game, Cards.Named("Ghostway"));
        Assert.All(mine, x => Assert.Equal(Zone.Exile, Where(game, x)));
        Assert.Equal(Zone.Battlefield, Where(game, theirs));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.All(mine, x => Assert.Equal(Zone.Battlefield, Where(game, x)));
    }

    [Fact]
    public void ThatcherRevoltSacrificesAllThreeTokens()
    {
        // "Create three 1/1 red Human creature tokens with haste. Sacrifice those tokens at the beginning of the next end step."
        var game = Started();
        Flush(game);

        Cast(game, Cards.Named("Thatcher Revolt"));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.IsToken));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(0, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Fact]
    public void PackTacticsAddsUpTheAttackersPower()
    {
        // "Pack tactics — Whenever this creature attacks, if you attacked with creatures with total power 6 or greater this combat, this creature gains first strike until end of turn."
        var game = Started();
        var captain = Put(game, Cards.Named("Hobgoblin Captain"), 0);
        var courser = Put(game, Courser, 0);
        Attack(game, captain, courser);
        Assert.True(Characteristics.Of(game.State, game.State.Object(captain)).HasKeyword("FirstStrike"));

        // Three and two make five.
        var small = Started();
        var lone = Put(small, Cards.Named("Hobgoblin Captain"), 0);
        var bear = Put(small, Bear(), 0);
        Attack(small, lone, bear);
        Assert.False(Characteristics.Of(small.State, small.State.Object(lone)).HasKeyword("FirstStrike"));
    }

    [Fact]
    public void BoldwyrHeavyweightsGivesEachOpponentACreature()
    {
        // "When this creature enters, each opponent may search their library for a creature card and put it onto the battlefield. Then each player who searched their library this way shuffles."
        var game = Started(second: new EagerAgent());
        var found = Put(game, Bear(), 1, Zone.Library);
        var mine = Put(game, Cub, 0, Zone.Library);
        Flush(game);

        var heavyweights = Cast(game, Cards.Named("Boldwyr Heavyweights"));

        Assert.Equal(Zone.Battlefield, Where(game, found));
        Assert.Equal(P1, game.State.Object(found).Controller);
        Assert.Equal(Zone.Library, Where(game, mine));
        Assert.Equal(P0, game.State.Object(heavyweights).Controller);
    }

    [Fact]
    public void BoldwyrHeavyweightsStaysPutWhenNoCreatureIsFound()
    {
        // The opponent's library is all Plains: nothing enters, and the Heavyweights don't change sides.
        var game = Started(second: new EagerAgent());
        Flush(game);

        var heavyweights = Cast(game, Cards.Named("Boldwyr Heavyweights"));

        Assert.Equal(P0, game.State.Object(heavyweights).Controller);
        Assert.Single(game.Log.OfType<Triggered>());
        Assert.DoesNotContain(game.BattlefieldOf(1), x => x.Card.IsCreature);
    }

    [Fact]
    public void GideonsEmblemKeepsItsOwnerInTheGameWhileAGideonStays()
    {
        // "[0]: You get an emblem with "As long as you control a Gideon planeswalker, you can't lose the game and your opponents can't win the game.""
        var game = Started();
        var gideon = Put(game, Cards.Named("Gideon of the Trials"), 0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == gideon && x.Index == 2), P0);
        Settle(game);
        Assert.Single(game.State.Emblems);
        Assert.Empty(game.Log.OfType<EffectSkipped>());

        game.Emit(new LifeChanged(P0, -30, "test"));
        game.CheckStateAndTriggers();
        Assert.False(game.P0().Lost);
        game.Win(P1);
        Assert.False(game.P0().Lost);

        // Without a Gideon the emblem says nothing.
        game.Destroy(gideon);
        game.CheckStateAndTriggers();
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void TheRoundsCardsAreExecutable()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Barbarian Class", "Gaddock Teeg", "Getaway Car", "Giant Beaver", "Golden Argosy", "Gyruda, Doom of Depths", "Harness Infinity", "Jegantha, the Wellspring",
                     "Kaheera, the Orphanguard", "Keruga, the Macrosage", "Lurrus of the Dream-Den", "Lutri, the Spellchaser", "Morality Shift", "Mordenkainen", "Pixie Guide",
                     "Sea Gate Restoration // Sea Gate, Reborn", "Seven Dwarves", "Solemnity", "Subterranean Schooner", "Targ Nar, Demon-Fang Gnoll", "Teferi, Mage of Zhalfir",
                     "Tiger-Tribe Hunter", "Turtle Van", "Umori, the Collector", "Werewolf Pack Leader", "Yorion, Sky Nomad", "Zirda, the Dawnwaker",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}

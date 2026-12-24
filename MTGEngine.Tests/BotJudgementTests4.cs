using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// What the duel service's bot got wrong with the blue and black Duskmourn draft decks in games against itself: which land to play and to
/// find, what to give up for a cost, a plan dropped too soon. Each a state it must judge right and, with the switch off, wrong again.
/// </summary>
public sealed class BotJudgementTests4
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The duel service's bot, with fewer rollouts.</summary>
    static SearchAgent Bot(int seed, Func<SearchOptions, SearchOptions> with = null)
    {
        var options = new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true);
        return new SearchAgent(new HeuristicAgent(seed, restrain: true), with?.Invoke(options) ?? options);
    }

    /// <summary>A game with empty hands, the first player's third turn, its creatures able to attack.</summary>
    static Game Board(params (string Card, PlayerId Owner, Zone Zone)[] cards) => Board(new PassiveAgent(), cards);

    /// <summary>What a player was asked, and, of a search, every plan it weighed and how often the best of them was played out against the most.</summary>
    sealed class Asked(IDecisionMaker inner) : IGameDecisionMaker
    {
        public List<string> Prompts { get; } = [];
        public List<string> Plans { get; } = [];
        public int Passed { get; private set; }
        public List<string> Taken { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Prompts.Add(decision.Prompt);
            return inner.Decide(state, decision);
        }

        public DecisionResponse Decide(Game game, Decision decision)
        {
            Prompts.Add(decision.Prompt);
            if (inner is not SearchAgent search)
                return inner.Decide(game.State, decision);
            if (decision is ChooseAction choose)
                Plans.AddRange(search.Plans(game, choose).Select(x => x.Describe(game.State, choose.Options)));
            var before = search.LastSearch;
            var response = search.Decide(game, decision);
            if (!ReferenceEquals(before, search.LastSearch) && search.LastSearch.Count > 0)
                Taken.Add($"{game.State.Step} {search.LastTaken}");
            if (!ReferenceEquals(before, search.LastSearch) && search.LastSearch.Count > 0 && search.LastSearch[0].Rollouts < search.LastSearch.Max(x => x.Rollouts))
                Passed++;
            return response;
        }
    }

    static Game Board(IDecisionMaker first, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 20), (Cards.Basic("Swamp"), 20));
        var game = GameExtensions.Started(deck, deck, first, new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var (card, owner, zone) in cards)
            Put(game, Named(card), owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static ObjectId The(Game game, string name) => game.State.Objects.Values.Single(x => x.Card.Name.StartsWith(name)).Id;

    static ImmutableList<LegalAction> At(Game game, Step step)
    {
        game.Emit(new StepBegan(step, P0));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0);
    }

    /// <summary>The names of the lands it weighs playing.</summary>
    static List<string> Lands(Game game, bool wise)
    {
        var options = At(game, Step.Main1);
        return Bot(1, x => x with { WiseLands = wise }).Plans(game, new ChooseAction(P0, options)).Select(p => options[p.Action]).OfType<PlayLand>().Select(x => game.State.Object(x.Card).Card.Name).Order().ToList();
    }

    static (string, PlayerId, Zone)[] Hand(params string[] cards) => cards.Select(x => (x, P0, Zone.Hand)).ToArray();
    static (string, PlayerId, Zone)[] Out(params string[] cards) => cards.Select(x => (x, P0, Zone.Battlefield)).ToArray();

    static string Found(Game game, HeuristicAgent agent, params string[] among)
    {
        var library = among.Select(x => TargetRef.Of(Put(game, Named(x), P0, Zone.Library))).ToImmutableList();
        return game.State.Object(agent.Decide(game.State, new ChooseTargets(P0, "Search: choose cards", library, 0, 1)).Targets.Single().Object.Value).Card.Name;
    }

    // A third Island went down on turn 6 (36% for the Swamp, 43% for the Island) with black cards in hand and no Swamp out.
    [Fact]
    public void The_land_played_is_one_the_hand_needs()
    {
        Game Third() => Board([.. Out("Island", "Island"), .. Hand("Island", "Swamp", "Osseous Sticktwister", "Final Vengeance", "Get Out")]);
        Assert.Equal(["Island", "Swamp"], Lands(Third(), wise: false));
        Assert.Equal(["Swamp"], Lands(Third(), wise: true));
        // Two black sources wanted: "makes black already" isn't enough for Murder's {1}{B}{B}.
        Assert.Equal(["Swamp"], Lands(Board([.. Out("Island", "Swamp"), .. Hand("Island", "Swamp", "Murder")]), wise: true));
    }

    // Terramorphic Expanse and the lands that enter tapped were played by chance, mostly on turns that wanted the mana.
    [Fact]
    public void A_land_that_enters_tapped_is_played_on_a_turn_with_nothing_else_to_do()
    {
        Assert.Equal(["Terramorphic Expanse"], Lands(Board([.. Out("Plains"), .. Hand("Plains", "Terramorphic Expanse", "Shroudstomper")]), wise: true));
        Assert.Equal(["Raucous Carnival"], Lands(Board([.. Out("Plains"), .. Hand("Plains", "Raucous Carnival", "Shroudstomper")]), wise: true));
        // Fear of Surveillance ({1}{W}) can be cast with the Plains now.
        Assert.Equal(["Plains"], Lands(Board([.. Out("Plains"), .. Hand("Plains", "Raucous Carnival", "Fear of Surveillance")]), wise: true));
        Assert.Equal(["Plains"], Lands(Board([.. Out("Plains"), .. Hand("Plains", "Terramorphic Expanse", "Fear of Surveillance")]), wise: true));
    }

    // Terramorphic Expanse found a fifth Swamp beside one Plains, with Shroudstomper ({3}{W}{W}{B}{B}) and Ghostly Dancers ({3}{W}{W}) in hand.
    [Fact]
    public void The_land_found_is_one_the_hand_needs()
    {
        string Fetched(int seed, bool wise) => Found(Board([.. Out("Swamp", "Swamp", "Swamp", "Swamp", "Plains"), .. Hand("Shroudstomper", "Ghostly Dancers")]), new HeuristicAgent(seed, wiseLands: wise), "Swamp", "Plains", "Swamp");
        Assert.All(Enumerable.Range(1, 12), seed => Assert.Equal("Plains", Fetched(seed, true)));
        Assert.Contains(Enumerable.Range(1, 12), seed => Fetched(seed, false) == "Swamp");
    }

    // Final Vengeance took Sporogenic Infection for its cost, not Disturbing Mirth, whose sacrifice manifests dread.
    [Fact]
    public void What_brings_something_back_is_sacrificed_first()
    {
        string Given(int seed, bool wise)
        {
            var game = Board(Out("Disturbing Mirth", "Sporogenic Infection", "Osseous Sticktwister"));
            var all = game.State.Battlefield.Where(x => !x.Card.IsLand).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            return game.State.Object(new HeuristicAgent(seed, wiseCosts: wise).Decide(game.State, new ChooseTargets(P0, "Sacrifice", all, 1, 1)).Targets.Single().Object.Value).Card.Name;
        }
        Assert.All(Enumerable.Range(1, 12), seed => Assert.Equal("Disturbing Mirth", Given(seed, true)));
        Assert.Contains(Enumerable.Range(1, 12), seed => Given(seed, false) != "Disturbing Mirth");
    }

    // Betrayer's Bargain ("sacrifice a creature or enchantment or pay {2}") chose by chance: {2} paid beside a Mirth that had drawn its cards.
    [Fact]
    public void An_additional_cost_is_a_sacrifice_only_when_little_is_missed()
    {
        int Paid(int seed, bool wise, params string[] board) => new HeuristicAgent(seed, wiseCosts: wise).Decide(Board(Out(board)).State, new ChooseOne(P0, "Choose an additional cost", ["Sacrifice", "Pay {2}"])).Index;
        Assert.All(Enumerable.Range(1, 12), seed => Assert.Equal(0, Paid(seed, true, "Disturbing Mirth", "Osseous Sticktwister")));
        Assert.All(Enumerable.Range(1, 12), seed => Assert.Equal(1, Paid(seed, true, "Shroudstomper", "Osseous Sticktwister")));
        Assert.Equal(2, Enumerable.Range(1, 12).Select(seed => Paid(seed, false, "Shroudstomper")).Distinct().Count());
    }

    // Irreverent Gremlin's "you may discard a card. If you do, draw a card" took Derelict Attic (draw two), its only card.
    [Fact]
    public void A_card_worth_keeping_isnt_discarded_for_another()
    {
        bool Discards(bool wise, int lands, params string[] hand)
        {
            var game = Board([.. Enumerable.Repeat(("Swamp", P0, Zone.Battlefield), lands), .. Out("Irreverent Gremlin"), .. Hand(hand)]);
            return new HeuristicAgent(1, wiseCosts: wise).Decide(game.State, new YesNo(P0, "You may: Whenever another creature you control with power 2 or less enters, you may discard a card. if you do, draw a card. do this only once each turn") { Source = The(game, "Irreverent Gremlin") }).Yes;
        }
        Assert.True(Discards(false, 5, "Derelict Attic // Widow's Walk"));
        Assert.False(Discards(true, 5, "Derelict Attic // Widow's Walk"));
        Assert.True(Discards(true, 7, "Derelict Attic // Widow's Walk", "Swamp"));
    }

    // Cathartic Parting's "you may shuffle up to four target cards from your graveyard into your library" was answered by the card on top of
    // the library, Ponder's rule: no with nine cards left in it.
    [Fact]
    public void Cards_go_back_into_a_library_that_is_running_out()
    {
        bool Shuffles(bool wise)
        {
            var game = Board(Out("Swamp"));
            foreach (var card in game.State.Player(P0).Library.Skip(8).ToList())
                game.MoveToZone(card, Zone.Graveyard);
            return new HeuristicAgent(1, wiseCosts: wise).Decide(game.State, new YesNo(P0, "You may shuffle up to four target cards from your graveyard into your library?")).Yes;
        }
        Assert.False(Shuffles(false));
        Assert.True(Shuffles(true));
    }

    // A second Unable to Scream went on the 0/2 the first was on.
    [Fact]
    public void An_aura_isnt_put_on_a_creature_that_has_nothing_left()
    {
        List<string> Aims(bool pinned, params string[] theirs)
        {
            var asked = new Asked(Bot(1, x => x with { Pinned = pinned }));
            var game = Board(asked, [.. Out("Island", "Island", "Island"), .. Hand("Unable to Scream"), .. theirs.Select(x => (x, P1, Zone.Battlefield))]);
            game.Emit(new Attached(Put(game, Named("Unable to Scream"), P0), The(game, theirs[0])));
            game.PlayTurn(P0);
            return asked.Plans;
        }
        Assert.Contains("cast Unable to Scream at Osseous Sticktwister", Aims(false, "Osseous Sticktwister", "Vicious Clown"));
        Assert.DoesNotContain("cast Unable to Scream at Osseous Sticktwister", Aims(true, "Osseous Sticktwister", "Vicious Clown"));
        Assert.Contains(Aims(true, "Osseous Sticktwister", "Vicious Clown"), x => x.StartsWith("cast Unable to Scream"));
        Assert.DoesNotContain(Aims(true, "Osseous Sticktwister"), x => x.StartsWith("cast Unable to Scream"));
    }

    // Cadaver Lab ("when you unlock this door, return target creature card from your graveyard to your hand") was cast on the second turn.
    [Theory, InlineData(1), InlineData(2), InlineData(3)]
    public void A_room_that_returns_a_creature_card_waits_for_one(int seed)
    {
        bool Cast(bool returns, params (string, PlayerId, Zone)[] graveyard)
        {
            var game = Board(Bot(seed, x => x with { Returns = returns }), [.. Out("Swamp"), .. Hand("Defiled Crypt // Cadaver Lab"), .. graveyard]);
            game.PlayTurn(P0);
            return game.State.Battlefield.Any(x => x.Card.Name.Contains("Cadaver Lab"));
        }
        Assert.True(Cast(false));
        Assert.False(Cast(true));
        Assert.True(Cast(true, ("Osseous Sticktwister", P0, Zone.Graveyard)));
    }

    // Equip {3} of Cursed Windbreaker ("equipped creature has flying") was paid to put it on Fear of Infinity, a flier, with Get Out
    // and Twist Reality in hand.
    [Fact]
    public void Nothing_is_paid_to_give_a_creature_what_it_has()
    {
        List<string> Aims(bool gives, string equipment, params string[] mine)
        {
            var asked = new Asked(Bot(1, x => x with { Gives = gives }));
            Board(asked, [.. Out("Island", "Island", "Island", "Island", equipment), .. Out(mine)]).PlayTurn(P0);
            return asked.Plans.Where(x => x.StartsWith($"activate {equipment}")).Distinct().Order().ToList();
        }
        Assert.Equal(["activate Cursed Windbreaker at Fear of Infinity", "activate Cursed Windbreaker at Fear of Isolation"], Aims(false, "Cursed Windbreaker", "Fear of Infinity", "Fear of Isolation"));
        Assert.Empty(Aims(true, "Cursed Windbreaker", "Fear of Infinity", "Fear of Isolation"));
        Assert.Empty(Aims(true, "Cursed Windbreaker", "Fear of Infinity"));
        Assert.Equal(["activate Cursed Windbreaker at Osseous Sticktwister"], Aims(true, "Cursed Windbreaker", "Fear of Infinity", "Osseous Sticktwister"));
        // +1/+1 is something for a flier too.
        Assert.Contains("activate Glimmerlight at Fear of Infinity", Aims(true, "Glimmerlight", "Fear of Infinity", "Fear of Isolation"));
    }

    // The same of an aura and of a spell. Air Bladder says more besides, and Horrid Vigor gives deathtouch and indestructible.
    [Theory, InlineData("Flight", true), InlineData("Lifelink", true), InlineData("Battle Mastery", false), InlineData("Air Bladder", false), InlineData("Horrid Vigor", false)]
    public void A_keyword_a_creature_has_is_nothing_to_it(string card, bool nothing)
    {
        var game = Board([.. Out("Fear of Infinity", "Vicious Clown"), .. Hand(card)]);
        var spell = The(game, card);
        var slot = game.State.Object(spell).Card.Abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().FirstOrDefault(x => x.Quantifier == Quantifier.Target);
        bool Nothing(string on) => TargetIntent.GivesNothing(game.State, new ChooseTargets(P0, "Choose a target", [], 1, 1, spell, slot), TargetRef.Of(The(game, on)));
        Assert.Equal(nothing, Nothing("Fear of Infinity"));
        Assert.False(Nothing("Vicious Clown"));
    }

    /// <summary>What it did with each of its turn's searches, by the step, in as many games as seeds, Defiled Crypt // Cadaver Lab out with its doors locked.</summary>
    static List<string> Taken(Func<SearchOptions, SearchOptions> with, int seeds, params (string, PlayerId, Zone)[] cards) => Enumerable.Range(1, seeds).SelectMany(seed =>
    {
        var asked = new Asked(Bot(seed, x => with(x with { Rollouts = 24 })));
        var game = Board(asked, [.. cards, .. Hand("Defiled Crypt // Cadaver Lab")]);
        game.MoveToZone(The(game, "Defiled Crypt"), Zone.Battlefield, P0);
        game.PlayTurn(P0);
        return asked.Taken;
    }).ToList();

    // Defiled Crypt was unlocked before combat with Get Out and Twist Reality in hand: passing scored the same to the last digit, for after
    // it the rollouts' player unlocks it in the second main phase each time.
    [Fact]
    public void A_door_is_opened_after_combat()
    {
        List<string> Doors(bool open) => Taken(x => x with { Open = open }, 4, [.. Out("Swamp", "Swamp", "Island", "Island", "Fear of Infinity"), ("Vicious Clown", P1, Zone.Battlefield)]).Where(x => x.Contains("unlock")).ToList();
        Assert.Contains(Doors(false), x => x.StartsWith("Main1"));
        Assert.DoesNotContain(Doors(true), x => x.StartsWith("Main1"));
        Assert.Contains(Doors(true), x => x.StartsWith("Main2"));
    }

    // With the mana for one of them, a permanent now unless holding Twist Reality scored .15 better, though the rollouts countered the
    // opponent's next spell with it 59 times of 64 (42% against 30%).
    [Fact]
    public void Mana_is_kept_for_a_counterspell_that_will_be_cast()
    {
        (string, PlayerId, Zone)[] board = [.. Out("Island", "Island", "Swamp", "Swamp"), .. Hand("Twist Reality"),
            .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 6), .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Hand), 3)];
        var giants = new DeckModel([Cards.DeckOf("Giants", (Cards.Basic("Forest"), 17), (Cards.Named("Craw Wurm"), 12), (Cards.Named("Grizzly Bears"), 11))]);
        int Kept(bool used) => Taken(x => x with { Used = used, Decks = giants }, 6, board).Count(x => x == "Main2 pass");
        Assert.Equal((0, 6), (Kept(false), Kept(true)));
    }

    // Twist Reality, a counterspell "or manifest dread", waited for the opponent's turn whatever the board: at 9 life with 8 damage coming it was
    // never weighed as the blocker it makes (played to the end: 77% against 35%). Here four 6/4s are lethal but for one blocker.
    [Fact]
    public void A_counterspell_is_cast_for_its_other_mode_where_that_saves_the_game()
    {
        List<string> Cast(bool charms, int wurms) => Taken(x => x with { Charms = charms }, 3, [.. Out("Island", "Island", "Island"), .. Hand("Twist Reality"),
            .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Battlefield), wurms)]).Where(x => x.Contains("Twist Reality")).ToList();
        Assert.Empty(Cast(false, 4));
        Assert.Equal(3, Cast(true, 4).Count);
        // With an opponent about to cast 6/4s it's kept for them.
        var giants = new DeckModel([Cards.DeckOf("Giants", (Cards.Basic("Forest"), 17), (Cards.Named("Craw Wurm"), 12), (Cards.Named("Grizzly Bears"), 11))]);
        Assert.DoesNotContain(Taken(x => x with { Charms = true, Decks = giants }, 3, [.. Out("Island", "Island", "Island"), .. Hand("Twist Reality"),
            .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 6), .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Hand), 3)]), x => x.Contains("Twist Reality"));
    }

    // The general form: what its rules hold back in its own main phase is weighed too, and done where it's clearly better. Turn Inside Out ("when it
    // dies this turn, manifest dread") on a creature that Glassworks is about to kill is a creature for one mana, and was never weighed.
    [Fact]
    public void What_its_rules_hold_back_is_done_where_it_is_clearly_better()
    {
        (string, PlayerId, Zone)[] lethal = [.. Out("Island", "Island", "Island"), .. Hand("Twist Reality"), .. Enumerable.Repeat(("Craw Wurm", P1, Zone.Battlefield), 4)];
        Assert.Equal(3, Taken(x => x with { Handicap = true }, 3, lethal).Count(x => x.Contains("Twist Reality")));

        (string, PlayerId, Zone)[] dying = [.. Out("Mountain", "Mountain", "Mountain", "Mountain"), .. Hand("Glassworks // Shattered Yard", "Turn Inside Out"), ("Hill Giant", P1, Zone.Battlefield)];
        Assert.DoesNotContain(Taken(x => x, 3, dying), x => x.Contains("Turn Inside Out"));
        Assert.InRange(Taken(x => x with { Handicap = true }, 3, dying).Count(x => x.Contains("Turn Inside Out")), 2, 3);
    }

    // Ghostly Dancers' "return an enchantment card from your graveyard to your hand or unlock a locked door of a room you control" was
    // offered whole, and answered by chance, with no room out: twice in a game nothing came back.
    [Fact]
    public void Only_what_can_be_done_is_offered_of_a_choice()
    {
        var asked = new Asked(new HeuristicAgent(1));
        var game = Board(asked, [.. Out("Plains", "Plains", "Swamp", "Swamp", "Swamp"), ("Fear of Surveillance", P0, Zone.Graveyard), .. Hand("Ghostly Dancers")]);
        game.PlayTurn(P0);
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Ghostly Dancers");
        Assert.Equal(Zone.Hand, game.State.Object(The(game, "Fear of Surveillance")).Zone);
        Assert.DoesNotContain(asked.Prompts, x => x == "Choose one");
    }

    // The plans are halved as they're played out, and the winner's mean could end below that of a plan dropped on the way (.41 against .49):
    // that one is played on as well before the choice (off by default: nothing gained was measured).
    [Fact]
    public void A_plan_dropped_early_is_looked_at_again_when_it_stands_above_the_winner()
    {
        int Below(bool second) => Enumerable.Range(1, 5).AsParallel().WithDegreeOfParallelism(5).Sum(seed =>
        {
            var asked = new Asked(Bot(seed, x => x with { Second = second, Rollouts = 24 }));
            Board(asked, [.. Out("Island", "Swamp", "Swamp", "Mountain", "Mountain", "Osseous Sticktwister", "Clockwork Percussionist", "Vicious Clown"),
                .. Hand("Unable to Scream", "Cynical Loner", "Scorching Dragonfire", "Derelict Attic // Widow's Walk", "Murder"),
                ("Creeping Peeper", P1, Zone.Battlefield), ("Floodpits Drowner", P1, Zone.Battlefield), ("Fear of Isolation", P1, Zone.Battlefield)]).PlayTurn(P0);
            return asked.Passed;
        });
        Assert.InRange(Below(false), 1, 1000);
        Assert.Equal(0, Below(true));
    }

    // The user blocked with Spineseeker Centipede as with any 2/1, its land found; and attacked with a 2/2 into a 2/2: trade or let it through.
    [Fact]
    public void The_player_of_its_rollouts_takes_an_even_trade()
    {
        bool Blocks(string blocker, bool trades)
        {
            var game = Board(("Grizzly Bears", P1, Zone.Battlefield), (blocker, P0, Zone.Battlefield));
            game.Emit(new AttackersDeclared(P1, [The(game, "Grizzly Bears")]));
            return CombatPlans.Sensible(game.State, P0, trades: trades).Count > 0;
        }
        Assert.True(Blocks("Spineseeker Centipede", true));
        Assert.False(Blocks("Spineseeker Centipede", false));

        bool Attacks(bool trades, params string[] blockers)
        {
            var game = Board([.. Out("Runeclaw Bear"), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            return CombatPlans.SensibleAttack(game.State, P0, [The(game, "Runeclaw Bear")], pairs: trades, trades: trades).Count > 0;
        }
        Assert.True(Attacks(true, "Grizzly Bears"));
        Assert.False(Attacks(false, "Grizzly Bears"));
        Assert.False(Attacks(true, "Hill Giant"));

        // Two blockers keep an attacker home only where they gain by blocking together: Arabella attacks into one that trades with her, and into a second beside it.
        bool Sent(string attacker, bool trades, params string[] blockers)
        {
            var game = Board([.. Out(attacker), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            return CombatPlans.SensibleAttack(game.State, P0, [The(game, attacker)], pairs: true, trades: trades).Count > 0;
        }
        Assert.True(Sent("Arabella, Abandoned Doll", true, "Cynical Loner"));
        Assert.True(Sent("Arabella, Abandoned Doll", true, "Cynical Loner", "Grizzly Bears"));
        Assert.False(Sent("Arabella, Abandoned Doll", false, "Cynical Loner", "Grizzly Bears"));
        Assert.False(Sent("Hill Giant", true, "Grizzly Bears", "Grizzly Bears"));
    }

    // Fourteen cards left, then ten, five and one: the bot went on filling its graveyard and drew from an empty library, ahead on life.
    [Fact]
    public void A_library_counts_before_its_last_five_cards()
    {
        double Worth(int library, bool dwindling)
        {
            var game = Board();
            while (game.State.Player(P0).Library.Count > library)
                game.MoveToZone(game.State.Player(P0).Library[0], Zone.Exile);
            return MTGEngine.Agents.Evaluation.BoardEvaluator.Default.Seeing(true, true, dwindling: dwindling).WinProbability(game.State, P0);
        }
        Assert.Equal(Worth(14, false), Worth(10, false));
        Assert.True(Worth(14, true) > Worth(10, true) + 0.01);
        Assert.True(Worth(10, true) > Worth(6, true) + 0.05);
        Assert.Equal(Worth(33, false), Worth(33, true), 3);
        Assert.Equal(Worth(1, false), Worth(1, true), 6);
    }
}

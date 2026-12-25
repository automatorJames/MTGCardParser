using System.Collections.Immutable;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// A third reading of the Search bot's games against itself with the Duskmourn draft decks, those of red, green and white first:
/// what it got wrong, as it plays now and, with the switch off, as it did.
/// </summary>
public sealed class BotJudgementTests3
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
    static Game Board(IDecisionMaker first, IDecisionMaker second, string land, int lands, params (string Card, PlayerId Owner, Zone Zone)[] cards)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), second ?? new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var _ in Enumerable.Range(0, lands))
            Put(game, Cards.Basic(land), P0);
        foreach (var (card, owner, zone) in cards)
            Put(game, Named(card), owner, zone);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static ObjectId The(Game game, string name) => game.State.Objects.Values.Single(x => x.Card.Name.StartsWith(name)).Id;

    static int Count(int seeds, Func<int, bool> happens) => Enumerable.Range(1, seeds).AsParallel().WithDegreeOfParallelism(6).Count(happens);

    /// <summary>The creatures the first player's spells were aimed at, from there on.</summary>
    static List<string> Aimed(Game game, int from) =>
        game.Log.Skip(from).OfType<SpellCast>().Where(x => x.Item.Controller == P0).SelectMany(x => x.Item.Targets).Select(x => game.State.Object(x.Object.Value).Card.Name).ToList();

    /// <summary>Craw Wurm held down by the first player's Stay Hidden, Stay Silent, and a Hill Giant that isn't.</summary>
    static Game Held(IDecisionMaker bot, params (string, PlayerId, Zone)[] more)
    {
        var game = Board(bot, null, "Island", 4, [("Craw Wurm", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), .. more]);
        var aura = Put(game, Named("Stay Hidden, Stay Silent"), P0);
        game.Emit(new Attached(aura, The(game, "Craw Wurm")));
        game.Emit(new Tapped(The(game, "Craw Wurm")));
        return game;
    }

    // Vanish from Sight and Unable to Scream went to a creature Stay Hidden, Stay Silent held down already (three games of the first
    // ten read), which the evaluation took for as good as any, the damage it would never deal included.
    [Theory]
    [InlineData("Unable to Scream"), InlineData("Vanish from Sight")]
    public void Removal_goes_to_a_creature_that_isnt_held_down(string removal)
    {
        int Taken(bool held) => Count(10, seed =>
        {
            var game = Held(Bot(seed, x => x with { Held = held }), (removal, P0, Zone.Hand));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains("Hill Giant");
        });
        Assert.Equal(10, Taken(true));
        Assert.Equal(0, Taken(false));
    }

    // Patchwork Beastie can't attack or block until there is delirium: four removal spells of the first set of games went to it early on.
    [Fact]
    public void Removal_isnt_spent_on_a_creature_that_can_do_nothing_yet()
    {
        int Wasted(bool held) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Held = held }), null, "Island", 3, ("Unable to Scream", P0, Zone.Hand), ("Patchwork Beastie", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains("Patchwork Beastie");
        });
        Assert.Equal(0, Wasted(true));
        Assert.True(Wasted(false) > 0);
    }

    [Fact]
    public void What_a_creature_held_down_is_still_worth()
    {
        double Share(Game game, string name) => Standing.Share(game.State, game.State.Object(The(game, name)), Characteristics.Of(game.State, game.State.Object(The(game, name))));
        var held = Held(null);
        Assert.Equal(0.15, Share(held, "Craw Wurm"));
        Assert.Equal(1, Share(held, "Hill Giant"));
        // Merely tapped, all of it; stunned, less for longer.
        held.Emit(new Tapped(The(held, "Hill Giant")));
        Assert.Equal(1, Share(held, "Hill Giant"));
        held.Emit(new CountersChanged(The(held, "Hill Giant"), "stun", 2));
        Assert.Equal(0.55, Share(held, "Hill Giant"), 6);
        // Unable to Scream leaves a 0/2 without abilities.
        var screamer = Put(held, Named("Unable to Scream"), P0);
        held.Emit(new CountersChanged(The(held, "Hill Giant"), "stun", -2));
        held.Emit(new Attached(screamer, The(held, "Hill Giant")));
        Assert.Equal(0.35, Share(held, "Hill Giant"));
        // With delirium Patchwork Beastie is all it says it is.
        var beastie = Board(null, null, "Forest", 1, ("Patchwork Beastie", P1, Zone.Battlefield));
        Assert.Equal(0.35, Share(beastie, "Patchwork"));
        foreach (var card in new[] { "Forest", "Grizzly Bears", "Lightning Bolt", "Unable to Scream" })
            Put(beastie, Named(card), P1, Zone.Graveyard);
        Assert.Equal(1, Share(beastie, "Patchwork"));
        // A learned model's numbers stay as they were made: only the standard evaluation is told.
        Assert.True(BoardEvaluator.Default.Seeing(true, true) is { Held: true, Exiled: true });
        Assert.False(BoardEvaluator.Default.Held);
    }

    // Painter's Studio, "exile the top two cards of your library. You may play them until the end of your next turn", was passed over
    // turn after turn by a deck short of cards: in exile they counted for nothing.
    [Fact]
    public void Cards_it_may_play_from_exile_count_as_cards()
    {
        int Opened(bool exiled) => Count(10, seed =>
        {
            var game = Board(Bot(seed, x => x with { Exiled = exiled }), null, "Mountain", 3, ("Painter's Studio // Defaced Gallery", P0, Zone.Hand), ("Ragged Playmate", P0, Zone.Hand));
            foreach (var _ in Enumerable.Range(0, 60))
                Put(game, Named("Raging Goblin"), P0, Zone.Library);
            game.PlayTurn(P0);
            return game.State.PermissionList.Any(x => x.Player == P0);
        });
        var (with, without) = (Opened(true), Opened(false));
        Assert.True(with > without, $"{with} against {without}");
    }

    /// <summary>Attacks with everything, and leaves the rest to the bot.</summary>
    sealed class Attacks(SearchAgent bot) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision) => decision switch
        {
            ChooseAttackers attackers => HeuristicAgent.AtPlaneswalkers(game.State, attackers, attackers.Candidates.ToList()),
            ChooseAction { Paying: null } choose when game.State.Step < Step.DeclareBlockers => DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority)),
            _ => bot.Decide(game, decision),
        };
    }

    /// <summary>Blocks the first attacker with the first creature it can.</summary>
    sealed class BlocksFirst : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseBlockers { LegalBlocks: [var block, ..] }
            ? new DecisionResponse(Blocks: [block]) : _rest.Decide(state, decision);
    }

    // Shrewd Storyteller, face down and blocked by a 2/2, would have won its fight turned up (.697 against .682 for passing) and wasn't:
    // the fallback, which seldom turns anything up, had its pass preferred within a margin.
    [Fact]
    public void A_creature_is_turned_up_to_win_its_fight()
    {
        int TurnedUp(bool reveals) => Count(20, seed =>
        {
            var game = Board(new Attacks(Bot(seed, x => x with { Reveals = reveals })), new BlocksFirst(), "Forest", 2, ("Plains", P0, Zone.Battlefield), ("Plains", P0, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            var hidden = Put(game, Named("Shrewd Storyteller"), P0);
            game.Emit(new SummoningSicknessCleared(P0));
            game.Emit(new ChoiceRecorded(hidden, "Manifested", "true"));
            game.Emit(new TurnedFace(hidden, FaceDown: true));
            game.PlayTurn(P0);
            return game.State.Object(hidden) is { Zone: Zone.Battlefield, FaceDown: false };
        });
        var (with, without) = (TurnedUp(true), TurnedUp(false));
        Assert.True(with >= 18 && with >= without, $"{with} against {without}");
    }

    // Five attackers against three blockers: all of them or none was the choice. With partial, some of them are tried too.
    [Fact]
    public void Some_of_many_attackers_is_an_attack()
    {
        var game = Board(null, null, "Forest", 1, ("Craw Wurm", P0, Zone.Battlefield), ("Hill Giant", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield),
            ("Grizzly Bears", P0, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        Assert.All(CombatPlans.Attacks(game.State, P0), x => Assert.True(x.Count is 0 or 1 or 2 or 5));
        var partial = CombatPlans.Attacks(game.State, P0, partial: true);
        Assert.Contains(partial, x => x.Count is 3 or 4);
        Assert.True(partial.Count <= 8);
    }

    // Six Gremlins with menace and Unsettling Twins against three blockers: all seven or none was the choice, and the Twins were lost for nothing.
    [Fact]
    public void The_one_that_would_be_blocked_and_killed_can_stay_home_from_a_big_attack()
    {
        var game = Board(null, null, "Forest", 1, [.. Enumerable.Repeat(("Irreverent Gremlin", P0, Zone.Battlefield), 6), ("Unsettling Twins", P0, Zone.Battlefield), ("Giant Growth", P0, Zone.Hand),
            ("Craw Wurm", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield)]);
        bool Kept(bool partial) => CombatPlans.Attacks(game.State, P0, partial: partial).Any(x => x.Count == 6 && !x.Contains(The(game, "Unsettling Twins")));
        Assert.False(Kept(false));
        Assert.True(Kept(true));
        Assert.True(CombatPlans.Attacks(game.State, P0, partial: true).Count <= 8);
    }

    // A Mountain manifested face down attacked in every plan, as a land does that is a creature only for the turn: keeping it home was never weighed.
    [Fact]
    public void A_land_lying_face_down_may_stay_home()
    {
        var game = Board(null, null, "Forest", 1, ("Craw Wurm", P0, Zone.Battlefield));
        var hidden = Put(game, Named("Mountain"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new ChoiceRecorded(hidden, "Manifested", "true"));
        game.Emit(new TurnedFace(hidden, FaceDown: true));
        var attacks = CombatPlans.Attacks(game.State, P0);
        Assert.Contains(attacks, x => x.Contains(hidden));
        Assert.Contains(attacks, x => x.Count == 0);
        Assert.Contains(attacks, x => x.Count == 1 && !x.Contains(hidden));
    }

    // Two Baseball Bats' triggers tapped the same blocker, and the other blocked.
    [Fact]
    public void Two_triggers_tap_two_blockers()
    {
        var game = Board(new Attacks(Bot(1)), null, "Forest", 1, ("Hill Giant", P0, Zone.Battlefield), ("Craw Wurm", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        foreach (var _ in Enumerable.Range(0, 2))
            game.Emit(new Attached(Put(game, Named("Baseball Bat"), P0), game.State.Objects.Values.Single(x => x.Card.Name == "Hill Giant").Id));
        game.PlayTurn(P0);
        Assert.True(game.State.Object(The(game, "Craw Wurm")).Tapped && game.State.Object(The(game, "Grizzly Bears")).Tapped);
    }

    // Winter's Intervention (2 damage) was kept turn after turn with a face-down 2/2 to kill, which was turned up a 5/4 and won: only
    // the 2/2 had counted. What it hides counts for some of what it will be, once the mana is there.
    [Fact]
    public void A_face_down_creature_is_more_than_a_vanilla_2_2()
    {
        double Unseen(string card, int lands)
        {
            var game = Board(null, null, "Forest", lands);
            var hidden = Put(game, Named(card), P0);
            game.Emit(new ChoiceRecorded(hidden, "Manifested", "true"));
            game.Emit(new TurnedFace(hidden, FaceDown: true));
            return Standing.Hidden(game.State, game.State.Object(hidden));
        }
        Assert.True(Unseen("Craw Wurm", 6) > Unseen("Craw Wurm", 4));
        Assert.True(Unseen("Craw Wurm", 4) > 0);
        Assert.Equal(0, Unseen("Craw Wurm", 2));
        Assert.Equal(0, Unseen("Raging Goblin", 6));
        Assert.Equal(0, Unseen("Forest", 6));
    }

    // Commune with Evil (one of the top four cards into the hand) took a Swamp over Ghostly Dancers with three lands in play and one in hand.
    [Theory]
    [InlineData(true, 1, "Hill Giant"), InlineData(false, 1, "Swamp"), InlineData(true, 0, "Swamp")]
    public void A_spell_is_picked_over_a_fifth_land(bool picks, int landsInHand, string taken)
    {
        var game = Board(new HeuristicAgent(1, restrain: true, picks: picks), null, "Swamp", 3, [("Grizzly Bears", P0, Zone.Hand), .. Enumerable.Repeat(("Swamp", P0, Zone.Hand), landsInHand)]);
        ObjectId[] top = [Put(game, Named("Swamp"), P0, Zone.Library), Put(game, Named("Hill Giant"), P0, Zone.Library)];
        var chosen = new HeuristicAgent(1, restrain: true, picks: picks).Decide(game.State, new ChooseTargets(P0, "Choose 1 to put into your hand", [.. top.Select(x => TargetRef.Of(x))], 1, 1));
        Assert.Equal(taken, game.State.Object(chosen.Targets.Single().Object.Value).Card.Name);
    }

    // Monstrous Emergence, damage equal to the power of a creature shown, was cast for 2 at a 3/3: how much it deals wasn't known. With
    // a creature big enough in hand it is a plan as before.
    [Theory]
    [InlineData("Grizzly Bears", 0), InlineData("Craw Wurm", 10)]
    public void Damage_by_a_creature_shown_is_known(string shown, int cast)
    {
        Assert.Equal(cast, Count(10, seed =>
        {
            var game = Board(Bot(seed), null, "Forest", 3, ("Monstrous Emergence", P0, Zone.Hand), (shown, P0, Zone.Hand), ("Hill Giant", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains("Hill Giant");
        }));
    }

    // Savior of the Small, a 3/4, attacked into two creatures that together kill it (.685 against .657 for staying home) and was double-blocked.
    [Fact]
    public void A_creature_isnt_sent_into_two_blockers_that_kill_it()
    {
        int Attacked(bool doubled) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Doubled = doubled }), new HeuristicAgent(seed), "Forest", 3, ("Savior of the Small", P0, Zone.Battlefield), ("Wall of Stone", P0, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        var (with, without) = (Attacked(true), Attacked(false));
        Assert.True(with < without, $"{with} against {without}");
        bool Offered(string attacker, params string[] blockers)
        {
            var game = Board(null, null, "Forest", 3, [(attacker, P0, Zone.Battlefield), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            return CombatPlans.OfferedToTwo(game.State, P0, The(game, attacker));
        }
        Assert.True(Offered("Hill Giant", "Grizzly Bears", "Grizzly Bears"));
        Assert.False(Offered("Hill Giant", "Grizzly Bears"));
        Assert.False(Offered("Craw Wurm", "Grizzly Bears", "Raging Goblin"));
    }

    /// <summary>Puts a card on the battlefield face down, manifested, able to attack.</summary>
    static ObjectId Manifested(Game game, string card, PlayerId owner)
    {
        var hidden = Put(game, Named(card), owner);
        game.Emit(new SummoningSicknessCleared(owner));
        game.Emit(new ChoiceRecorded(hidden, "Manifested", "true"));
        game.Emit(new TurnedFace(hidden, FaceDown: true));
        return hidden;
    }

    /// <summary>The steps of the turns played in which the event asked about happened, by turn and step.</summary>
    static List<string> When(Game game, Func<GameEvent, bool> what)
    {
        List<string> when = [];
        var (turn, step) = (0, "");
        foreach (var e in game.Log)
        {
            if (e is TurnBegan began)
                turn = began.Turn;
            if (e is StepBegan stepped)
                step = stepped.Step.ToString();
            if (what(e))
                when.Add($"{turn} {step}");
        }
        return when;
    }

    // The user's report: Spineseeker Centipede turned up in the first main phase, three lands tapped, then Oblivious Bookworm attacked alone.
    // Bookworm's end step asks whether anything was turned up this turn: then is soon enough.
    [Fact]
    public void A_creature_that_attacks_no_better_for_it_isnt_turned_up_before_the_attack()
    {
        List<string> Turned(bool unhurried) => Enumerable.Range(1, 16).SelectMany(seed =>
        {
            // (With Ganged the Centipede is worth no more turned up here, .697 against .698, and stays as it is.)
            var game = Board(Bot(seed, x => x with { Unhurried = unhurried }), null, "Forest", 4, ("Oblivious Bookworm", P0, Zone.Battlefield), ("Craw Wurm", P1, Zone.Battlefield));
            Manifested(game, "Spineseeker Centipede", P0);
            game.PlayTurn(P0);
            return When(game, e => e is TurnedFace { FaceDown: false });
        }).ToList();
        var (with, without) = (Turned(true), Turned(false));
        Assert.DoesNotContain(with, x => x.EndsWith("Main1") || x.EndsWith("BeginCombat") || x.EndsWith("Main2"));
        Assert.Contains(without, x => x.EndsWith("Main1") || x.EndsWith("BeginCombat") || x.EndsWith("Main2"));
        Assert.True(with.Count(x => x.EndsWith("End")) >= 12, string.Join(", ", with));
    }

    // What an ability makes that can't attack yet is made at the end of the opponent's turn; the mana is free until then.
    [Fact]
    public void A_token_is_made_at_the_end_of_the_opponents_turn()
    {
        List<string> Made(bool unhurried) => Enumerable.Range(1, 12).SelectMany(seed =>
        {
            var game = Board(Bot(seed, x => x with { Unhurried = unhurried }), null, "Plains", 3, ("Mobilization", P0, Zone.Battlefield));
            game.PlayTurn(P0);
            game.PlayTurn(P1);
            return When(game, e => e is ObjectCreated { Object.Card.IsToken: true });
        }).ToList();
        var (with, without) = (Made(true), Made(false));
        Assert.DoesNotContain(with, x => x.StartsWith("4 "));
        Assert.Contains(without, x => x.StartsWith("4 "));
        Assert.True(with.Count >= 10, string.Join(", ", with));
    }

    // What an opponent's face-down creature is, the bot can't know: whatever it hides, every plan scores the same (until it dies, and is seen).
    [Fact]
    public void An_opponents_face_down_card_changes_nothing_of_the_choice()
    {
        var list = Cards.DeckOf("B", [(Named("Grizzly Bears"), 8), (Named("Hill Giant"), 8), (Named("Craw Wurm"), 8), (Cards.Basic("Forest"), 16)]);
        string Judged(string hidden, int seed)
        {
            var bot = Bot(seed, x => x with { Decks = new DeckModel([list]) });
            var said = new List<string>();
            var game = Board(new Told(bot, said), null, "Mountain", 5, ("Lightning Bolt", P0, Zone.Hand), ("Grizzly Bears", P0, Zone.Hand), ("Hill Giant", P0, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            foreach (var _ in Enumerable.Range(0, 6))
                Put(game, Cards.Basic("Forest"), P1);
            Manifested(game, hidden, P1);
            game.PlayTurn(P0);
            return string.Join("\n", said);
        }
        foreach (var seed in Enumerable.Range(1, 6))
        {
            var bears = Judged("Grizzly Bears", seed);
            Assert.Contains("/", bears);
            Assert.Equal(bears, Judged("Craw Wurm", seed));
            Assert.Equal(bears, Judged("Forest", seed));
        }
    }

    /// <summary>Notes what the bot chose at each action, and what its search made of every plan.</summary>
    sealed class Told(SearchAgent bot, List<string> said) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = bot.Decide(game, decision);
            if (decision is ChooseAction { Paying: null } && game.State.Battlefield.Any(x => x.FaceDown))
                said.Add($"{game.State.Step} {response.Index}: {string.Join(" | ", bot.LastSearch.Select(x => $"{x.Plan} {x.WinChance:R}/{x.Rollouts}"))}");
            return response;
        }
    }

    // The user's report: Monstrous Emergence went to Ragged Playmate, a 2/2, and Arabella, a 1/3 whose every attack drains, lived.
    [Fact]
    public void Removal_goes_to_the_creature_worth_more_than_its_body()
    {
        int Taken(bool valued) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Valued = valued }), null, "Forest", 3, ("Monstrous Emergence", P0, Zone.Hand), ("Hill Giant", P0, Zone.Battlefield), ("Arabella, Abandoned Doll", P1, Zone.Battlefield), ("Ragged Playmate", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains("Arabella, Abandoned Doll");
        });
        var (with, without) = (Taken(true), Taken(false));
        Assert.True(with > without && with >= 6, $"{with} against {without}");
    }

    // Known by its card, and only where the card and its abilities are there to know it by.
    [Fact]
    public void What_a_creature_is_worth_over_its_body_is_known_by_its_card()
    {
        Assert.True(Worths.Extra(Named("Arabella, Abandoned Doll")) > 0.5);
        Assert.True(Worths.Extra(Named("Ragged Playmate")) < 0);
        Assert.Equal(0, Worths.Extra(Named("Grizzly Bears")));
        // What was learned only corrects: deathtouch isn't worth less than its body for the simple bot's playing it badly.
        Assert.True(Worths.Extra(Named("Flesh Burrower")) >= 0);
        var game = Board(null, null, "Forest", 1, ("Arabella, Abandoned Doll", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        double Worth(ObjectId id) => Spending.Worth(game.State, game.State.Object(id), standing: true, learned: true);
        Assert.True(Worth(The(game, "Arabella, Abandoned Doll")) > Worth(The(game, "Grizzly Bears")));
        var hidden = Manifested(game, "Arabella, Abandoned Doll", P1);
        Assert.Equal(Spending.Worth(game.State, game.State.Object(hidden), standing: true), Worth(hidden));
    }

    // Three 2/2s against four at home and 5 life were "dead in one turn", and any trade better than staying home.
    [Fact]
    public void A_clock_that_counts_blockers_doesnt_run_on_a_stalled_board()
    {
        double Clock(bool through, string[] mine, string[] theirs)
        {
            var game = Board(null, null, "Forest", 1, [.. mine.Select(x => (x, P0, Zone.Battlefield)), .. theirs.Select(x => (x, P1, Zone.Battlefield))]);
            game.Emit(new LifeChanged(P0, -15, "test"));
            var term = BoardEvaluator.Default.Terms.First(x => x.Name == "Clock");
            return term.Value(new BoardView(game.State, through: through), P1);
        }
        string[] three = ["Grizzly Bears", "Grizzly Bears", "Grizzly Bears"];
        Assert.Equal(2, Clock(false, [.. three, "Grizzly Bears"], three));
        Assert.Equal(0, Clock(true, [.. three, "Grizzly Bears"], three));
        Assert.True(Clock(true, ["Grizzly Bears"], three) > 0);
        Assert.True(Clock(true, three, ["Air Elemental"]) > 0);
    }

    // The user's turn 9 asked again: with the mana free, Unable to Scream went to a spent 2/2 and Cathartic Parting to a 1/1 token, 39% against 35% for passing.
    [Fact]
    public void Removal_for_any_creature_isnt_spent_on_next_to_nothing()
    {
        var overlords = new DeckModel([Cards.DeckOf("B", [(Named("Overlord of the Floodpits"), 6), (Named("Craw Wurm"), 6), (Named("Tunnel Surveyor"), 11), (Cards.Basic("Forest"), 17)])]);
        double Cost(string spell, string target, bool dear)
        {
            var game = Board(null, null, "Island", 3, [(spell, P0, Zone.Hand), ("Stay Hidden, Stay Silent", P0, Zone.Hand), (target, P1, Zone.Battlefield), .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 5)]);
            var card = game.State.Player(P0).Hand.First(x => game.State.Object(x).Card.Name == spell);
            return Spending.Cost(game.State, P0, new CastSpell(card), [TargetRef.Of(The(game, target))], overlords, dear: dear);
        }
        Assert.True(Cost("Unable to Scream", "Tunnel Surveyor", true) > 2 * Cost("Unable to Scream", "Tunnel Surveyor", false));
        Assert.Equal(0, Cost("Unable to Scream", "Overlord of the Floodpits", true));
        // Shuffling away an artifact or enchantment waits for one worth it: the deck's enchantment creature.
        Assert.Equal(0, Cost("Cathartic Parting", "Inquisitive Glimmer", false));
        Assert.True(Cost("Cathartic Parting", "Inquisitive Glimmer", true) > 1);

        int Spent(bool dear) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Dear = dear, Decks = overlords, Level = false }), null, "Island", 3, [("Unable to Scream", P0, Zone.Hand), ("Stay Hidden, Stay Silent", P0, Zone.Hand), ("Wall of Stone", P0, Zone.Battlefield),
                ("Tunnel Surveyor", P1, Zone.Battlefield), .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 5)]);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains("Tunnel Surveyor");
        });
        var (with, without) = (Spent(true), Spent(false));
        Assert.True(with <= 2 && without > with + 3, $"{with} against {without}");
    }

    /// <summary>Casts the card, or activates its first ability, once, in its second main phase or its first, and at what is named; every other choice is the heuristic agent's.</summary>
    sealed class Plays(string card, string at, bool spared, int seed, Step step) : IDecisionMaker
    {
        readonly HeuristicAgent _rest = new(seed, spared: spared);
        bool _done;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            bool Is(ObjectId id, string name) => state.Object(id)?.Card.Name == name;
            if (decision is ChooseAction { Paying: null } choose)
            {
                var index = _done || state.Step != step ? -1 : choose.Options.FindIndex(x => x is CastSpell cast && Is(cast.Card, card) || x is ActivateAbility ability && Is(ability.Source, card));
                _done |= index >= 0;
                return DecisionResponse.Choose(index >= 0 ? index : choose.Options.FindIndex(x => x is PassPriority));
            }
            return decision is ChooseTargets { Prompt: "Choose a target" } targets && targets.Candidates.Any(x => x.Object is { } id && Is(id, at))
                ? DecisionResponse.Of([targets.Candidates.First(x => x.Object is { } id && Is(id, at))]) : _rest.Decide(state, decision);
        }
    }

    /// <summary>What the first player gave up for the cost of a card played at something, in every one of twelve games.</summary>
    static List<string> GivenUp(string card, string at, bool spared, string land, int lands, Action<Game> set, Step step, params (string, PlayerId, Zone)[] cards) =>
        Enumerable.Range(1, 12).Select(seed =>
        {
            var game = Board(new Plays(card, at, spared, seed, step), null, land, lands, cards);
            set(game);
            var start = game.Log.Count;
            var names = game.State.Objects.Values.ToDictionary(x => x.Id, x => x.Card.Name);
            game.PlayTurn(P0);
            return game.Log.Skip(start).SkipWhile(x => x is not StepBegan { Step: Step.Main1 }).Select(x => x switch
            {
                Sacrificed gone => names.GetValueOrDefault(gone.Object, "a token"),
                ZoneMoved { From: Zone.Battlefield, To: Zone.Hand } back => names[back.Object],
                _ => null,
            }).FirstOrDefault(x => x is not null) ?? "nothing";
        }).Distinct().OrderBy(x => x).ToList();

    // The user's report: Arabella attacked, Broodspinner blocked her, and only then did the bot exile it with Trapped in the Screen.
    [Fact]
    public void What_removes_a_blocker_comes_before_the_attack()
    {
        int First(string blocker) => Count(12, seed =>
        {
            var game = Board(Bot(seed), new PassiveAgent(), "Plains", 3, ("Trapped in the Screen", P0, Zone.Hand), ("Arabella, Abandoned Doll", P0, Zone.Battlefield), (blocker, P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            var turn = game.Log.Skip(start).ToList();
            return turn.FindIndex(x => x is SpellCast) is >= 0 and var cast && turn.FindIndex(x => x is AttackersDeclared { Attackers.Count: > 0 }) is var attack && attack > cast;
        });
        Assert.Equal(12, First("Broodspinner"));
    }

    // The user's report: Piggy Bank attacked into Fear of Isolation, which blocked and was left with one toughness, and the bot, with Scorching Dragonfire and
    // the mana for it, passed its second main phase: an instant can wait, but the damage can't.
    [Fact]
    public void A_creature_damaged_this_turn_is_finished_this_turn()
    {
        Game Fought(int seed, int damage)
        {
            var game = Board(Bot(seed), new PassiveAgent(), "Mountain", 2, ("Scorching Dragonfire", P0, Zone.Hand), ("Craw Wurm", P1, Zone.Battlefield), ("Raging Goblin", P0, Zone.Battlefield));
            game.Emit(new StepBegan(Step.Main2, P0));
            if (damage > 0)
                game.Emit(new DamageDealt(The(game, "Raging Goblin"), TargetRef.Of(The(game, "Craw Wurm")), damage, false));
            return game;
        }
        bool Now(int damage) => Fought(1, damage) is var game && MTGEngine.Agents.Heuristics.Restraint.KillsOnlyNow(game.State, P0, new CastSpell(The(game, "Scorching Dragonfire")));
        Assert.False(Now(0));
        // One damage leaves the 6/4 with three toughness, just what the Dragonfire deals.
        Assert.True(Now(1));

        var cast = Count(12, seed =>
        {
            var game = Fought(seed, 1);
            var options = game.LegalActions(P0);
            return options[Bot(seed).Decide(game, new ChooseAction(P0, options)).Index] is CastSpell;
        });
        Assert.Equal(12, cast);
    }

    // The user's report: Veteran Survivor wore Baseball Bat, which taps a creature as it attacks, and stayed home from the one 2/2 that could block it.
    [Fact]
    public void A_blocker_the_attack_itself_taps_keeps_no_attacker_home()
    {
        Game Fight(IDecisionMaker first, bool worn, params string[] blockers)
        {
            var game = Board(first, new PassiveAgent(), "Plains", 5, [("Veteran Survivor", P0, Zone.Battlefield), ("Baseball Bat", P0, Zone.Battlefield), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            if (worn)
                On(game, "Baseball Bat", "Veteran Survivor");
            return game;
        }
        bool Offered(bool worn, params string[] blockers) => Fight(null, worn, blockers) is var game && CombatPlans.OfferedForLess(game.State, P0, The(game, "Veteran"));
        bool Sent(bool worn, params string[] blockers) => Fight(null, worn, blockers) is var game && CombatPlans.SensibleAttack(game.State, P0, [The(game, "Veteran")]).Count > 0;
        Assert.True(Offered(false, "Raging Goblin"));
        Assert.False(Offered(true, "Grizzly Bears"));
        Assert.True(Offered(true, "Grizzly Bears", "Grizzly Bears"));
        Assert.True(Sent(true, "Hill Giant"));
        Assert.False(Sent(false, "Hill Giant"));
        // It taps the worst of them, and the other still blocks.
        Assert.True(Sent(true, "Hill Giant", "Raging Goblin"));
        Assert.False(Sent(true, "Hill Giant", "Grizzly Bears"));

        Assert.Equal(12, Count(12, seed =>
        {
            var game = Fight(Bot(seed), true, "Grizzly Bears");
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0) && game.State.Player(P1).Life < 20;
        }));
    }

    // The user's report: Bashful Beastie, a 5/4 that manifests dread as it dies, attacked alone into an untapped Slavering Branchsnapper, a 7/6, without a trick,
    // in a game all but lost (2.4% against 2.0% for staying home).
    // (The judge here says how the game stands, and how much it likes the Beastie dead.)
    [Theory]
    [InlineData(0, 0.08, true), InlineData(-3.9, 0.2, true), InlineData(0, 0.8, false)]
    public void A_creature_isnt_fed_to_a_blocker_for_what_it_does_as_it_dies(double stands, double liking, bool home)
    {
        var judge = new BoardEvaluator([new("Beastie", 1, (view, player) => player != P0 ? 0 : stands + (view.State.Player(P0).Graveyard.Any(x => view.State.Object(x)?.Card.Name == "Bashful Beastie") ? liking : 0), "")], scale: 1);
        int Attacks(bool fed) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Fed = fed, Evaluator = judge }), new HeuristicAgent(seed), "Forest", 5, ("Bashful Beastie", P0, Zone.Battlefield), ("Slavering Branchsnapper", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        Assert.Equal((home ? 0 : 12, 12), (Attacks(true), Attacks(false)));
    }

    // The user's report: the Baseball Bat on one Flesh Burrower was about to tap the only creature that could block, and the other Burrower stayed home from it (98.6% with both, 97.9% with one).
    [Theory]
    [InlineData(1, true, false), InlineData(1, false, true), InlineData(2, true, true)]
    public void What_another_attacker_taps_is_no_blocker(int blockers, bool worn, bool offered)
    {
        var game = Board(null, null, "Plains", 5, [("Hill Giant", P0, Zone.Battlefield), ("Bashful Beastie", P0, Zone.Battlefield), ("Baseball Bat", P0, Zone.Battlefield), .. Enumerable.Repeat(("Slavering Branchsnapper", P1, Zone.Battlefield), blockers)]);
        if (worn)
            On(game, "Baseball Bat", "Hill Giant");
        var both = game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsCreature).Select(x => x.Id).ToList();
        Assert.Equal(offered, CombatPlans.StillOffered(game.State, P0, both, true, true, true, true)(The(game, "Bashful")));
    }

    // The user's report: Vengeful Possession took a creature for the turn, and it stayed home while Hand That Feeds attacked. It goes back at the end of the turn: no blocker to keep, no loss to fear.
    [Fact]
    public void A_creature_borrowed_for_the_turn_attacks_along()
    {
        (Game Game, ObjectId Taken) Taking(IDecisionMaker first, bool forGood, int turns = 0)
        {
            var game = Board(first, new PassiveAgent(), "Mountain", 2, ("Grizzly Bears", P0, Zone.Battlefield), ("Raging Goblin", P1, Zone.Battlefield), ("Slavering Branchsnapper", P1, Zone.Battlefield));
            var taken = The(game, "Raging Goblin");
            var it = game.State.Object(taken);
            game.Emit(new ControlEffectCreated(new ControlEffect(1, taken, it.ZoneChangeCount, P0, P1, ExpiresAfterTurn: forGood ? null : game.State.Turn + turns)));
            game.Emit(new ControlChanged(taken, P0));
            return (game, taken);
        }
        var (lent, goblin) = Taking(null, false);
        Assert.Equal([goblin], CombatPlans.Lent(lent.State, P0));
        Assert.Empty(CombatPlans.Lent(Taking(null, true).Game.State, P0));
        // It blocks nothing for them next turn, and attacks them.
        Assert.Equal(7 + 1, CombatPlans.SwingBack(lent.State, P0, [The(lent, "Grizzly")]));
        int Sent(bool with) => Count(6, seed =>
        {
            var (game, taken) = Taking(Bot(seed, x => x with { Lent = with }), false, turns: 1);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(taken));
        });
        Assert.Equal(6, Sent(true));
    }

    // Two games of the match of 2,000 with "kills" on threw here.
    [Fact]
    public void With_nobody_able_to_attack_no_equipment_wins()
    {
        var game = Board(null, null, "Plains", 5, ("Baseball Bat", P0, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
        // (Near enough to dead that a small attack could do it.)
        game.Emit(new LifeChanged(P1, -19, "test"));
        Assert.Null(CombatPlans.WinningBearer(game.State, P0, game.State.Object(The(game, "Baseball Bat"))));
    }

    // The user's report: Treeguard Duo ("when this creature enters, until end of turn, target creature you control gains vigilance and gets +X/+X") was cast after the attack, and pumped itself.
    [Fact]
    public void A_creature_that_pumps_an_attacker_as_it_enters_is_cast_before_the_attack() =>
        // Nobody blocks: 3 of Hill Giant's own and one for each of the two creatures.
        Assert.Equal(6, Count(6, seed =>
        {
            var game = Board(Bot(seed), new PassiveAgent(), "Forest", 5, ("Hill Giant", P0, Zone.Battlefield), ("Treeguard Duo", P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield));
            game.PlayTurn(P0);
            return game.State.Player(P1).Life == 15;
        }));

    // The user's report: Cache Grab, which can't change a combat, was cast once the attack was declared and before the blocks, and told the opponent the mana was no trick.
    [Fact]
    public void What_is_for_its_own_hand_only_waits_for_the_blocks()
    {
        bool Weighed(string land, string card, bool blocked)
        {
            var said = new List<bool>();
            var game = Board(new AskedAfterAttacking(blocked, said), new PassiveAgent(), land, 3, ("Hill Giant", P0, Zone.Battlefield), (card, P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield));
            game.PlayTurn(P0);
            return said.Single();
        }
        Assert.True(Weighed("Forest", "Cache Grab", false));
        Assert.False(Weighed("Forest", "Cache Grab", true));
        // What takes the blocker away is for the rollouts to weigh.
        Assert.True(Weighed("Mountain", "Lightning Bolt", true));
    }

    // The user's report: Ravine Raider, a 1/1 with "{1}{B}: this creature gets +1/+1", let a 1/1 through with two lands open (47.1% for no block, 46.5% for it; played out by good players the block won 13 points more, +-9.5).
    [Theory]
    [InlineData("Ravine Raider", "Brave-Kin Duo", 2, true)]
    [InlineData("Ravine Raider", "Brave-Kin Duo", 1, false)] // no mana for the pump
    [InlineData("Ravine Raider", "Grizzly Bears", 2, false)] // trades with it pumped, and dies for nothing without
    [InlineData("Ravine Raider", "Hill Giant", 6, false)]
    [InlineData("Brave-Kin Duo", "Brave-Kin Duo", 2, false)] // its ability isn't for itself, nor for combat
    public void A_block_its_own_pump_wins_is_made(string mine, string theirs, int lands, bool won)
    {
        Game Fight(IDecisionMaker first) => Board(first, new AttacksWithAll(), "Swamp", lands, (mine, P0, Zone.Battlefield), (theirs, P1, Zone.Battlefield));
        var game = Fight(null);
        ObjectId Of(PlayerId player) => game.State.Battlefield.Single(x => x.Controller == player && x.Card.IsCreature).Id;
        Assert.Equal(won, CombatPlans.WonByPumping(game.State, P0, [(Of(P0), Of(P1))]));
        if (won)
            Assert.Equal(6, Count(6, seed =>
            {
                var played = Fight(Bot(seed));
                var start = played.Log.Count;
                played.PlayTurn(P1);
                return played.Log.Skip(start).OfType<BlockersDeclared>().Any(x => x.Blocks.Count > 0);
            }));
    }

    // The user's report: five creatures against three blockers and the opponent at 1 life. The attack scored 100.0%, staying home 99.8%, and Fed kept them all home.
    // (Three turns looked ahead, for staying home to win as well, only later.)
    [Theory]
    [InlineData(1, true), InlineData(20, false)]
    public void An_attack_that_wins_however_it_is_blocked_is_made(int life, bool wins)
    {
        int All(bool finishes) => Count(8, seed =>
        {
            var game = Board(Bot(seed, x => x with { Finishes = finishes, Horizon = 3 }), new HeuristicAgent(seed), "Forest", 5,
                [.. Enumerable.Repeat(("Bashful Beastie", P0, Zone.Battlefield), 2), .. Enumerable.Repeat(("Grizzly Bears", P0, Zone.Battlefield), 2), .. Enumerable.Repeat(("Hill Giant", P1, Zone.Battlefield), 3)]);
            game.ChangeLife(P1, life - 20, "effect");
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count == 4);
        });
        Assert.Equal((wins ? 8 : 0, 0), (All(true), All(false)));
    }

    [Fact]
    public void What_counts_as_fed_to_a_blocker()
    {
        int Fed(string[] mine, string[] theirs, params string[] hand)
        {
            var game = Board(null, null, "Mountain", 3, [.. mine.Select(x => (x, P0, Zone.Battlefield)), .. theirs.Select(x => (x, P1, Zone.Battlefield)), .. hand.Select(x => (x, P0, Zone.Hand))]);
            return CombatPlans.Fed(game.State, P0, game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsCreature).Select(x => x.Id)).Count;
        }
        Assert.Equal(1, Fed(["Bashful Beastie"], ["Slavering Branchsnapper"]));
        // It lives, or takes the blocker with it.
        Assert.Equal(0, Fed(["Bashful Beastie"], ["Raging Goblin"]));
        Assert.Equal(0, Fed(["Hill Giant"], ["Hill Giant"]));
        // Two of them and one such blocker: one gets through.
        Assert.Equal(0, Fed(["Bashful Beastie", "Hill Giant"], ["Slavering Branchsnapper"]));
        Assert.Equal(2, Fed(["Bashful Beastie", "Hill Giant"], ["Slavering Branchsnapper", "Slavering Branchsnapper"]));
        // It can't be blocked by them.
        Assert.Equal(0, Fed(["Wind Drake"], ["Slavering Branchsnapper"]));
        // With a trick to cast the blocker has something to fear.
        Assert.Equal(0, Fed(["Bashful Beastie"], ["Slavering Branchsnapper"], "Scorching Dragonfire"));
    }

    // The user's report: Midnight Mayhem's three Gremlins, with menace and haste, stayed home from a lone 2/2, for it would have killed one: it couldn't
    // block any of them. Nor does one blocker stop a creature with menace that swings back.
    [Fact]
    public void One_blocker_keeps_no_creature_with_menace_home()
    {
        Game Fight(IDecisionMaker first, int wurms, PlayerId with) => Board(first, new PassiveAgent(), "Mountain", 5, [("Boggart Brute", with, Zone.Battlefield), .. Enumerable.Repeat(("Craw Wurm", with == P0 ? P1 : P0, Zone.Battlefield), wurms)]);
        bool Sent(int wurms) => Fight(null, wurms, P0) is var game && CombatPlans.SensibleAttack(game.State, P0, [The(game, "Boggart")]).Count > 0;
        bool Listed(int wurms) => CombatPlans.Attacks(Fight(null, wurms, P0).State, P0).Any(x => x.Count > 0);
        Assert.Equal((true, true, false, false), (Sent(1), Listed(1), Sent(2), Listed(2)));

        bool Dead(int wurms)
        {
            var game = Fight(null, wurms, P1);
            game.Emit(new LifeChanged(P0, -17, "test"));
            return CombatPlans.DeadOnTheSwingBack(game.State, P0, []);
        }
        Assert.Equal((true, true, false), (Dead(0), Dead(1), Dead(2)));

        Assert.Equal(12, Count(12, seed =>
        {
            var game = Board(Bot(seed), new HeuristicAgent(seed), "Mountain", 3, ("Plains", P0, Zone.Battlefield), ("Midnight Mayhem", P0, Zone.Hand), ("Grizzly Bears", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count == 3) && game.State.Player(P1).Life == 17;
        }));
    }

    static void On(Game game, string aura, string creature) => game.Emit(new Attached(The(game, aura), The(game, creature)));

    // Final Vengeance ("sacrifice a creature or enchantment") at Overlord of the Mistmoors, under Unable to Scream, took the Unable to Scream
    // that held Arabella, Abandoned Doll, which then won the game; the one on the Overlord was falling off anyway.
    [Fact]
    public void An_aura_that_holds_a_creature_down_isnt_given_up()
    {
        List<string> Given(bool spared) => GivenUp("Final Vengeance", "Hill Giant", spared, "Swamp", 1, game =>
        {
            On(game, "Unable to Scream", "Arabella, Abandoned Doll");
            On(game, "Stay Hidden, Stay Silent", "Hill Giant");
        }, Step.Main1, ("Final Vengeance", P0, Zone.Hand), ("Arabella, Abandoned Doll", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), ("Unable to Scream", P0, Zone.Battlefield), ("Stay Hidden, Stay Silent", P0, Zone.Battlefield));
        Assert.Equal(["Stay Hidden, Stay Silent"], Given(true));
        Assert.Contains("Unable to Scream", Given(false));
    }

    // Vengeful Possession's creature went back at the end of the turn, and Disturbing Mirth was what Final Vengeance took.
    [Fact]
    public void A_borrowed_creature_is_given_up_first()
    {
        List<string> Given(bool spared) => GivenUp("Final Vengeance", "Hill Giant", spared, "Swamp", 1, game =>
        {
            game.PlayTurn(P1);
            var borrowed = game.State.Object(The(game, "Craw Wurm"));
            game.Emit(new ControlEffectCreated(new ControlEffect(1, borrowed.Id, borrowed.ZoneChangeCount, P0, P1, ExpiresAfterTurn: game.State.Turn + 1)));
            game.Emit(new ControlChanged(borrowed.Id, P0));
        }, Step.Main2, ("Final Vengeance", P0, Zone.Hand), ("Craw Wurm", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), ("Disturbing Mirth", P0, Zone.Battlefield));
        Assert.Equal(["Craw Wurm"], Given(true));
        Assert.Equal(["Disturbing Mirth"], Given(false));
    }

    // Dissection Tools ("Equip—Sacrifice a creature") was aimed at Hand That Feeds and paid for with it.
    [Fact]
    public void What_an_ability_aims_at_isnt_given_up_for_it()
    {
        List<string> Given(bool spared) => GivenUp("Dissection Tools", "Grizzly Bears", spared, "Swamp", 1, _ => { }, Step.Main1,
            ("Dissection Tools", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Craw Wurm", P0, Zone.Battlefield));
        Assert.Equal(["Craw Wurm"], Given(true));
        Assert.Equal(["Grizzly Bears"], Given(false));
    }

    // The Swarmweaver was sacrificed before one of the Insects it made 2/2 with deathtouch, and they were 1/1 again.
    [Fact]
    public void What_strengthens_the_others_isnt_given_up()
    {
        List<string> Given(params string[] graveyard) => GivenUp("Final Vengeance", "Hill Giant", true, "Swamp", 1, _ => { }, Step.Main1, [("Final Vengeance", P0, Zone.Hand), ("Hill Giant", P1, Zone.Battlefield),
            ("The Swarmweaver", P0, Zone.Battlefield), .. graveyard.Select(x => (x, P0, Zone.Graveyard))]);
        Assert.Equal(["a token"], Given("Craw Wurm", "Pacifism", "Lightning Bolt", "Plains"));
        Assert.Equal(["a token"], Given());
    }

    // Fear of Isolation ("return a permanent you control to its owner's hand") took a Glimmer token, twice, with a tapped land there to play again.
    [Fact]
    public void A_land_to_play_again_is_returned_before_a_token()
    {
        List<string> Given(bool spared) => GivenUp("Fear of Isolation", null, spared, "Island", 2, game =>
        {
            var token = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(token, Cards.Vanilla("Glimmer", "", 1, 1) with { IsToken = true }, P0, P0, Zone.Hand)));
            game.MoveToZone(token, Zone.Battlefield, P0);
            game.MoveToZone(Put(game, Named("Craw Wurm"), P0, Zone.Hand), Zone.Library, position: 0);
        }, Step.Main1, ("Fear of Isolation", P0, Zone.Hand));
        Assert.Equal(["Island"], Given(true));
        Assert.DoesNotContain("Island", Given(false));
    }

    // At 9 life, attacked by Bashful Beastie (5/4) and Wary Watchdog (3/1), it blocked neither and fell to 1: only the trade of Cautious
    // Survivor (4/4) for the Beastie had been weighed against no block, never the Watchdog it kills for nothing.
    [Fact]
    public void What_a_blocker_kills_for_nothing_is_weighed_beside_the_bigger_attacker()
    {
        Game Attacked(IDecisionMaker bot, params string[] blockers)
        {
            var game = Board(new HeuristicAgent(1), bot, "Forest", 3, [("Bashful Beastie", P0, Zone.Battlefield), ("Wary Watchdog", P0, Zone.Battlefield), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            game.Emit(new AttackersDeclared(P0, [.. game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsCreature).Select(x => x.Id)]));
            return game;
        }
        List<string> Plans(bool clean, params string[] blockers)
        {
            var game = Attacked(null, blockers);
            return CombatPlans.Blocks(game.State, P1, clean: clean)
                .Select(p => string.Join(", ", p.Select(b => $"{game.State.Object(b.Blocker).Card.Name} on {game.State.Object(b.Attacker).Card.Name}").Order())).ToList();
        }
        Assert.Contains("Cautious Survivor on Wary Watchdog", Plans(true, "Cautious Survivor"));
        Assert.DoesNotContain("Cautious Survivor on Wary Watchdog", Plans(false, "Cautious Survivor"));
        // The trade is still weighed, and so is no block.
        Assert.Contains("Cautious Survivor on Bashful Beastie", Plans(true, "Cautious Survivor"));
        Assert.Contains("", Plans(true, "Cautious Survivor"));
        // Nothing dies for nothing: no such block.
        Assert.Equal(Plans(false, "Grizzly Bears"), Plans(true, "Grizzly Bears"));
    }

    // Rootwise Survivor, a 3/4, attacked into a 2/2 and a 3/4 (.625 against .522), Overlord of the Hauntwoods, a 7/6, into a 4/2 and a 4/4
    // (.723 against .518): in the rollouts nobody blocks with two, and there they came home.
    [Fact]
    public void The_rollouts_opponent_blocks_with_two()
    {
        int Attacked(bool ganged) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Ganged = ganged, Doubled = false }), null, "Forest", 3, ("Savior of the Small", P0, Zone.Battlefield), ("Wall of Stone", P0, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield), ("Grizzly Bears", P1, Zone.Battlefield));
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<AttackersDeclared>().Any(x => x.Attackers.Count > 0);
        });
        var (with, without) = (Attacked(true), Attacked(false));
        Assert.True(with <= 3 && without > with + 3, $"{with} against {without}");

        int Blockers(bool both, string attacker, params string[] blockers)
        {
            var game = Board(null, null, "Forest", 3, [(attacker, P0, Zone.Battlefield), .. blockers.Select(x => (x, P1, Zone.Battlefield))]);
            game.Emit(new AttackersDeclared(P0, [game.State.Battlefield.First(x => x.Controller == P0 && x.Card.IsCreature).Id]));
            return CombatPlans.Sensible(game.State, P1, pairs: true, both: both).Count;
        }
        // One that would only hold it off kills it with another beside it, and both are given for one worth nearly as much.
        Assert.Equal((2, 1), (Blockers(true, "Savior of the Small", "Savior of the Small", "Grizzly Bears"), Blockers(false, "Savior of the Small", "Savior of the Small", "Grizzly Bears")));
        Assert.Equal((2, 0), (Blockers(true, "Craw Wurm", "Hill Giant", "Grizzly Bears"), Blockers(false, "Craw Wurm", "Hill Giant", "Grizzly Bears")));
    }

    // Unable to Scream at Tunnel Surveyor, 33.9% and passing 33.9%, was cast 20 times of 32: there were two Surveyors, so two plans that were
    // the same, and passing had been dropped before the last round.
    [Fact]
    public void Of_two_targets_alike_one_is_tried()
    {
        int Tried(bool twins, params string[] creatures)
        {
            var said = new List<string>();
            var bot = Bot(1, x => x with { Twins = twins });
            var game = Board(new Searched(bot, said), null, "Island", 1, [("Unable to Scream", P0, Zone.Hand), .. creatures.Select(x => (x, P1, Zone.Battlefield))]);
            game.PlayTurn(P0);
            return said.Count(x => x.StartsWith("cast Unable to Scream at"));
        }
        Assert.Equal((1, 2), (Tried(true, "Hill Giant", "Hill Giant"), Tried(false, "Hill Giant", "Hill Giant")));
        Assert.Equal(2, Tried(true, "Hill Giant", "Craw Wurm"));

        // Alike in everything: not one tapped, one with a counter, or one with an aura on it.
        var board = Board(null, null, "Forest", 1, ("Hill Giant", P1, Zone.Battlefield), ("Hill Giant", P1, Zone.Battlefield));
        var giants = board.State.Battlefield.Where(x => x.Card.Name == "Hill Giant").Select(x => x.Id).ToList();
        bool Same() => SearchAgent.Alike(board.State, TargetRef.Of(giants[0])) == SearchAgent.Alike(board.State, TargetRef.Of(giants[1]));
        Assert.True(Same());
        board.Emit(new Tapped(giants[0]));
        Assert.False(Same());
        board.Emit(new Tapped(giants[1]));
        Assert.True(Same());
        board.Emit(new Attached(Put(board, Named("Unable to Scream"), P0), giants[0]));
        Assert.False(Same());
    }

    /// <summary>Attacks with everything, and does nothing else.</summary>
    sealed class AttacksWithAll : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAttackers attackers ? DecisionResponse.Of(attackers.Candidates) : _rest.Decide(state, decision);
    }

    // "Fear of Infinity, Glimmer" was weighed twice, once for each of two Glimmers; so are blocks by two alike, or of two alike.
    [Fact]
    public void Attacks_and_blocks_that_differ_only_in_which_of_two_alike_are_one()
    {
        List<string> Tried(bool mirrors, bool attacking, params (string, PlayerId, Zone)[] cards)
        {
            var said = new List<string>();
            var game = Board(new Searched(Bot(1, x => x with { Mirrors = mirrors }), said), new AttacksWithAll(), "Forest", 1, cards);
            game.PlayTurn(attacking ? P0 : P1);
            return said;
        }
        (string, PlayerId, Zone)[] Creatures(string[] mine, string[] theirs) => [.. mine.Select(x => (x, P0, Zone.Battlefield)), .. theirs.Select(x => (x, P1, Zone.Battlefield))];
        var attacks = Creatures(["Hill Giant", "Hill Giant", "Craw Wurm"], ["Wall of Stone"]);
        var (with, without) = (Tried(true, true, attacks), Tried(false, true, attacks));
        Assert.Equal((6, 6), (with.Count, with.Distinct().Count()));
        Assert.Equal((8, 6), (without.Count, without.Distinct().Count()));
        // Two alike blocking two alike: neither, one, each one, or both one (which reads as each one does).
        var blocks = Creatures(["Hill Giant", "Hill Giant"], ["Hill Giant", "Hill Giant"]);
        (with, without) = (Tried(true, false, blocks), Tried(false, false, blocks));
        Assert.Equal((4, 6), (with.Count, without.Count));
        Assert.Equal(without.Distinct(), with.Distinct());
    }

    /// <summary>Attacks with everything, and notes whether the bot would weigh a spell before the blocks.</summary>
    sealed class AskedAfterAttacking(bool blocked, List<bool> said) : IGameDecisionMaker
    {
        readonly AttacksWithAll _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => _rest.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.State is { Step: Step.DeclareAttackers, StackIsEmpty: true })
                said.Add(Bot(1, x => x with { Blocked = blocked }).LeftOut(game, choose, 10, []).Weighed.Any(x => choose.Options[x.Action] is CastSpell));
            return _rest.Decide(game.State, decision);
        }
    }

    /// <summary>Notes the plans of the first search the bot makes.</summary>
    sealed class Searched(SearchAgent bot, List<string> said) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = bot.Decide(game, decision);
            if (said.Count == 0)
                said.AddRange(bot.LastSearch.Select(x => x.Plan));
            return response;
        }
    }

    // Removal that isn't well spent has to be better than keeping it by the margin (a wide one here, for these boards leave the rollouts in no doubt); well spent, it hasn't.
    [Fact]
    public void Removal_at_next_to_nothing_loses_a_tie_with_keeping_it()
    {
        var overlords = new DeckModel([Cards.DeckOf("B", [(Named("Overlord of the Floodpits"), 6), (Named("Craw Wurm"), 6), (Named("Tunnel Surveyor"), 11), (Cards.Basic("Forest"), 17)])]);
        int Spent(bool level, string target) => Count(12, seed =>
        {
            var game = Board(Bot(seed, x => x with { Level = level, Dear = false, PriorMargin = 0.2, Decks = overlords }), null, "Island", 3, [("Unable to Scream", P0, Zone.Hand), ("Stay Hidden, Stay Silent", P0, Zone.Hand), ("Wall of Stone", P0, Zone.Battlefield),
                (target, P1, Zone.Battlefield), .. Enumerable.Repeat(("Forest", P1, Zone.Battlefield), 5)]);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return Aimed(game, start).Contains(target);
        });
        var (with, without) = (Spent(true, "Tunnel Surveyor"), Spent(false, "Tunnel Surveyor"));
        Assert.True(with + 6 < without, $"{with} against {without}");
        Assert.True(Spent(true, "Overlord of the Floodpits") >= 10);
    }

    // The rollouts' player equipped one time in twelve, and then its most valuable creature, able to attack or not.
    [Fact]
    public void With_equips_the_simple_player_equips_its_best_attacker_with_mana_left_over()
    {
        // How often in ten turns Glimmerlight (equip {1}) ends on the creature named. (Patchwork Beastie, the biggest, can't attack without delirium.)
        int On(string bearer, bool equips, int lands, string before, params string[] hand) => Count(10, seed =>
        {
            var game = Board(new HeuristicAgent(seed, abilityChance: equips ? 1 : 0.08, equips: equips), null, "Forest", lands,
                [("Glimmerlight", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Llanowar Elves", P0, Zone.Battlefield), ("Patchwork Beastie", P0, Zone.Battlefield), .. hand.Select(x => (x, P0, Zone.Hand))]);
            if (before is not null)
                game.Emit(new Attached(The(game, "Glimmerlight"), The(game, before)));
            game.PlayTurn(P0);
            return game.State.Object(The(game, "Glimmerlight")).AttachedTo is { } on && on == The(game, bearer);
        });
        Assert.Equal(10, On("Grizzly Bears", true, 3, null));
        Assert.InRange(On("Grizzly Bears", false, 3, null), 0, 5);
        // On one that can't attack yet it goes to one that can; on one that can, it stays, though another is stronger.
        Assert.Equal(10, On("Grizzly Bears", true, 3, "Patchwork Beastie"));
        Assert.Equal(10, On("Llanowar Elves", true, 3, "Llanowar Elves"));
        // A creature is cast before the mana goes into equipping. (The sixth Forest is the turn's draw.)
        var casting = Board(new HeuristicAgent(1, equips: true), null, "Forest", 5, ("Glimmerlight", P0, Zone.Battlefield), ("Grizzly Bears", P0, Zone.Battlefield), ("Craw Wurm", P0, Zone.Hand));
        casting.PlayTurn(P0);
        Assert.Contains(casting.State.Battlefield, x => x.Card.Name == "Craw Wurm");
        Assert.Null(casting.State.Object(The(casting, "Glimmerlight")).AttachedTo);
    }

    // Twist Reality ("counter target spell, or manifest dread"), held through the opponent's turn in the bot's look ahead, manifested dread every
    // other time a spell came and did nothing when none did: Glimmerburst was cast before the opponent's second main phase instead.
    [Fact]
    public void The_simple_player_counters_with_a_modal_counterspell_and_uses_its_other_mode_when_nothing_comes()
    {
        // Of ten turns of the opponent's with three Islands open: how often its creature was countered, how often dread was manifested.
        (int Countered, int Manifested) Held(bool modes, bool comes)
        {
            var (countered, manifested) = (0, 0);
            for (var seed = 1; seed <= 10; seed++)
            {
                var game = Board(new HeuristicAgent(seed), new HeuristicAgent(seed + 100, instantChance: 0, modes: modes), "Forest", 2, [("Island", P1, Zone.Battlefield), ("Island", P1, Zone.Battlefield), ("Island", P1, Zone.Battlefield),
                    ("Twist Reality", P1, Zone.Hand), .. comes ? new[] { ("Grizzly Bears", P0, Zone.Hand) } : []]);
                game.PlayTurn(P0);
                if (comes && game.State.Player(P0).Graveyard.Any(x => game.State.Object(x).Card.Name == "Grizzly Bears"))
                    countered++;
                if (game.State.Battlefield.Any(x => x.Controller == P1 && x.FaceDown))
                    manifested++;
            }
            return (countered, manifested);
        }
        Assert.Equal((10, 0), Held(true, comes: true));
        Assert.InRange(Held(false, comes: true).Countered, 1, 9);
        Assert.Equal((0, 10), Held(true, comes: false));
        Assert.Equal((0, 0), Held(false, comes: false));
    }

    // Overlord of the Floodpits for its impending cost (draw two, discard one, a 5/3 flier in four turns) scored below Meat Locker on a face-down
    // 3/3: until its last time counter went it was worth what any enchantment is. By strong play for up to 15 more turns it came out 15 points ahead.
    [Fact]
    public void An_impending_creature_counts_as_part_of_the_creature_it_will_be()
    {
        double Score(int counters, bool arriving, string card = "Overlord of the Floodpits")
        {
            var game = Board(null, null, "Island", 5);
            var id = Put(game, Named(card), P0);
            if (counters > 0)
                game.Emit(new CountersChanged(id, "time", counters));
            return BoardEvaluator.Default.Seeing(true, true, arriving: arriving).Score(game.State, P0);
        }
        // (Put there without the impending cost it is a creature, counters or not: cast for it below.)
        Assert.Equal(Score(0, false), Score(0, true));

        // Three lands, a creature of the opponent's to stun or an Overlord to cast.
        (int Overlord, double Worth) Played(bool arriving)
        {
            var (overlords, worth) = (0, 0.0);
            for (var seed = 1; seed <= 5; seed++)
            {
                var game = Board(Bot(seed, x => x with { Arriving = arriving, Rollouts = 24 }), null, "Island", 3, ("Overlord of the Floodpits", P0, Zone.Hand), ("Meat Locker // Drowned Diner", P0, Zone.Hand), ("Hill Giant", P1, Zone.Battlefield));
                game.PlayTurn(P0);
                if (game.State.Battlefield.FirstOrDefault(x => x.Card.Name == "Overlord of the Floodpits") is not { } coming)
                    continue;
                overlords++;
                Assert.False(Characteristics.Of(game.State, coming).IsCreature);
                double Now() => BoardEvaluator.Default.Seeing(true, true, arriving: true).Score(game.State, P0);
                worth = Now() - BoardEvaluator.Default.Seeing(true, true).Score(game.State, P0);
                Assert.InRange(worth, 0.8, 3);
                var before = Now();
                game.Emit(new CountersChanged(coming.Id, "time", -1));
                Assert.True(Now() > before);
            }
            return (overlords, worth);
        }
        Assert.InRange(Played(true).Overlord, 4, 5);
        Assert.InRange(Played(false).Overlord, 0, 1);
    }

    // Disturbing Mirth on the second turn with only lands out: nothing to sacrifice for its two cards, and no plan was weighed against it.
    [Fact]
    public void What_draws_for_a_sacrifice_arrives_idle_with_nothing_to_sacrifice()
    {
        bool Idle(params (string, PlayerId, Zone)[] more)
        {
            var game = Board(null, null, "Swamp", 2, [("Disturbing Mirth", P0, Zone.Hand), .. more]);
            return Restraint.ArrivesIdle(game.State, P0, new CastSpell(The(game, "Disturbing Mirth")));
        }
        Assert.True(Idle());
        Assert.True(Idle(("Grizzly Bears", P1, Zone.Battlefield)));
        Assert.False(Idle(("Grizzly Bears", P0, Zone.Battlefield)));
        Assert.False(Idle(("Glassworks // Shattered Yard", P0, Zone.Battlefield)));
    }
}

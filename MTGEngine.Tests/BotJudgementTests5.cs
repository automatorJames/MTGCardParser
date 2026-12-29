using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>What Opus, playing the Duskmourn draft decks to win and reading the games again, found the Search bot doing wrong, each in a small form.</summary>
public sealed class BotJudgementTests5
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The duel service's bot, with fewer rollouts.</summary>
    static SearchAgent Bot(int seed) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));

    /// <summary>A game with empty hands, the first player's third turn, with so many Mountains.</summary>
    static Game Board(IDecisionMaker first, int lands, params string[] hand) => Against(new PassiveAgent(), first, lands, hand);

    static Game Against(IDecisionMaker second, IDecisionMaker first, int lands, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), second, 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        for (var n = 0; n < lands; n++)
            Put(game, "Mountain", P0);
        foreach (var card in hand)
            Put(game, card, P0, Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>A room with its second door open and its first still locked.</summary>
    static ObjectId SecondDoorOpen(Game game, string room)
    {
        var id = Put(game, room, P0, Zone.Hand);
        game.Emit(new ZoneMoved(id, Zone.Hand, Zone.Battlefield, P0, Transformed: true));
        game.Emit(new ChoiceRecorded(id, Game.DoorsChoice, "Back"));
        Assert.Equal([false], Game.LockedDoors(game.State.Object(id)).Select(x => x.Back));
        return id;
    }

    // Glassworks (4 damage to a creature an opponent controls) was unlocked with none there, an empty hand and Shattered Yard open: read as a
    // card in hand the room said what the damage was for, and with its second half showing nothing did.
    [Theory]
    [InlineData("Glassworks // Shattered Yard"), InlineData("Roaring Furnace // Steaming Sauna"), InlineData("Meat Locker // Drowned Diner"), InlineData("Bottomless Pool // Locker Room")]
    [InlineData("Surgical Suite // Hospital Room"), InlineData("Mirror Room // Fractured Realm")]
    public void A_first_door_with_nothing_to_do_stays_locked_with_the_second_open(string card)
    {
        var game = Board(null, 3);
        var room = SecondDoorOpen(game, card);
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false), returns: true));
        Put(game, "Grizzly Bears", P0, Zone.Graveyard);
        Put(game, "Grizzly Bears", P0);
        Put(game, "Mountain", P0, Zone.Hand);
        Put(game, "Grizzly Bears", P1);
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false), returns: true));
    }

    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void Glassworks_is_unlocked_when_there_is_a_creature_to_hit(int seed)
    {
        bool Opened(params string[] across)
        {
            var game = Board(Bot(seed), 8);
            var room = SecondDoorOpen(game, "Glassworks // Shattered Yard");
            foreach (var card in across)
                Put(game, card, P1);
            game.PlayTurn(P0);
            return Game.FullyUnlocked(game.State.Object(room));
        }
        Assert.False(Opened());
        Assert.True(Opened("Hill Giant"));
    }

    static List<string> Away(Game game, string prompt, params string[] top)
    {
        var ids = top.Select(x => TargetRef.Of(Put(game, x, P0, Zone.Library))).ToImmutableList();
        return (new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, prompt, ids, 0, ids.Count)).Targets ?? []).Select(x => game.State.Object(x.Object.Value).Card.Name).ToList();
    }

    static List<string> Surveiled(Game game, params string[] top) => Away(game, "Surveil: cards to put into your graveyard", top);

    // Three lands, none in hand, and four-drops waiting: a surveil left Midnight Mayhem on top, and four turns later Unsettling Twins.
    [Theory]
    [InlineData("Surveil: cards to put into your graveyard"), InlineData("Scry: cards to put on the bottom")]
    public void Short_of_lands_another_spell_it_cant_cast_goes(string prompt)
    {
        string[] held = ["Most Valuable Slayer", "Savior of the Small", "Hand That Feeds"];
        Assert.Equal(["Unsettling Twins"], Away(Board(null, 3, held), prompt, "Unsettling Twins"));
        Assert.Equal(["Midnight Mayhem"], Away(Board(null, 3, held), prompt, "Midnight Mayhem"));
        // What it can cast stays, and a land.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Hand That Feeds"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Mountain"));
        // With the land under it, the four-drop is castable; and with one in hand, or nothing waiting for a land, it stays too.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Unsettling Twins", "Mountain"));
        Assert.Empty(Away(Board(null, 3, [.. held, "Mountain"]), prompt, "Unsettling Twins"));
        Assert.Empty(Away(Board(null, 3, "Hand That Feeds"), prompt, "Unsettling Twins"));
        // A land's worth of a card, and one that comes down for less.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Slavering Branchsnapper"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Overlord of the Floodpits"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Glassworks // Shattered Yard"));
        // Flooded, a further land goes, and the spell stays.
        Assert.Equal(["Mountain"], Away(Board(null, 6, "Hand That Feeds"), prompt, "Mountain", "Unsettling Twins"));
    }

    [Fact]
    public void A_surveil_counts_what_a_card_does_in_the_graveyard()
    {
        // Patchwork Beastie waits for four card types: with three, the card of the fourth goes while there is another to cast.
        Game Waiting(params string[] hand)
        {
            var game = Board(null, 4, hand);
            Put(game, "Patchwork Beastie", P0);
            foreach (var card in new[] { "Grizzly Bears", "Lightning Bolt", "Unable to Scream" })
                Put(game, card, P0, Zone.Graveyard);
            return game;
        }
        Assert.Equal(["Mountain"], Surveiled(Waiting("Hill Giant"), "Mountain"));
        Assert.Equal(["Final Vengeance"], Surveiled(Waiting("Hill Giant"), "Final Vengeance"));
        Assert.Empty(Surveiled(Waiting(), "Final Vengeance"));
        Assert.Empty(Surveiled(Waiting("Hill Giant"), "Murder"));
        // A scry puts nothing there.
        Assert.Empty(Away(Waiting("Hill Giant"), "Scry: cards to put on the bottom", "Final Vengeance"));
        // A creature that Reanimate would bring back.
        Assert.Equal(["Craw Wurm"], Surveiled(Board(null, 4, "Reanimate"), "Craw Wurm"));
        Assert.Empty(Surveiled(Board(null, 4, "Hill Giant"), "Craw Wurm"));
    }

    // Of the two cards, a creature it can turn up is the one to manifest: early on it had been a land.
    [Fact]
    public void Manifest_dread_keeps_the_creature_it_can_turn_up()
    {
        string Manifested(int lands, params string[] top)
        {
            var game = Board(null, lands);
            var ids = top.Select(x => TargetRef.Of(Put(game, x, P0, Zone.Library))).ToImmutableList();
            return game.State.Object(new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, "Manifest dread: the card to manifest", ids, 1, 1)).Targets.Single().Object.Value).Card.Name;
        }
        Assert.Equal("Grizzly Bears", Manifested(3, "Mountain", "Grizzly Bears"));
        Assert.Equal("Grizzly Bears", Manifested(3, "Grizzly Bears", "Midnight Mayhem"));
        Assert.Equal("Hill Giant", Manifested(3, "Grizzly Bears", "Hill Giant"));
        Assert.Equal("Grizzly Bears", Manifested(1, "Grizzly Bears", "Craw Wurm"));
    }

    // Two mulligans, and of Island, Island, Swamp, Swamp, Twist Reality, Unable to Scream and Kaito it kept two lands of five cards.
    [Fact]
    public void A_five_card_hand_with_a_three_drop_keeps_three_lands()
    {
        string[] Kept(int bottom, params string[] hand)
        {
            var game = Board(null, 0, hand);
            var ids = game.State.Player(P0).Hand.Select(TargetRef.Of).ToImmutableList();
            var away = Mulligans.Bottom(game.State, new ChooseTargets(P0, Game.BottomPrompt, ids, bottom, bottom)).ToList();
            return ids.Where(x => !away.Contains(x)).Select(x => game.State.Object(x.Object.Value).Card.Name).Order().ToArray();
        }
        Assert.Equal(["Island", "Island", "Swamp", "Twist Reality", "Unable to Scream"], Kept(2, "Island", "Swamp", "Swamp", "Twist Reality", "Kaito, Bane of Nightmares", "Unable to Scream", "Island"));
        // Cheap spells ask for no third land.
        Assert.Equal(2, Kept(2, "Island", "Island", "Island", "Unable to Scream", "Unable to Scream", "Unable to Scream", "Final Vengeance").Count(x => x == "Island"));
    }

    static Game At(Game game, Step step, PlayerId active)
    {
        game.Emit(new TurnBegan(active == P0 ? 5 : 6, active));
        game.Emit(new StepBegan(step, active));
        game.Emit(new PriorityGiven(P0));
        return game;
    }

    // Two Tunnels of Hate, and both double strikes went to Tunnel Surveyor; the 2/2 beside it, unblocked, hit once.
    [Fact]
    public void The_second_double_strike_goes_to_another_attacker()
    {
        var game = Board(new HeuristicAgent(1), 0);
        foreach (var _ in new[] { 1, 2 })
            SecondDoorOpen(game, "Ticket Booth // Tunnel of Hate");
        Put(game, "Hill Giant", P0);
        Put(game, "Grizzly Bears", P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal(10, game.State.Player(P1).Life);
    }

    // Its survival counts the cards it exiles, and it left the only card in a graveyard, a spent Terramorphic Expanse, for being its own.
    [Theory]
    [InlineData("Terramorphic Expanse", true), InlineData("Grizzly Bears", false)]
    public void Veteran_Survivor_exiles_a_card_its_player_wont_miss(string own, bool taken)
    {
        string[] Exiled(params string[] theirs)
        {
            var game = Board(null, 0, taken ? [] : ["Reanimate"]);
            var survivor = Put(game, "Veteran Survivor", P0);
            foreach (var (card, owner) in theirs.Select(x => (x, P1)).Prepend((own, P0)))
                Put(game, card, owner, Zone.Graveyard);
            var ability = game.State.Object(survivor).Card.Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Single();
            var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<MTGRulesIR.Model.ObjectSelector>().Single(x => x.Quantifier == MTGRulesIR.Model.Quantifier.Target);
            var ids = game.State.Player(P0).Graveyard.Concat(game.State.Player(P1).Graveyard).Select(TargetRef.Of).ToImmutableList();
            return (new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, "Choose a target", ids, 0, 1, survivor, slot)).Targets ?? []).Select(x => game.State.Object(x.Object.Value).Card.Name).ToArray();
        }
        Assert.Equal(taken ? [own] : [], Exiled());
        Assert.Equal(["Lightning Bolt"], Exiled("Lightning Bolt"));
    }

    // Turn Inside Out, +3/+0, on its own tapped Spineseeker Centipede in the opponent's main phase, the last card in its hand.
    [Fact]
    public void A_trick_isnt_for_a_creature_with_no_fight_left_this_turn()
    {
        var game = Board(null, 1, "Turn Inside Out");
        var (trick, bear) = (game.State.Player(P0).Hand.Single(), Put(game, "Grizzly Bears", P0));
        bool Nothing(Step step, PlayerId active, bool tapped)
        {
            At(game, step, active);
            game.Emit(tapped ? new Tapped(bear) : new Untapped(bear));
            return Restraint.NoFightLeft(game.State, P0, trick, TargetRef.Of(bear));
        }
        Assert.True(Nothing(Step.Main1, P1, true));
        Assert.False(Nothing(Step.Main1, P1, false));
        Assert.True(Nothing(Step.Main2, P1, false));
        Assert.False(Nothing(Step.Main1, P0, false));
        Assert.True(Nothing(Step.Main1, P0, true));
        // (Made to sacrifice one, its player gets a face-down card for it.)
        var edict = Put(game, "Diabolic Edict", P1, Zone.Stack);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, edict, StackKind.Spell, [.. game.State.Object(edict).Card.Abilities.OfType<MTGRulesIR.Model.SpellAbility>().Select(x => x.Effect)], [TargetRef.Of(P0)], Spell: edict)));
        Assert.False(Nothing(Step.Main1, P1, true));
    }

    // An amount that is 0 now is no better than no target: Roaring Furnace deals as much as there are cards in hand.
    [Fact]
    public void What_counts_to_nothing_waits()
    {
        var game = Board(null, 2);
        Put(game, "Grizzly Bears", P1);
        var room = SecondDoorOpen(game, "Roaring Furnace // Steaming Sauna");
        var held = Put(game, "Roaring Furnace // Steaming Sauna", P0, Zone.Hand);
        // In hand it counts itself no more once it's cast; the other one opened counts it.
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new CastSpell(held)));
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false)));
        Put(game, "Mountain", P0, Zone.Hand);
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new CastSpell(held)));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false)));
    }

    [Fact]
    public void A_creature_isnt_given_up_for_no_tokens()
    {
        bool Pointless(string card, Func<MTGRulesIR.Model.ActivatedAbility, bool> which, Action<Game, ObjectId> then)
        {
            var game = Board(null, 6);
            var id = Put(game, card, P0);
            then(game, id);
            var index = Characteristics.AbilitiesOf(game.State, game.State.Object(id)).FindIndex(x => x is MTGRulesIR.Model.ActivatedAbility a && which(a));
            Assert.True(index >= 0);
            return Restraint.Pointless(game.State, P0, new ActivateAbility(id, index, ""));
        }
        static bool Makes(MTGRulesIR.Model.ActivatedAbility x) => x.Effect is MTGRulesIR.Model.CreateTokens;
        Assert.True(Pointless("Twitching Doll", Makes, (_, _) => { }));
        Assert.False(Pointless("Twitching Doll", Makes, (game, id) => game.Emit(new CountersChanged(id, "nest", 1))));
        // (Given up, it is a card type in the graveyard itself.)
        Assert.False(Pointless("Broodspinner", Makes, (_, _) => { }));
    }

    // Osseous Sticktwister asks each turn for a nonland permanent, a card or 2 life. At 18 life with an empty hand the bot gave it its only
    // creature, and the next one the turn after, at 16.
    [Theory]
    [InlineData(18, "Vicious Clown", null, "life"), InlineData(16, "Most Valuable Slayer", null, "life"), InlineData(18, "Vicious Clown", "Murder", "life")]
    [InlineData(2, "Vicious Clown", null, "Vicious Clown"), InlineData(5, "Vicious Clown", "Murder", "Murder"), InlineData(18, "Vicious Clown", "Mountain", "Mountain")]
    public void A_little_life_is_paid_before_the_last_creature(int life, string creature, string held, string paid)
    {
        var game = Board(new HeuristicAgent(1), 6, held is null ? [] : [held]);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Put(game, creature, P0);
        Put(game, "Osseous Sticktwister", P1);
        foreach (var card in new[] { "Mountain", "Grizzly Bears", "Lightning Bolt", "Divination" })
            Put(game, card, P1, Zone.Graveyard);
        game.PlayTurn(P1);
        var given = game.State.Player(P0).Graveyard.Select(x => game.State.Object(x).Card.Name).ToList();
        Assert.Equal(paid == "life" ? (life - 2, "") : (life, paid), (game.State.Player(P0).Life, string.Join(", ", given)));
    }

    // At 2 life the bot kept one flier back against a 2/3 flier and cast a 3/3 rather than stun the attacker: the player of its rollouts never took
    // the one flier out of the way, for its removal went to the biggest creature. (Hill Giant, worth more, is in nobody's way.)
    [Theory]
    [InlineData("Scorching Dragonfire", "Fear of Isolation", 2, true), InlineData("Get Out", "Fear of Isolation", 2, false), InlineData("Scorching Dragonfire", "Fear of Isolation", 3, false)]
    [InlineData("Scorching Dragonfire", "Fear of Falling", 2, false)]
    [InlineData("Scorching Dragonfire", "Fear of Isolation", 2, true, true), InlineData("Get Out", "Fear of Isolation", 2, false, true), InlineData("Scorching Dragonfire", "Fear of Isolation", 3, false, true)]
    [InlineData("Scorching Dragonfire", "Fear of Falling", 2, false, true)]
    public void Removal_goes_to_the_blocker_that_stands_between_it_and_the_win(string spell, string flier, int life, bool wins, bool kills = false)
    {
        var game = Board(new HeuristicAgent(1, opens: !kills, kills: kills), 2, spell);
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        var attacker = Put(game, "Fear of Infinity", P0);
        var (blocker, _) = (Put(game, flier, P1), Put(game, "Hill Giant", P1));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(life == 2 ? [blocker] : [], CombatPlans.Openers(game.State, P0, exact: kills));
        game.PlayTurn(P0);
        Assert.Equal(wins ? P0 : (PlayerId?)null, game.State.Winner);
    }

    // The opponent at 5, tapped out, with Piggy Bank alone untapped before a 2/2 and a 3/2 flier: the instant that destroys it was held for combat, so it wasn't
    // among the choices, and its mana turned a creature face up. (Lost for the attack, a creature given up for Final Vengeance opens nothing.)
    [Fact]
    public void An_instant_that_opens_the_way_to_the_win_is_a_choice_before_combat()
    {
        var bot = new Asks();
        var game = Board(bot, 0, "Live or Die", "Final Vengeance");
        for (var n = 0; n < 5; n++)
            Put(game, "Swamp", P0);
        game.Emit(new LifeChanged(P1, 4 - 20, "test"));
        Put(game, "Grizzly Bears", P0);
        Put(game, "Fear of Infinity", P0);
        var bank = Put(game, "Piggy Bank", P1);
        var tapped = Put(game, "Serra Angel", P1);
        game.Emit(new Tapped(tapped));
        game.Emit(new SummoningSicknessCleared(P0));
        At(game, Step.Main1, P0);
        var (spell, other) = (game.State.Player(P0).Hand[0], game.State.Player(P0).Hand[1]);
        Assert.Equal([bank], CombatPlans.Openers(game.State, P0));
        Assert.True(Restraint.Opens(game.State, P0, new CastSpell(spell), [bank]));
        Assert.False(Restraint.Opens(game.State, P0, new CastSpell(other), [bank]));
        List<int> Tried(bool opening) => new SearchAgent(new HeuristicAgent(1), new SearchOptions(HoldInstants: true, Opening: opening)).Candidates(game.State, [new PassPriority(), new CastSpell(spell)]);
        Assert.Equal([0], Tried(false));
        Assert.Equal([0, 1], Tried(true));
        // At Piggy Bank, not at the bigger one that is tapped.
        game.PlayTurn(P0);
        Assert.Equal(TargetRef.Of(bank), bot.Way?.Targets?[0]);
    }

    // What gets past any blocks is attacked for: a ground creature doesn't stop a flier, one blocker doesn't stop menace, a chump block not a trampler; and what the attack's own
    // trigger gives (Tunnel of Hate's double strike) goes to the one that gets through, not to the biggest.
    [Theory]
    [InlineData("Wind Drake, Wind Drake", "Serra Angel, Craw Wurm", 2, "", true), InlineData("Wind Drake, Wind Drake", "Serra Angel, Craw Wurm", 3, "", false)]
    [InlineData("Boggart Brute, Boggart Brute", "Craw Wurm, Craw Wurm", 3, "", true), InlineData("Boggart Brute, Boggart Brute", "Craw Wurm, Craw Wurm", 4, "", false)]
    [InlineData("Yavimaya Wurm", "Craw Wurm", 2, "", true), InlineData("Yavimaya Wurm", "Craw Wurm", 3, "", false)]
    [InlineData("Wind Drake, Craw Wurm", "Grizzly Bears", 4, "Ticket Booth // Tunnel of Hate", true), InlineData("Wind Drake, Craw Wurm", "Grizzly Bears", 5, "Ticket Booth // Tunnel of Hate", false)]
    [InlineData("Wind Drake, Craw Wurm", "Grizzly Bears", 4, "", false)]
    [InlineData("Clammy Prowler, Hill Giant, Grizzly Bears", "Craw Wurm, Craw Wurm, Craw Wurm", 3, "", true), InlineData("Clammy Prowler, Hill Giant, Grizzly Bears", "Craw Wurm, Craw Wurm, Craw Wurm", 4, "", false)]
    [InlineData("Arabella; Abandoned Doll, Grizzly Bears, Hill Giant", "Craw Wurm, Craw Wurm, Craw Wurm", 2, "", true), InlineData("Arabella; Abandoned Doll, Grizzly Bears, Hill Giant", "Craw Wurm, Craw Wurm, Craw Wurm", 3, "", false)]
    public void An_attack_that_wins_past_any_blocks_is_made(string own, string theirs, int life, string room, bool wins)
    {
        var game = Against(new HeuristicAgent(2), new HeuristicAgent(1, extraAttackerChance: 0, kills: true), 0);
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        if (room != "")
            SecondDoorOpen(game, room);
        var mine = own.Split(", ").Select(x => Put(game, x.Replace(';', ','), P0)).ToList();
        foreach (var x in theirs.Split(", "))
            Put(game, x, P1);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(wins ? mine : null, CombatPlans.WinningAttack(game.State, P0, mine));
        if (!wins)
            return;
        game.PlayTurn(P0);
        Assert.Equal(P0, game.State.Winner);
    }

    [Fact]
    public void Nothing_is_cast_before_an_attack_that_wins()
    {
        var game = Against(new HeuristicAgent(2), new HeuristicAgent(1, extraAttackerChance: 0, kills: true), 3, "Unable to Scream", "Island");
        game.Emit(new LifeChanged(P1, 2 - 20, "test"));
        Put(game, "Grizzly Bears", P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal(P0, game.State.Winner);
    }

    // What is before combat that makes the winning attack: a planeswalker's ability that taps the one blocker (Kaito's cards were drawn instead), and an equipment on
    // the attacker with which it wins, not on the biggest.
    [Theory]
    [InlineData("Kaito; Bane of Nightmares", "Grizzly Bears", "Craw Wurm", 4, true), InlineData("Conductive Machete", "Wind Drake, Craw Wurm", "Craw Wurm", 4, true), InlineData("Conductive Machete", "Wind Drake, Craw Wurm", "Craw Wurm", 5, false)]
    [InlineData("Cursed Windbreaker", "Craw Wurm", "Craw Wurm", 6, true), InlineData("Cursed Windbreaker", "Craw Wurm", "Serra Angel", 6, false)]
    public void What_makes_the_winning_attack_is_done_before_it(string first, string own, string theirs, int life, bool wins)
    {
        var game = Against(new HeuristicAgent(2), new HeuristicAgent(1, extraAttackerChance: 0, abilityChance: 0, kills: true), 4);
        game.Emit(new LifeChanged(P1, life - 20, "test"));
        Put(game, first.Replace(';', ','), P0);
        foreach (var x in own.Split(", "))
            Put(game, x, P0);
        foreach (var x in theirs.Split(", "))
            Put(game, x, P1);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal(wins ? P0 : (PlayerId?)null, game.State.Winner);
    }

    // A Glimmer stayed home from an opponent whose only creature was a 0/2 that Unable to Scream had left with nothing.
    [Fact]
    public void What_cant_be_lost_and_isnt_needed_at_home_can_go_along()
    {
        var game = Board(null, 0);
        var (giant, bear, seeker) = (Put(game, "Hill Giant", P0), Put(game, "Grizzly Bears", P0), Put(game, "Glimmer Seeker", P1));
        game.Emit(new Attached(Put(game, "Unable to Scream", P0), seeker));
        game.Emit(new SummoningSicknessCleared(P0));
        bool Along() => FreeAttackers.Along(game.State, P0, [giant], [giant, bear]);
        Assert.True(Along());
        Assert.True(FreeAttackers.Along(game.State, P0, [], [giant, bear]));
        // One of theirs that attacks next turn, and the bear could have blocked: not for nothing.
        var seen = Put(game, "Grizzly Bears", P1);
        game.Emit(new Tapped(seen));
        Assert.False(Along());
        game.MoveToZone(seen, Zone.Graveyard);
        Assert.True(Along());
        // Nor into two 1/1s that together kill it.
        foreach (var _ in new[] { 1, 2 })
            Put(game, "Clockwork Percussionist", P1);
        Assert.False(FreeAttackers.Along(game.State, P0, [], [bear]));
    }

    // Bouncing it, tapping it, damage by a creature of its own, its flying taken or "can't block" serve as well as killing it.
    [Theory]
    [InlineData("Murder", true), InlineData("Unsummon", true), InlineData("Stay Hidden, Stay Silent", true), InlineData("Meat Locker // Drowned Diner", true), InlineData("Unable to Scream", true), InlineData("Pacifism", true)]
    [InlineData("Trapped in the Screen", true), InlineData("Monstrous Emergence", true), InlineData("Shock", false), InlineData("Giant Growth", false), InlineData("Horrid Vigor", false)]
    public void What_takes_a_blocker_out_of_the_way(string spell, bool opens)
    {
        var game = Board(null, 0, spell);
        var blocker = Put(game, "Fear of Isolation", P1);
        // (The Wurm has just come: it can fight, not attack.)
        Put(game, "Craw Wurm", P0);
        Assert.Equal(opens, Restraint.Opens(game.State, P0, new CastSpell(game.State.Player(P0).Hand.Single()), [blocker]));
    }

    /// <summary>Passes, once it has kept the first plan its search would weigh that casts a spell in its first main phase.</summary>
    sealed class Asks : IGameDecisionMaker
    {
        public Plan Way { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => new PassiveAgent().Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.State is { Step: Step.Main1, StackIsEmpty: true } && choose.Options.Any(x => x is CastSpell))
                Way ??= new SearchAgent(new HeuristicAgent(1), new SearchOptions(HoldInstants: true)).Plans(game, choose).FirstOrDefault(x => choose.Options[x.Action] is CastSpell);
            return Decide(game.State, decision);
        }
    }

    // Fear of Immobility tapped and stunned Patchwork Beastie, which without delirium neither attacks nor blocks, and the 4/3 beside it attacked.
    [Fact]
    public void Tapping_goes_to_a_creature_that_could_attack()
    {
        var game = Board(null, 5, "Fear of Immobility");
        var targets = new[] { "Patchwork Beastie", "Goblin Piker" }.Select(x => TargetRef.Of(Put(game, x, P1))).ToImmutableList();
        var slot = Named("Fear of Immobility").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ObjectSelector>().First(x => x.Quantifier == MTGRulesIR.Model.Quantifier.Target);
        var chosen = new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, "Choose a target", targets, 0, 1, game.State.Player(P0).Hand.Single(), slot)).Targets;
        Assert.Equal([targets[1]], chosen);
    }
}

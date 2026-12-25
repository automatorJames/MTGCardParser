using System.Collections.Immutable;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Engine decisions as prompts and answers back: backing out of a spell's or ability's targets; what each action is called.</summary>
public sealed class PromptTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);
    static readonly ImmutableList<TargetRef> Candidates = [TargetRef.Of(new PlayerId(1)), TargetRef.Of(new ObjectId(7))];

    static ChooseTargets Targets(bool cancelable) => new(P0, "Choose a target", Candidates, 1, 1, new ObjectId(3), null, cancelable);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_targets_prompt_says_whether_it_may_be_backed_out_of(bool cancelable)
    {
        var prompt = Prompts.ToPrompt(5, null, Targets(cancelable));
        Assert.Equal("targets", prompt.Kind);
        Assert.Equal(cancelable, prompt.Cancelable);
    }

    [Fact]
    public void Cancel_backs_out_of_a_cancelable_prompt()
    {
        var response = Prompts.ToResponse(Targets(true), new PromptAnswer(5, Cancel: true));
        Assert.True(response.Cancel);
    }

    [Fact]
    public void Cancel_is_refused_where_backing_out_isnt_allowed_and_the_targets_answer_stands()
    {
        var answer = new PromptAnswer(5, Targets: [new TargetView(7, null, null)], Cancel: true);
        var response = Prompts.ToResponse(Targets(false), answer);
        Assert.False(response.Cancel);
        Assert.Equal([TargetRef.Of(new ObjectId(7))], response.Targets);
    }

    [Fact]
    public void A_recorded_cancel_replays_as_a_cancel()
    {
        var recorded = RecordedResponse.From(new DecisionResponse(Cancel: true));
        Assert.True(recorded.Cancel);
        Assert.True(recorded.ToResponse().Cancel);
        Assert.False(RecordedResponse.From(new DecisionResponse(Index: 2)).ToResponse().Cancel);
    }

    /// <summary>A game on its first main phase with eight Mountains out (or as many as asked) and a Room (Glassworks // Shattered Yard) in hand.</summary>
    Game WithRoomInHand(out ObjectId room, int mountains = 8)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, mountains))
            Put(game, mountain, Zone.Battlefield);
        room = Put(game, corpus.Catalog.Definition("Glassworks // Shattered Yard"), Zone.Hand);
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Fact]
    public void A_rooms_two_casts_are_named_by_their_doors()
    {
        var game = WithRoomInHand(out var room);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var casts = prompt.Actions.Where(x => x.Kind == "cast" && x.Object == room.Value).Select(x => x.Text).OrderBy(x => x).ToList();
        Assert.Equal(["Cast Glassworks", "Cast Shattered Yard"], casts);
    }

    [Fact]
    public void Unlocking_a_door_is_named_by_the_locked_door_and_offered_on_the_room()
    {
        var game = WithRoomInHand(out var room);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative != Game.BackFaceCast), P0);
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(room).Zone);
        var prompt = Prompts.ToPrompt(2, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var unlock = Assert.Single(prompt.Actions, x => x.Text.StartsWith("Unlock"));
        Assert.Equal("Unlock Shattered Yard", unlock.Text);
        Assert.Equal("activate", unlock.Kind);
        Assert.Equal(room.Value, unlock.Object);
    }

    /// <summary>
    /// The server plays the cards the engine runs, judged as the lowering report judges them: a sorcery's bare "manifest
    /// dread" line is the keyword action (Under the Skin was refused), while a card that transforms without its back face
    /// still isn't offered.
    /// </summary>
    [Fact]
    public void The_server_plays_what_the_engine_runs()
    {
        var runnable = corpus.Catalog.RunnableNames.ToHashSet();
        Assert.Contains("Under the Skin", runnable);
        Assert.Contains("Growing Dread", runnable);
        Assert.DoesNotContain("Mysterious Tome // Chilling Chronicle", runnable);
    }

    [Fact]
    public void A_two_halved_cards_casts_carry_each_halfs_name_and_cost()
    {
        var game = WithRoomInHand(out var room);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var casts = prompt.Actions.Where(x => x.Object == room.Value).OrderBy(x => x.Face).ToList();
        Assert.Equal(["Glassworks", "Shattered Yard"], casts.Select(x => x.Face));
        Assert.All(casts, x => Assert.False(x.Disabled));
        Assert.All(casts, x => Assert.StartsWith("{", x.Cost));
    }

    [Fact]
    public void A_half_that_cant_be_cast_is_listed_disabled_and_choosing_it_does_nothing()
    {
        var game = WithRoomInHand(out var room, mountains: 0);
        var decision = new ChooseAction(P0, game.LegalActions(P0));
        var prompt = Prompts.ToPrompt(1, game.State, decision);
        var halves = prompt.Actions.Where(x => x.Object == room.Value).ToList();
        Assert.Equal(2, halves.Count);
        Assert.All(halves, x => { Assert.True(x.Disabled); Assert.Equal(-1, x.Index); });
        // Never sent by the client; were it, it's a pass, not a cast.
        Assert.IsType<PassPriority>(decision.Options[Prompts.ToResponse(decision, new PromptAnswer(1, Index: -1)).Index]);
    }

    [Fact]
    public void A_face_down_permanent_is_turned_up_by_name_never_by_number()
    {
        var game = WithRoomInHand(out _, mountains: 0);
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Hand);
        game.MoveToZone(bears, Zone.Library, P0, position: 0);
        game.Manifest(bears, P0);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var turn = Assert.Single(prompt.Actions, x => x.Text.StartsWith("Turn"));
        Assert.Equal("Turn Grizzly Bears face up ({1}{G})", turn.Text);
        Assert.Equal(bears.Value, turn.Object);
        Assert.DoesNotContain(prompt.Actions, x => x.Text.Contains('#'));
    }

    // The user's report: the opponent's face-down creature had lifelink from Dissection Tools, and nothing showed it.
    [Fact]
    public void A_face_down_creatures_gained_keywords_are_shown_to_both_players_and_not_its_own()
    {
        var game = WithRoomInHand(out _, mountains: 0);
        var angel = Put(game, corpus.Catalog.Definition("Serra Angel"), Zone.Hand);
        game.MoveToZone(angel, Zone.Library, P0, position: 0);
        game.Manifest(angel, P0);
        game.Emit(new CountersChanged(angel, "lifelink", 1));
        foreach (var viewer in new[] { P0, new PlayerId(1) })
        {
            var view = ViewProjector.Project(game.State, viewer, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
            var shown = view.Objects.Single(x => x.Id == angel.Value);
            Assert.Equal(viewer != P0, shown.Hidden);
            Assert.Equal(["Lifelink"], shown.Keywords, StringComparer.OrdinalIgnoreCase);
            Assert.True(shown.Name is null || viewer == P0);
        }
    }

    /// <summary>A first main phase with Mountains in hand, one played this turn, and the stop policy told the player just acted.</summary>
    (Game Game, MTGDuel.Server.Play.StopPolicy Policy) JustPlayedALand(params string[] alsoInHand)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var name in alsoInHand)
            Put(game, corpus.Catalog.Definition(name), Zone.Hand);
        var land = game.LegalActions(P0).OfType<PlayLand>().First();
        game.Take(land, P0);
        var policy = new MTGDuel.Server.Play.StopPolicy();
        policy.Answered(game.State, land);
        return (game, policy);
    }

    [Fact]
    public void With_nothing_left_to_do_after_playing_a_land_priority_is_passed()
    {
        var (game, policy) = JustPlayedALand();
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Engine round 937: mana floating after acting (Ancient Tomb's {C}{C}, for Darkwater Catacombs' filter): priority stays.
    [Fact]
    public void With_mana_floating_after_acting_the_player_keeps_priority()
    {
        var (game, policy) = JustPlayedALand();
        game.Emit(new ManaAdded(P0, null, 2));
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void With_a_spell_to_cast_after_playing_a_land_the_player_keeps_priority()
    {
        var (game, policy) = JustPlayedALand("Lightning Bolt");
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Batch 1037: the opponent's attackers declared, the player's lean stops passed the declare attackers step, and the
    // Mutavault couldn't be made a creature to block.
    [Fact]
    public void A_manland_stops_after_the_opponent_declares_attackers()
    {
        var wastes = corpus.Catalog.Definition("Wastes");
        var deck = new Deck("A", Enumerable.Repeat(wastes, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        Put(game, corpus.Catalog.Definition("Mutavault"), Zone.Battlefield);
        Put(game, wastes, Zone.Battlefield);
        var bears = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(bears, corpus.Catalog.Definition("Grizzly Bears"), P1, P1, Zone.Hand)));
        game.MoveToZone(bears, Zone.Battlefield, P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        var policy = new MTGDuel.Server.Play.StopPolicy { Settings = MTGDuel.Server.Play.StopSettings.Default with { TheirTurn = [nameof(Step.End)] } };
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));

        game.Emit(new AttackersDeclared(P1, [bears], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bears, TargetRef.Of(P0))));
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    /// <summary>Well of Knowledge and three Islands in play, in the player's own draw step or upkeep (engine round 920).</summary>
    (Game Game, MTGDuel.Server.Play.StopPolicy Policy) WithWellOfKnowledge(Step step)
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        Put(game, corpus.Catalog.Definition("Well of Knowledge"), Zone.Battlefield);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, island, Zone.Battlefield);
        game.Emit(new StepBegan(step, P0));
        return (game, new MTGDuel.Server.Play.StopPolicy());
    }

    [Fact]
    public void Well_of_knowledge_stops_in_the_players_draw_step()
    {
        var (game, policy) = WithWellOfKnowledge(Step.Draw);
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Text.Contains("Draw a card", StringComparison.OrdinalIgnoreCase));
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void Well_of_knowledge_doesnt_stop_in_the_upkeep()
    {
        var (game, policy) = WithWellOfKnowledge(Step.Upkeep);
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    /// <summary>Psychatog attacking, blockers declared, cards in hand to discard to it.</summary>
    (Game Game, MTGDuel.Server.Play.StopPolicy Policy) AfterBlocks(bool attacking, params string[] inHand)
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var tog = Put(game, corpus.Catalog.Definition("Psychatog"), Zone.Battlefield);
        foreach (var dealt in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(dealt, Zone.Library);
        foreach (var name in inHand)
            Put(game, corpus.Catalog.Definition(name), Zone.Hand);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        if (attacking)
            game.Emit(new AttackersDeclared(P0, [tog]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        return (game, new MTGDuel.Server.Play.StopPolicy());
    }

    [Fact]
    public void After_blocks_a_player_with_a_creature_in_combat_and_something_to_do_keeps_priority()
    {
        var (game, policy) = AfterBlocks(true, "Island", "Island");
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void After_blocks_with_no_creature_in_combat_priority_is_passed()
    {
        var (game, policy) = AfterBlocks(false, "Island", "Island");
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void After_blocks_with_nothing_to_do_priority_is_passed()
    {
        var (game, policy) = AfterBlocks(true);
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Engine round 926: attackers declared on the player's own turn, Parallax Wave ready to exile a blocker; Eternal
    // Dragon's upkeep-only return from the graveyard.

    (Game Game, MTGDuel.Server.Play.StopPolicy Policy) AfterAttacking(bool attacking, bool wave)
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var bear = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        if (wave)
        {
            var parallax = Put(game, corpus.Catalog.Definition("Parallax Wave"), Zone.Battlefield);
            game.Emit(new CountersChanged(parallax, "fade", 3));
        }
        var blocker = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(blocker, corpus.Catalog.Definition("Grizzly Bears"), P1, P1, Zone.Hand)));
        game.MoveToZone(blocker, Zone.Battlefield, P1);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        if (attacking)
            game.Emit(new AttackersDeclared(P0, [bear]));
        return (game, new MTGDuel.Server.Play.StopPolicy());
    }

    [Fact]
    public void After_attacking_a_player_with_something_to_do_keeps_priority_before_blocks()
    {
        var (game, policy) = AfterAttacking(attacking: true, wave: true);
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Without_an_attack_or_anything_to_do_the_attack_step_is_passed(bool attacking, bool wave)
    {
        var (game, policy) = AfterAttacking(attacking, wave);
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Theory]
    [InlineData(Step.Upkeep, false)]
    [InlineData(Step.Draw, true)]
    public void Eternal_dragon_stops_in_the_upkeep_with_the_mana_to_return_it(Step step, bool passed)
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var dragon = Put(game, corpus.Catalog.Definition("Eternal Dragon"), Zone.Graveyard);
        Put(game, corpus.Catalog.Definition("Ancient Tomb"), Zone.Battlefield);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, plains, Zone.Battlefield);
        game.Emit(new StepBegan(step, P0));
        var options = game.LegalActions(P0);
        Assert.Equal(!passed, options.OfType<ActivateAbility>().Any(a => a.Source == dragon));
        Assert.Equal(passed, new MTGDuel.Server.Play.StopPolicy().AutoPass(game.State, new ChooseAction(P0, options)));
    }

    [Theory]
    [InlineData(Step.BeginCombat, false)]
    [InlineData(Step.Upkeep, true)]
    public void Crew_before_declaring_attackers(Step step, bool passed)
    {
        var deck = new Deck("A", Enumerable.Repeat(corpus.Catalog.Definition("Plains"), 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        Put(game, corpus.Catalog.Definition("Greasefang, Okiba Boss"), Zone.Battlefield);
        var vehicle = Put(game, corpus.Catalog.Definition("Parhelion II"), Zone.Battlefield);
        game.Emit(new StepBegan(step, P0));
        var options = game.LegalActions(P0);
        Assert.Contains(options.OfType<ActivateAbility>(), a => a.Source == vehicle && a.Text == "Crew 4");
        Assert.Equal(passed, new MTGDuel.Server.Play.StopPolicy().AutoPass(game.State, new ChooseAction(P0, options)));
    }

    // Engine round 936: Skirk Prospector's "sacrifice a goblin: add {r}" isn't spent by payment, so with Goblin Lackey in
    // hand it's something to do: the main phase stops.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_sacrifice_mana_ability_with_a_spell_in_hand_stops_the_main_phase(bool lackey, bool passed)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Put(game, corpus.Catalog.Definition("Skirk Prospector"), Zone.Battlefield);
        if (lackey)
            Put(game, corpus.Catalog.Definition("Goblin Lackey"), Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(passed, new MTGDuel.Server.Play.StopPolicy().AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Engine round 995 (sweep backlog, r936): the same for tapping other permanents (Birchlore Rangers' "tap two untapped
    // elves you control: add one mana of any color"), and discard, mill or exile costs.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_tap_two_elves_mana_ability_with_a_spell_in_hand_stops_the_main_phase(bool lackey, bool passed)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Put(game, corpus.Catalog.Definition("Birchlore Rangers"), Zone.Battlefield);
        Put(game, corpus.Catalog.Definition("Birchlore Rangers"), Zone.Battlefield);
        if (lackey)
            Put(game, corpus.Catalog.Definition("Goblin Lackey"), Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(passed, new MTGDuel.Server.Play.StopPolicy().AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void With_the_setting_off_the_player_keeps_priority_after_acting()
    {
        var (game, policy) = JustPlayedALand();
        policy.Settings = policy.Settings with { SkipWhenNothingToDo = false };
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Engine round 905: "name a nonland card" takes any card's name, typed.

    [Fact]
    public void A_name_any_card_choice_carries_its_kind_and_the_typed_name()
    {
        var deck = new Deck("A", Enumerable.Repeat(corpus.Catalog.Definition("Island"), 40).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var open = new ChooseOne(new PlayerId(0), "Name a nonland card", ["Brainstorm"]) { AnyName = "NonlandCardName" };
        var prompt = Prompts.ToPrompt(7, game.State, open);
        Assert.Equal("NonlandCardName", prompt.AnyName);

        var typed = Prompts.ToResponse(open, new PromptAnswer(7, Text: " Doomsday "));
        Assert.Equal("Doomsday", typed.Text);
        // Text on a choice that takes only its options is ignored.
        var closed = new ChooseOne(new PlayerId(0), "Choose a color", ["White", "Blue"]);
        Assert.Null(Prompts.ToPrompt(8, game.State, closed).AnyName);
        Assert.Null(Prompts.ToResponse(closed, new PromptAnswer(8, Index: 1, Text: "Doomsday")).Text);

        // Recorded for replay with the name.
        Assert.Equal("Doomsday", RecordedResponse.From(typed).ToResponse().Text);

        // The playtest tool's name= answer, and its prompt text saying any name may be given.
        Assert.Equal("Doomsday", MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, null, null, null, null, false, "Doomsday").Text);
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(Prompts.ToPrompt(8, game.State, closed), null, null, null, null, false, "Doomsday"));
    }
    /// <summary>Phyrexian Dreadnought just entered, its trigger on the stack, two Islands untapped, and <paramref name="inHand"/>.</summary>
    (Game Game, MTGDuel.Server.Play.StopPolicy Policy) DreadnoughtTriggered(params string[] inHand)
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var dealt in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(dealt, Zone.Library);
        Put(game, island, Zone.Battlefield);
        Put(game, island, Zone.Battlefield);
        foreach (var name in inHand)
            Put(game, corpus.Catalog.Definition(name), Zone.Hand);
        Put(game, corpus.Catalog.Definition("Phyrexian Dreadnought"), Zone.Battlefield);
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        return (game, new MTGDuel.Server.Play.StopPolicy());
    }

    [Fact]
    public void A_players_own_new_trigger_gives_them_priority_when_they_can_respond_and_want_to()
    {
        var (game, policy) = DreadnoughtTriggered("Vision Charm");
        var asked = new ChooseAction(P0, game.LegalActions(P0));
        policy.Settings = policy.Settings with { AutoPassOwnSpells = false };
        Assert.False(policy.AutoPass(game.State, asked));
        // The user's report: their own Intrepid Rabbit's trigger stopped them each time.
        policy.Settings = policy.Settings with { AutoPassOwnSpells = true };
        Assert.True(policy.AutoPass(game.State, asked));
    }

    // The user's report: Ctrl held as they cast or activate keeps priority, for the spell and for the triggers of their own that come of it, and for that once.
    [Theory]
    [InlineData(true), InlineData(false)]
    public void Ctrl_held_as_something_is_cast_keeps_priority(bool duringTargets)
    {
        var (game, policy) = DreadnoughtTriggered("Vision Charm");
        ChooseAction Asked() => new(P0, game.LegalActions(P0));
        var cast = Asked().Options.OfType<CastSpell>().First();
        var empty = game.State with { Stack = [] };
        policy.Answered(empty, cast, holding: !duringTargets);
        if (duringTargets)
            policy.Hold();
        // What they just put on the stack, and passing on it the next that comes of it.
        Assert.False(policy.AutoPass(game.State, Asked()));
        policy.Answered(empty, new PassPriority());
        Assert.False(policy.AutoPass(game.State, Asked()));
        // The stack empty, it's over.
        policy.Answered(game.State, new PassPriority());
        policy.AutoPass(empty, Asked());
        policy.Answered(empty, new PassPriority());
        Assert.True(policy.AutoPass(game.State, Asked()));
        // Without Ctrl what they cast is passed at once.
        policy.Answered(empty, cast);
        Assert.True(policy.AutoPass(game.State, Asked()));
    }

    [Fact]
    public void A_players_own_new_trigger_is_passed_when_they_have_nothing_to_do()
    {
        var (game, policy) = DreadnoughtTriggered();
        Assert.True(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    [Fact]
    public void The_playtest_listing_shows_a_mana_ability_payment_doesnt_use_and_hides_plain_mana()
    {
        var prompt = new PromptView(50, 0, "action", "Respond, or pass",
            [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "mana", 7, "{T}, Discard your hand, Sacrifice Lion's Eye Diamond: Add three mana of any one color."),
             new ActionOption(2, "mana", 8, "Add {U}")]);
        var text = MTGDuel.Server.Assistant.PlaytestText.Decision(null, prompt);
        Assert.Contains("index 1: {T}, Discard your hand", text);
        Assert.DoesNotContain("index 2", text);
    }

    // Engine round 948: an attacker sent at a planeswalker (Jace, Mirror Mage), by the defender's index; the rest at the player.
    [Fact]
    public void An_attack_answer_can_aim_at_a_planeswalker()
    {
        var player = TargetRef.Of(new PlayerId(1));
        var jace = TargetRef.Of(new ObjectId(40));
        var decision = new ChooseAttackers(new PlayerId(0), [new ObjectId(10), new ObjectId(11)], [player, jace]);
        var response = Prompts.ToResponse(decision, new PromptAnswer(3, Objects: [10, 11], AttackAt: [1, 0]));
        Assert.Equal([new ObjectId(10), new ObjectId(11)], response.Objects);
        Assert.Contains((new ObjectId(10), jace), response.Attacks);
        Assert.Contains((new ObjectId(11), player), response.Attacks);
    }

    // Engine round 948: a cancel where the choice can't be backed out of (a sacrifice cost) is refused, not an empty answer.
    [Fact]
    public void A_cancel_on_a_choice_that_cant_be_cancelled_is_refused()
    {
        var prompt = new PromptView(7, 0, "targets", "Sacrifice", Candidates: [], Min: 1, Max: 1, Cancelable: false);
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, null, [], null, null, cancel: true));
    }

    // Batch 1026: after a land was played, a playtester's index 2 (meant for "Cast Mulldrifter", then for the Synthesizer's
    // ability) picked the option that had moved there; expect= names what was meant, and a mismatch is refused.
    [Fact]
    public void A_decide_whose_expected_text_doesnt_match_the_index_is_refused()
    {
        var prompt = new PromptView(7, 0, "action", "Play a land or cast a spell, or pass",
            Actions: [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "cast", 34, "Cast Mulldrifter"), new ActionOption(2, "cast", 34, "Cast Mulldrifter with evoke")]);
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, 2, null, null, null, false, expect: "Pass"));
        Assert.Equal(1, MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, 1, null, null, null, false, expect: "cast mulldrifter").Index);
        // Negative case: without expect= the index is taken as it is.
        Assert.Equal(2, MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, 2, null, null, null, false).Index);
    }

    // Engine round 1007 (batch 1006): "index=0" on an attackers decision was read as no attackers, and the attack was skipped.
    [Fact]
    public void An_index_on_a_picks_decision_is_refused()
    {
        var prompt = new PromptView(7, 0, "attackers", "Declare attackers");
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, 0, null, null, null, false));
        // Negative case: picks, even none, are an answer.
        Assert.Empty(MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, null, [], null, null, false).Objects);
    }

    // Engine round 977: Treasure's mana ability is spent by auto-payment when needed, whereas Gaea's Cradle's isn't.
    [Fact]
    public void Treasure_mana_ability_says_payment_uses_it_if_needed_while_Gaeas_Cradle_says_payment_doesnt_use_it()
    {
        var forest = corpus.Catalog.Definition("Forest");
        var deck = new Deck("A", Enumerable.Repeat(forest, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        var treasure = game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        var cradle = Put(game, corpus.Catalog.Definition("Gaea's Cradle"), Zone.Battlefield);

        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var treasureOpt = Assert.Single(prompt.Actions, a => a.Object == treasure.Value && a.Kind == "mana");
        var cradleOpt = Assert.Single(prompt.Actions, a => a.Object == cradle.Value && a.Kind == "mana");
        Assert.True(treasureOpt.AutoPay);
        Assert.False(cradleOpt.AutoPay);

        var text = MTGDuel.Server.Assistant.PlaytestText.Decision(null, prompt);
        Assert.Contains("payment uses it if needed", text);
        Assert.Contains("payment doesn't use it", text);
    }

    // Engine round 981: empty-stack priority in DeclareBlockers stops for a defender with castable instants even with no blockers declared.
    [Fact]
    public void DeclareBlockers_does_not_auto_pass_with_castable_instant_when_no_blockers_declared()
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var dealt in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(dealt, Zone.Library);
        Put(game, mountain, Zone.Battlefield);
        Put(game, corpus.Catalog.Definition("Lightning Bolt"), Zone.Hand);
        var attacker = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(attacker, corpus.Catalog.Definition("Grizzly Bears"), P1, P1, Zone.Battlefield)));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new AttackersDeclared(P1, [attacker]));

        var policy = new MTGDuel.Server.Play.StopPolicy();
        Assert.False(policy.AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Batch 1042: Deep-Cavern Bat died and the card it exiled from the opponent's hand went back with no log line.
    [Fact]
    public void A_card_returned_from_exile_to_hand_is_logged()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var card = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Exile);
        game.MoveToZone(card, Zone.Hand, P0);

        var line = MTGDuel.Server.Views.LogFormatter.Format(0, new ZoneMoved(card, Zone.Exile, Zone.Hand, P0), game.State, P0, revealAll: false);
        Assert.Contains("from exile", line?.Text);
    }

    // Engine round 981: a spell exiled from the stack (Spell Queller) is not logged as fizzled.
    [Fact]
    public void Spell_removed_from_stack_is_not_logged_as_fizzled()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        Assert.Null(MTGDuel.Server.Views.LogFormatter.Format(0, new Fizzled(1, Removed: true), game.State, P0, revealAll: false));
        Assert.NotNull(MTGDuel.Server.Views.LogFormatter.Format(0, new Fizzled(1, Removed: false), game.State, P0, revealAll: false));
    }

    // Engine round 1005 (batch 1004): a cleanup discard formatted in the same batch as the next turn's start read "t15" on turn 14.
    [Fact]
    public void A_log_line_carries_the_turn_it_happened_in()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var discard = new Note("You discarded a card");
        var next = new TurnBegan(game.State.Turn + 1, P0);
        IReadOnlyList<GameEvent> log = [new TurnBegan(game.State.Turn, P0), discard, next];
        game.Emit(next);
        Assert.Equal(game.State.Turn - 1, MTGDuel.Server.Views.LogFormatter.Format(1, discard, game.State, P0, revealAll: false, step: Step.Cleanup, log: log).Turn);
        // Negative case: the next turn's start is that turn's.
        Assert.Equal(game.State.Turn, MTGDuel.Server.Views.LogFormatter.Format(2, next, game.State, P0, revealAll: false, log: log).Turn);
    }

    // Engine round 982: player speed appears in both the board display and game log.
    [Fact]
    public void Speed_is_shown_in_board_display_and_log()
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new SpeedChanged(P0, 4, 1));
        var view = ViewProjector.Project(game.State, P0, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        Assert.Contains("speed 4 (max)", MTGDuel.Server.Assistant.PlaytestText.Board(view));
        var line = MTGDuel.Server.Views.LogFormatter.Format(0, new SpeedChanged(P0, 4, 1), game.State, P0, revealAll: false);
        Assert.NotNull(line);
        Assert.Contains("speed became 4 (Max speed)", line.Text);
    }

    // Engine round 982: attacking a planeswalker is shown in board display, blockers prompt, and attack log.
    [Fact]
    public void Attack_target_is_shown_when_planeswalkers_are_on_the_battlefield()
    {
        var forest = corpus.Catalog.Definition("Forest");
        var deck = new Deck("A", Enumerable.Repeat(forest, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var garruk = Put(game, corpus.Catalog.Definition("Garruk Wildspeaker"), Zone.Battlefield);
        var blocker = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        var attacker = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(attacker, corpus.Catalog.Definition("Grizzly Bears"), P1, P1, Zone.Battlefield)));
        var declared = new AttackersDeclared(P1, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(garruk)));
        game.Emit(declared);

        var log = MTGDuel.Server.Views.LogFormatter.Format(0, declared, game.State, P0, revealAll: false);
        Assert.NotNull(log);
        Assert.Contains("attacking Garruk Wildspeaker", log.Text);

        var view = ViewProjector.Project(game.State, P0, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        Assert.Contains("attacking Garruk Wildspeaker", MTGDuel.Server.Assistant.PlaytestText.Board(view));
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseBlockers(P0, [(blocker, attacker)]));
        Assert.Contains("attacking Garruk Wildspeaker", MTGDuel.Server.Assistant.PlaytestText.Decision(view, prompt));
    }

    // Engine round 983: what a resolving spell taps or untaps, and the creature a cipher card is encoded on, are logged
    // (Hidden Strings); the untap step's untapping and a land tapped for mana are not.
    [Fact]
    public void Resolving_untaps_and_cipher_encoding_are_logged()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var land = Put(game, island, Zone.Battlefield);
        var bear = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        var strings = Put(game, corpus.Catalog.Definition("Hidden Strings"), Zone.Exile);
        var untapped = new Untapped(land);
        var encoded = new ChoiceRecorded(strings, "EncodedOn", bear.Value.ToString());
        IReadOnlyList<GameEvent> log = [new ResolutionBegan(9), untapped, encoded, new Resolved(9), new StepBegan(Step.Untap, P0), untapped, new Tapped(land), new TappedForMana(land, P0)];
        Assert.Equal("Island untapped", MTGDuel.Server.Views.LogFormatter.Format(1, untapped, game.State, P0, revealAll: false, log: log)?.Text);
        Assert.Equal("Hidden Strings was encoded on Grizzly Bears", MTGDuel.Server.Views.LogFormatter.Format(2, encoded, game.State, P0, revealAll: false, log: log)?.Text);
        Assert.Null(MTGDuel.Server.Views.LogFormatter.Format(5, untapped, game.State, P0, revealAll: false, log: log));
        Assert.Null(MTGDuel.Server.Views.LogFormatter.Format(6, log[6], game.State, P0, revealAll: false, log: log));
    }

    // Engine round 984: a number outside the prompt's range is refused, not clamped (March of Wretched Sorrow's X).
    [Fact]
    public void An_out_of_range_number_is_refused()
    {
        var prompt = new PromptView(5, 0, "number", "Choose X", Min: 0, Max: 1);
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, null, null, null, 4, false));
        Assert.Equal(1, MTGDuel.Server.Assistant.PlaytestText.Answer(prompt, null, null, null, 1, false).Number);
    }

    // Engine round 987: an X spell the mana pays only at X = 0 says so (Secure the Wastes with one Plains makes no Warriors).
    [Theory]
    [InlineData(1, "Cast Secure the Wastes with X = 0")]
    [InlineData(3, "Cast Secure the Wastes")]
    public void An_X_spell_payable_only_at_zero_says_so(int plains, string expected)
    {
        var land = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(land, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, plains))
            Put(game, land, Zone.Battlefield);
        var secure = Put(game, corpus.Catalog.Definition("Secure the Wastes"), Zone.Hand);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        Assert.Equal(expected, Assert.Single(prompt.Actions, x => x.Kind == "cast" && x.Object == secure.Value).Text);
    }

    // Batch 1007: a Hullbreaker Horror trigger's stack line read "targeting #122" once its token target had left the game.
    [Theory]
    [InlineData(true, "targeting Treasure #")]
    [InlineData(false, "targeting Treasure")]
    public void A_stack_target_gone_from_the_game_keeps_its_name(bool gone, string said)
    {
        var forest = corpus.Catalog.Definition("Forest");
        var deck = new Deck("A", Enumerable.Repeat(forest, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        var treasure = game.State.Battlefield.Single(x => x.Card.Name == "Treasure").Id;
        var source = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        game.Emit(new Triggered(new StackItem(game.State.NextStackId, P1, source, StackKind.Triggered, [], [TargetRef.Of(treasure)], Description: "Return target")));
        if (gone)
        {
            game.MoveToZone(treasure, Zone.Graveyard);
            game.CheckStateAndTriggers();
        }
        var view = ViewProjector.Project(game.State, P0, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        var board = MTGDuel.Server.Assistant.PlaytestText.Board(view);
        // Negative case: still there, it's named as any permanent is (and not marked gone).
        Assert.Contains(said, board);
        Assert.Equal(gone, board.Contains("(gone)"));
    }

    // Batch 1018: Nykthos, Shrine to Nyx's devotion ability was marked AutoPay because its "{t}: add {c}" put Nykthos in
    // ManaPayment.Sources with AbilityIndex = -1.
    [Fact]
    public void Nykthos_devotion_ability_is_not_marked_auto_pay()
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, plains, Zone.Battlefield);
        Put(game, plains, Zone.Battlefield);
        var nykthos = Put(game, corpus.Catalog.Definition("Nykthos, Shrine to Nyx"), Zone.Battlefield);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var petal = Put(game, corpus.Catalog.Definition("Lotus Petal"), Zone.Battlefield);
        prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var heath = Put(game, corpus.Catalog.Definition("Fetid Heath"), Zone.Battlefield);
        prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        Assert.False(Assert.Single(prompt.Actions, a => a.Kind == "mana" && a.Object == nykthos.Value && a.AbilityIndex == 1).AutoPay);
        Assert.True(Assert.Single(prompt.Actions, a => a.Kind == "mana" && a.Object == petal.Value).AutoPay);
        Assert.True(Assert.Single(prompt.Actions, a => a.Kind == "mana" && a.Object == heath.Value && a.AbilityIndex == 1).AutoPay);
    }

    // Batch 1018: Enduring Ideal's epic emblem logged "You got a Enduring Ideal" and its sourceless upkeep trigger rendered
    // with a blank name on the stack.
    [Fact]
    public void Epic_emblem_logs_grammatically_and_names_its_stack_trigger()
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var emblemCard = new CardDefinition("Enduring Ideal emblem", ManaCost.Free, [], ["Emblem"], [], null, null, null, [], [], [], IsToken: false);
        var emblem = new GameObject(new ObjectId(game.State.NextObjectId), emblemCard, P0, P0, Zone.Command,
            Choices: ImmutableDictionary<string, string>.Empty.Add(Interpreter.EmblemTextKey, "You can't cast spells."));
        var created = new ObjectCreated(emblem);
        game.Emit(created);
        var logLine = MTGDuel.Server.Views.LogFormatter.Format(1, created, game.State, P0, revealAll: false)?.Text;
        Assert.Contains("got an Enduring Ideal emblem", logLine);

        game.Emit(new Triggered(new StackItem(game.State.NextStackId, P0, null, StackKind.Triggered, [], [], Description: "Enduring Ideal emblem trigger")));
        var view = ViewProjector.Project(game.State, P0, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        var board = MTGDuel.Server.Assistant.PlaytestText.Board(view);
        Assert.Contains("Enduring Ideal emblem trigger (Triggered,", board);
    }

    // Batch 1020: Chromatic Sphere's mana ability also draws a card, so StopPolicy must not auto-pass when cracking it
    // is the player's only available action.
    [Fact]
    public void Stop_policy_holds_priority_for_chromatic_sphere_draw()
    {
        var forest = corpus.Catalog.Definition("Forest");
        var deck = new Deck("A", Enumerable.Repeat(forest, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Put(game, forest, Zone.Battlefield);
        Put(game, corpus.Catalog.Definition("Chromatic Sphere"), Zone.Battlefield);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(new MTGDuel.Server.Play.StopPolicy().AutoPass(game.State, new ChooseAction(P0, game.LegalActions(P0))));
    }

    // Batch 1020: Tymaret, Chosen from Death (2/*) displayed as "2/" with blank toughness in hand.
    [Fact]
    public void Star_toughness_creature_displays_star_in_hand()
    {
        var swamp = corpus.Catalog.Definition("Swamp");
        var deck = new Deck("A", Enumerable.Repeat(swamp, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        Put(game, corpus.Catalog.Definition("Tymaret, Chosen from Death"), Zone.Hand);
        var view = ViewProjector.Project(game.State, P0, new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>()));
        var board = MTGDuel.Server.Assistant.PlaytestText.Board(view);
        Assert.Contains("2/*", board);
        Assert.DoesNotContain("2/ ", board);
    }

    // Playtest report (2026-12-18): Patchwork Beastie can't attack or block without delirium, and the card didn't show it.
    [Fact]
    public void A_permanent_shows_the_combat_limits_that_hold_on_it_now()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var beastie = Put(game, corpus.Catalog.Definition("Patchwork Beastie"), Zone.Battlefield);
        var context = new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>());
        var limits = ViewProjector.Project(game.State, P0, context).Objects.Single(x => x.Id == beastie.Value).Limits;
        Assert.Equal(["Can't attack", "Can't block"], limits);
        Assert.False(ViewProjector.Project(game.State, P0, context).Objects.Single(x => x.Id == beastie.Value).LostAbilities);
        // Negative case: with delirium (four card types in the graveyard) nothing is marked.
        foreach (var name in new[] { "Island", "Grizzly Bears", "Shock", "Divination" })
            Put(game, corpus.Catalog.Definition(name), Zone.Graveyard);
        Assert.Null(ViewProjector.Project(game.State, P0, context).Objects.Single(x => x.Id == beastie.Value).Limits);
    }

    // Playtest reports (2026-12-18/19): a card Clockwork Percussionist or Painter's Studio exiled that may be played wasn't
    // shown anywhere it could be played from.
    [Fact]
    public void A_card_in_exile_its_player_may_play_is_listed_with_its_source_and_when_it_runs_out()
    {
        var island = corpus.Catalog.Definition("Island");
        var deck = new Deck("A", Enumerable.Repeat(island, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        var studio = Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        var exiled = Put(game, corpus.Catalog.Definition("Shock"), Zone.Exile);
        var context = new ViewProjector.Context("m", 1, id => id.Value, _ => new ClockView(0, false), new Dictionary<ObjectId, List<string>>());
        Assert.Null(ViewProjector.Project(game.State, P0, context).Players[0].MayPlay);
        var card = game.State.Object(exiled);
        game.Emit(new PermissionGranted(new PlayPermission(exiled, P0, card.ZoneChangeCount, Interpreter.UntilEndOfNextTurnOf(P0), false, Source: studio)));
        var mayPlay = Assert.Single(ViewProjector.Project(game.State, P0, context).Players[0].MayPlay);
        Assert.Equal(new MayPlayView(exiled.Value, studio.Value, "Until the end of your next turn"), mayPlay);
        // Negative case: once the card has left exile, it's no longer listed.
        game.MoveToZone(exiled, Zone.Graveyard, P0);
        Assert.Null(ViewProjector.Project(game.State, P0, context).Players[0].MayPlay);
    }

    // Playtest report (2026-12-19): backing out of Turn Inside Out's target left the Mountain that paid for it tapped.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Backing_out_of_a_spells_target_leaves_its_land_untapped(bool byHand)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var me = new BackingOutOnce("Turn Inside Out");
        var game = Game.Start([deck, deck], [me, new PassiveAgent()], 3, handSize: 0);
        if (byHand)
            game.TapsForManaByHand = [P0];
        var land = Put(game, mountain, Zone.Battlefield);
        Put(game, corpus.Catalog.Definition("Grizzly Bears"), Zone.Battlefield);
        var spell = Put(game, corpus.Catalog.Definition("Turn Inside Out"), Zone.Hand);
        game.PlayTurn(P0);

        Assert.True(Assert.Single(me.Targets).Cancelable);
        Assert.Equal(Zone.Hand, game.State.Object(spell).Zone);
        Assert.False(game.State.Object(land).Tapped);
    }

    /// <summary>In the first main phase, casts the named spell once and backs out of its targets; passes otherwise.</summary>
    sealed class BackingOutOnce(string card) : IDecisionMaker
    {
        public readonly List<ChooseTargets> Targets = [];
        bool _tried;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose:
                    var cast = choose.Options.FindIndex(x => x is CastSpell c && state.Object(c.Card)?.Card.Name == card);
                    if (!_tried && cast >= 0 && state.Step == Step.Main1 && state.ActivePlayer == P0)
                    {
                        _tried = true;
                        return DecisionResponse.Choose(cast);
                    }
                    return DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority));
                case ChooseTargets targets:
                    Targets.Add(targets);
                    return targets.Cancelable ? new DecisionResponse(Cancel: true) : new DecisionResponse(Targets: [targets.Candidates[0]]);
                default:
                    return new DecisionResponse();
            }
        }
    }

    // Playtest report (2026-12-19): with a Plains in hand and nothing out, clicking Optimistic Scavenger should play the
    // Plains and cast it.
    [Theory]
    [InlineData("Plains", "Play Plains, then cast Optimistic Scavenger")]
    [InlineData("Mountain", null)]
    public void A_spell_one_land_short_is_offered_through_the_land(string land, string offered)
    {
        var deck = new Deck("A", Enumerable.Repeat(corpus.Catalog.Definition("Island"), 30).ToImmutableList());
        var me = new LandAssistProbe();
        var game = Game.Start([deck, deck], [me, new PassiveAgent()], 3, handSize: 0);
        var landId = Put(game, corpus.Catalog.Definition(land), Zone.Hand);
        var spell = Put(game, corpus.Catalog.Definition("Optimistic Scavenger"), Zone.Hand);
        game.PlayTurn(P0);

        var options = Assert.IsAssignableFrom<IReadOnlyList<ActionOption>>(me.Offered);
        if (offered is null)
            Assert.Empty(options);
        else
        {
            var option = Assert.Single(options);
            Assert.Equal(offered, option.Text);
            Assert.Equal(spell.Value, option.Object);
            Assert.True(option.ViaLand);
            Assert.True(me.First.Options[option.Index] is PlayLand play && play.Card == landId);
        }
        // The real game is untouched by the copies played to find it.
        Assert.Equal(Zone.Hand, game.State.Object(landId).Zone);
    }

    /// <summary>At its first priority in its main phase, records what LandAssist offers; passes throughout.</summary>
    sealed class LandAssistProbe : IGameDecisionMaker
    {
        public IReadOnlyList<ActionOption> Offered;
        public ChooseAction First;

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction choose && Offered is null && game.State.Step == Step.Main1)
                (Offered, First) = (MTGDuel.Server.Play.LandAssist.Options(game, choose), choose);
            return Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction choose ? DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority)) : new DecisionResponse();
    }
}

using System.Collections.Immutable;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// What a player reads for abilities and the stack (playtest reports, engine round 897): an activated ability offered by
/// its printed line, not its effect's type name ("Sequence"); a pain land's colored mana ability offered as mana; a
/// countered spell named in the log; and a split card cast as its second half neither "transformed" in the log nor
/// shown as that half while it's still in the hand.
/// </summary>
public sealed class AbilityWordingTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static readonly ViewProjector.Context Context = new("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());

    static ObjectId Put(Game game, CardDefinition card, PlayerId player, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, player);
        game.Emit(new SummoningSicknessCleared(player));
        return id;
    }

    Game Started()
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    ActionOption Option(Game game, ObjectId source)
    {
        var actions = game.LegalActions(P0);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, actions));
        return prompt.Actions!.Where(x => x.Object == source.Value).Last();
    }

    // User report 20261228-164623: a Mockingbird that had copied Persistent Marshstalker was drawn as a Mockingbird, and the log didn't say what it had become.
    [Fact]
    public void A_copy_is_shown_as_what_it_copied_and_the_log_says_so()
    {
        var game = Started();
        var factory = corpus.Catalog.Definition("Mishra's Factory");
        var copier = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var became = new BecameCopy(copier, factory, null);
        game.Emit(became);
        var shown = ViewProjector.Project(game.State, P1, Context).Objects.Single(x => x.Id == copier.Value);
        Assert.Equal(("Mishra's Factory", "Mishra's Factory", "Grizzly Bears"), (shown.Name, shown.CardName, shown.Copier));
        Assert.Equal("Grizzly Bears became a copy of Mishra's Factory", LogFormatter.Format(0, became, game.State, P1, false).Text);
        // Gone from the battlefield, it's itself again.
        game.MoveToZone(copier, Zone.Graveyard);
        var gone = ViewProjector.Project(game.State, P1, Context).Objects.Single(x => x.Id == copier.Value);
        Assert.Equal(("Grizzly Bears", null), (gone.CardName, gone.Copier));
    }

    // User report 20261228-170556: Cragflame was shown with a cost of 0.
    [Fact]
    public void A_token_shows_no_mana_cost()
    {
        var game = Started();
        var card = new CardDefinition("Cragflame", ManaCost.Free, ["Legendary"], ["Artifact"], ["Equipment"], null, null, null, [], [], [], IsToken: true);
        var token = Put(game, card, P0, Zone.Battlefield);
        var shown = ViewProjector.Project(game.State, P0, Context).Objects;
        Assert.Equal((null, 0), (shown.Single(x => x.Id == token.Value).ManaCost, shown.Single(x => x.Id == token.Value).TokenAbilities));
    }

    [Fact]
    public void An_activated_ability_is_offered_by_its_printed_line()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 2))
            Put(game, corpus.Catalog.Definition("Mountain"), P0, Zone.Battlefield);
        var factory = Put(game, corpus.Catalog.Definition("Mishra's Factory"), P0, Zone.Battlefield);
        var animate = Option(game, factory);
        Assert.Equal("activate", animate.Kind);
        Assert.StartsWith("{1}: This land becomes a 2/2", animate.Text);
        Assert.DoesNotContain("Sequence", animate.Text);
    }

    [Fact]
    public void An_activated_ability_on_the_stack_and_in_the_log_says_what_it_does_once()
    {
        var game = Started();
        Put(game, corpus.Catalog.Definition("Mountain"), P0, Zone.Battlefield);
        foreach (var _ in Enumerable.Range(0, 2))
            Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Graveyard);
        var lavamancer = Put(game, corpus.Catalog.Definition("Grim Lavamancer"), P0, Zone.Battlefield);
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == lavamancer);
        game.Take(activate, P0);
        var item = Assert.Single(game.State.Stack);
        Assert.Equal("Grim Lavamancer: This creature deals 2 damage to any target", item.Description);
        var line = LogFormatter.Format(0, new AbilityActivated(item), game.State, P0, true);
        Assert.NotNull(line);
        Assert.StartsWith("You activated Grim Lavamancer: This creature deals 2 damage to any target", line.Text);
        Assert.DoesNotContain("Grim Lavamancer: Grim Lavamancer", line.Text);
    }

    [Fact]
    public void A_pain_lands_colored_ability_is_mana_and_its_colorless_one_too_but_a_creature_land_animating_isnt()
    {
        var game = Started();
        var reef = Put(game, corpus.Catalog.Definition("Shivan Reef"), P0, Zone.Battlefield);
        var abilities = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == reef).ToList();
        Assert.NotEmpty(abilities);
        Assert.All(abilities, x => Assert.True(Prompts.IsManaAbility(game.State, x)));
        Put(game, corpus.Catalog.Definition("Mountain"), P0, Zone.Battlefield);
        var factory = Put(game, corpus.Catalog.Definition("Mishra's Factory"), P0, Zone.Battlefield);
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == factory), x => !Prompts.IsManaAbility(game.State, x));
    }

    // Round 998 (batch 997): Deathrite Shaman's "exile target land card from a graveyard. Add one mana of any color." was
    // listed as a mana ability, though a target puts it on the stack (rule 605.1a).
    [Theory]
    [InlineData("Deathrite Shaman", false)]
    [InlineData("Llanowar Elves", true)]
    public void An_ability_with_a_target_isnt_listed_as_a_mana_ability(string name, bool mana)
    {
        var game = Started();
        var creature = Put(game, corpus.Catalog.Definition(name), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, corpus.Catalog.Definition("Mountain"), P1, Zone.Graveyard);
        var abilities = Characteristics.AbilitiesOf(game.State, game.State.Object(creature));
        var producing = Enumerable.Range(0, abilities.Count).Where(i => abilities[i] is MTGRulesIR.Model.ActivatedAbility { Effect: { } e } && MTGRulesIR.Lowering.NodeWalker.Nodes(e).Any(x => x is MTGRulesIR.Model.AddMana))
            .Select(i => new ActivateAbility(creature, i, "")).ToList();
        Assert.NotEmpty(producing);
        // Negative case: Llanowar Elves' is a mana ability.
        Assert.All(producing, x => Assert.Equal(mana, Prompts.IsManaAbility(game.State, x)));
    }

    [Fact]
    public void A_fizzled_spell_and_a_resolved_permanent_are_named_in_the_log()
    {
        // (Round 963: "Stack item 7 fizzled", and nothing at all for a creature spell arriving.)
        var game = Started();
        var spell = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Take(new CastSpell(spell), P1);
        var item = Assert.Single(game.State.Stack);
        var log = game.Log.ToList();
        Assert.Equal("Grizzly Bears fizzled (its targets are gone or no longer legal)", LogFormatter.Format(log.Count, new Fizzled(item.Id), game.State, P0, true, log: log).Text);
        Assert.Equal("A spell or ability fizzled (its targets are gone or no longer legal)", LogFormatter.Format(0, new Fizzled(item.Id), game.State, P0, true).Text);
        game.ResolveStack();
        var arrived = game.Log.OfType<ZoneMoved>().Last(x => x.Object == spell);
        Assert.Equal("Grizzly Bears resolved and entered the battlefield", LogFormatter.Format(0, arrived, game.State, P0, true).Text);
    }

    [Fact]
    public void A_countered_spell_is_named_in_the_log()
    {
        var game = Started();
        var spell = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Take(new CastSpell(spell), P1);
        var item = Assert.Single(game.State.Stack);
        game.CounterSpell(spell);
        var line = LogFormatter.Format(0, new Countered(item.Id, P0, item), game.State, P0, true);
        Assert.Equal("Grizzly Bears was countered", line.Text);
        Assert.Equal([spell.Value], line.Objects);
        // An ability countered: its source's ability.
        var ability = item with { Spell = null, Source = spell, Kind = StackKind.Activated };
        Assert.Equal("Grizzly Bears's ability was countered", LogFormatter.Format(0, new Countered(item.Id, P0, ability), game.State, P0, true).Text);
        // Nothing known about it: no internal number.
        Assert.DoesNotContain("Stack item", LogFormatter.Format(0, new Countered(item.Id), game.State, P0, true).Text);
    }

    // Engine round 927: "counter target spell unless its controller pays {1}" (Daze) says in the log whether it was paid.
    [Fact]
    public void An_unless_payment_is_said_in_the_log()
    {
        var game = Started();
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Battlefield);
        var paid = LogFormatter.Format(0, new UnlessPaidDecided(P0, bears, true, "{1}"), game.State, P0, true);
        Assert.EndsWith("paid {1} for Grizzly Bears", paid.Text);
        Assert.Equal([bears.Value], paid.Objects);
        Assert.EndsWith("didn't pay the cost", LogFormatter.Format(0, new UnlessPaidDecided(P0, null, false), game.State, P0, true).Text);
    }

    // Engine round 928: a card returned from a graveyard to a hand (Ill-Gotten Gains) is said, by name.
    [Fact]
    public void A_card_returned_from_a_graveyard_to_a_hand_is_logged()
    {
        var game = Started();
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Graveyard);
        game.MoveToZone(bears, Zone.Hand);
        var moved = game.Log.OfType<ZoneMoved>().Last();
        var line = LogFormatter.Format(0, moved, game.State, P0, false);
        Assert.Contains("Grizzly Bears was returned to", line.Text);
        Assert.EndsWith("hand from " + game.State.Player(P1).Name + "'s graveyard", line.Text);
    }

    // A turn's first line is in its untap step, not the last turn's cleanup; before the first turn, the setup.
    [Fact]
    public void A_turn_begins_in_its_untap_step_and_the_game_in_its_setup()
    {
        var game = Started();
        Assert.Equal("Untap", LogFormatter.Format(0, new TurnBegan(game.State.Turn + 1, P0, false), game.State, P0, false).Step);
        Assert.Equal("Setup", LogFormatter.Format(0, new Note("x"), game.State with { Turn = 0 }, P0, false).Step);
        Assert.Equal(game.State.Step.ToString(), LogFormatter.Format(0, new Note("x"), game.State with { Turn = 3 }, P0, false).Step);
    }

    // Engine round 938: a room's door unlocked is said, by the door's name.
    [Theory]
    [InlineData(false, "Ticket Booth")]
    [InlineData(true, "Tunnel of Hate")]
    public void A_door_unlocked_is_logged_by_its_name(bool back, string door)
    {
        var game = Started();
        var room = Put(game, corpus.Catalog.Definition("Ticket Booth // Tunnel of Hate"), P1, Zone.Battlefield);
        Assert.EndsWith("unlocked " + door, LogFormatter.Format(0, new DoorUnlocked(room, back, false, P1), game.State, P0, false).Text);
    }

    // Engine round 944: the trigger of a door just unlocked is named by that door, not the room's other door.
    [Theory]
    [InlineData(true, false, "Ticket Booth triggered")]
    [InlineData(false, false, "Tunnel of Hate triggered")]
    public void A_rooms_trigger_after_a_door_is_unlocked_is_named_by_that_door(bool justUnlocked, bool back, string expected)
    {
        var game = Started();
        var room = Put(game, corpus.Catalog.Definition("Ticket Booth // Tunnel of Hate"), P1, Zone.Battlefield);
        var trigger = new Triggered(new StackItem(1, P1, room, StackKind.Triggered, [], []));
        List<GameEvent> log = justUnlocked ? [new DoorUnlocked(room, back, false, P1), trigger] : [new PriorityGiven(P1), trigger];
        var line = LogFormatter.Format(1, trigger, game.State, P0, false, log[0], null, log);
        Assert.NotNull(line);
        // Without a door just unlocked, the room as it shows (its other door, already unlocked, in this game).
        if (justUnlocked)
            Assert.StartsWith(expected, line.Text);
        else
            Assert.DoesNotContain("Ticket Booth triggered", line.Text);
    }

    // Engine round 937: "pay 4 life or put the card back" (Sylvan Library) names the card, to its owner only.
    [Fact]
    public void A_card_kept_or_put_back_for_a_payment_is_named_to_its_owner()
    {
        var game = Started();
        var library = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var card = Put(game, corpus.Catalog.Definition("Lightning Bolt"), P0, Zone.Hand);
        var e = new UnlessPaidDecided(P0, library, false, "4 life", card);
        Assert.EndsWith("didn't pay 4 life to keep Lightning Bolt", LogFormatter.Format(0, e, game.State, P0, false).Text);
        Assert.EndsWith("didn't pay 4 life to keep a card", LogFormatter.Format(0, e, game.State, P1, false).Text);
    }

    // Engine round 935: a face-down creature dealt damage, then died face down: the damage line, formatted after, still
    // doesn't name it; the line for its death does.
    [Fact]
    public void A_face_down_creature_stays_unnamed_in_lines_before_it_left()
    {
        var game = Started();
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new TurnedFace(bears, true));
        game.Emit(new DamageDealt(null, TargetRef.Of(bears), 2, true));
        var damage = game.Log.Count - 1;
        game.MoveToZone(bears, Zone.Graveyard);
        var log = game.Log.ToList();
        Assert.Contains("a face-down creature", LogFormatter.Format(damage, log[damage], game.State, P0, false, log: log).Text);
        Assert.DoesNotContain("Grizzly Bears", LogFormatter.Format(damage, log[damage], game.State, P0, false, log: log).Text);
        Assert.Contains("Grizzly Bears", LogFormatter.Format(damage, log[damage], game.State, P1, false, log: log).Text);
    }

    // Engine round 933: a revealed card taken from a library into a hand (Goblin Ringleader) is said; one drawn isn't.
    [Fact]
    public void A_revealed_card_put_into_a_hand_from_a_library_is_logged()
    {
        var game = Started();
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Library);
        var hidden = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Library);
        game.Emit(new Revealed([bears]));
        game.MoveToZone(bears, Zone.Hand);
        var log = game.Log.ToList();
        var line = LogFormatter.Format(log.Count - 1, log[^1], game.State, P0, false, log: log);
        Assert.Contains("Grizzly Bears was put into " + game.State.Player(P1).Name + "'s hand from", line.Text);
        game.MoveToZone(hidden, Zone.Hand);
        log = game.Log.ToList();
        Assert.Null(LogFormatter.Format(log.Count - 1, log[^1], game.State, P0, false, log: log)?.Text);
    }

    // Engine round 931: a permanent phasing out (Vision Charm on Mishra's Factory) or in is said.
    [Fact]
    public void Phasing_is_logged()
    {
        var game = Started();
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Battlefield);
        var gone = LogFormatter.Format(0, new PhaseChanged(bears, true), game.State, P0, true);
        Assert.EndsWith("Grizzly Bears phased out", gone.Text);
        Assert.Equal([bears.Value], gone.Objects);
        Assert.EndsWith("Grizzly Bears phased in", LogFormatter.Format(0, new PhaseChanged(bears, false), game.State, P0, true).Text);
    }

    [Fact]
    public void A_split_card_turned_to_its_second_half_to_be_cast_is_still_the_whole_card_in_hand_and_doesnt_transform_in_the_log()
    {
        var game = Started();
        var fireIce = Put(game, corpus.Catalog.Definition("Fire // Ice"), P0, Zone.Hand);
        game.Emit(new Transformed(fireIce));
        Assert.Null(LogFormatter.Format(0, new Transformed(fireIce), game.State, P0, true));
        var shown = ViewProjector.Project(game.State, P0, Context).Objects.Single(x => x.Id == fireIce.Value);
        Assert.Equal("Fire // Ice", shown.Name);
        Assert.False(shown.BackFace);
        // A permanent that transforms is still logged.
        var werewolf = Put(game, corpus.Catalog.Definition("Delver of Secrets"), P0, Zone.Battlefield);
        game.Emit(new Transformed(werewolf));
        Assert.EndsWith("transformed", LogFormatter.Format(0, new Transformed(werewolf), game.State, P0, true).Text);
        Assert.True(ViewProjector.Project(game.State, P0, Context).Objects.Single(x => x.Id == werewolf.Value).BackFace);
    }

    [Fact]
    public void A_batch_of_life_changes_logs_each_total_it_left()
    {
        var game = Started();
        var start = game.State.Player(P1).Life;
        var from = game.Log.Count;
        foreach (var _ in Enumerable.Range(0, 3))
            game.Emit(new LifeChanged(P1, -2, "damage"));
        game.Emit(new LifeChanged(P1, 1, "gain"));
        var lines = Enumerable.Range(from, 4).Select(i => LogFormatter.Format(i, game.Log[i], game.State, P0, true, game.Log[i - 1], null, game.Log).Text).ToList();
        Assert.EndsWith($"({start - 2})", lines[0]);
        Assert.EndsWith($"({start - 4})", lines[1]);
        Assert.EndsWith($"({start - 6})", lines[2]);
        Assert.EndsWith($"({start - 5})", lines[3]);
        // Without the log, it's the total now.
        Assert.EndsWith($"({start - 5})", LogFormatter.Format(from, game.Log[from], game.State, P0, true).Text);
    }

    [Fact]
    public void A_face_down_cast_is_labelled_apart_from_the_ordinary_one()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Battlefield);
        var angel = Put(game, corpus.Catalog.Definition("Exalted Angel"), P0, Zone.Hand);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var casts = prompt.Actions!.Where(x => x.Object == angel.Value && x.Kind == "cast").Select(x => x.Text).ToList();
        Assert.Contains("Cast Exalted Angel", casts);
        Assert.Contains("Cast Exalted Angel face down", casts);
        Assert.Equal(casts.Count, casts.Distinct().Count());
    }

    [Fact]
    public void A_players_sideboard_is_shown_to_them_alone_and_never_on_the_board()
    {
        // Engine round 906: the cards outside the game, which a wish offers by name.
        var island = corpus.Catalog.Definition("Island");
        var bolt = corpus.Catalog.Definition("Lightning Bolt");
        var game = Game.Start([new Deck("A", Enumerable.Repeat(island, 40).ToImmutableList(), [bolt]), new Deck("B", Enumerable.Repeat(island, 40).ToImmutableList())],
            [new PassiveAgent(), new PassiveAgent()], 3);
        var outside = game.State.OutsideOf(P0).Single();
        var mine = ViewProjector.Project(game.State, P0, Context);
        Assert.Contains(mine.Objects, x => x.Id == outside.Id.Value && x.Name == "Lightning Bolt" && x.Zone == "Outside");
        Assert.DoesNotContain(mine.Players.SelectMany(p => p.Hand.Concat(p.Graveyard).Concat(p.Exile)), x => x == outside.Id.Value);
        var theirs = ViewProjector.Project(game.State, new PlayerId(1), Context);
        Assert.DoesNotContain(theirs.Objects, x => x.Id == outside.Id.Value);
        Assert.False(ViewProjector.Visible(game.State, outside, new PlayerId(1)));
    }
    [Fact]
    public void A_morph_cast_face_down_is_nameless_to_the_opponent_on_the_stack_and_the_battlefield()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Battlefield);
        var angel = Put(game, corpus.Catalog.Definition("Exalted Angel"), P0, Zone.Hand);
        // Seen in hand first (a discard spell's reveal): that doesn't tell which card was cast face down.
        game.Emit(new Revealed([angel]));
        var faceDown = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == angel && x.Alternative != -1);
        game.Take(faceDown, P0);
        var onStack = ViewProjector.Project(game.State, P1, Context);
        Assert.DoesNotContain(onStack.Objects, x => x.Name == "Exalted Angel");
        Assert.DoesNotContain(onStack.Stack, x => x.Text.Contains("Exalted Angel"));
        game.ResolveStack();
        var view = ViewProjector.Project(game.State, P1, Context);
        Assert.DoesNotContain(view.Objects, x => x.Name == "Exalted Angel");
        Assert.Contains(ViewProjector.Project(game.State, P0, Context).Objects, x => x.Name == "Exalted Angel");
    }
    [Fact]
    public void Turning_a_morph_face_up_is_logged_by_name()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Battlefield);
        var angel = Put(game, corpus.Catalog.Definition("Exalted Angel"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == angel && x.Alternative != -1), P0);
        game.ResolveStack();
        var from = game.Log.Count;
        game.Emit(new TurnedFace(angel, false));
        var line = LogFormatter.Format(from, game.Log[from], game.State, P1, false);
        Assert.NotNull(line);
        Assert.Contains("turned Exalted Angel", line.Text);
        Assert.Contains("face up", line.Text);
    }

    [Fact]
    public void The_playtest_board_says_who_blocks_whom()
    {
        var game = Started();
        var bear = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Battlefield);
        var attacker = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var state = game.State;
        state = state.WithObject(state.Object(attacker) with { Attacking = true });
        state = state.WithObject(state.Object(bear) with { Blocking = attacker });
        var board = MTGDuel.Server.Assistant.PlaytestText.Board(ViewProjector.Project(state, P0, Context));
        Assert.Contains($"blocking #{attacker.Value}", board);
    }

    [Theory]
    [InlineData("You may shuffle this card into its owner's library?", "chose yes: You may shuffle this card into its owner's library?")]
    [InlineData(null, "chose yes")]
    public void A_may_answer_is_logged_with_what_was_asked(string question, string expected)
    {
        var game = Started();
        var line = LogFormatter.Format(0, new ChoiceMade(P1, "may", "yes", question), game.State, P0, false);
        Assert.NotNull(line);
        Assert.EndsWith(expected, line.Text);
    }

    [Fact]
    public void The_playtest_listing_says_whose_ability_each_option_is()
    {
        var game = Started();
        var first = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var second = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var view = ViewProjector.Project(game.State, P0, Context);
        // Two permanents of one name with the same ability: each option names the one it's of, as the board numbers them.
        var prompt = new PromptView(9, 0, "action", "Play a land or cast a spell, or pass",
            [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "activate", first.Value, "{1}: Pump"), new ActionOption(2, "activate", second.Value, "{1}: Pump")]);
        var text = MTGDuel.Server.Assistant.PlaytestText.Decision(view, prompt);
        Assert.Contains($"index 1: {{1}}: Pump (of Grizzly Bears #{first.Value})", text);
        Assert.Contains($"index 2: {{1}}: Pump (of Grizzly Bears #{second.Value})", text);
        // Passing is no one's.
        Assert.DoesNotContain("Pass (of", text);
    }

    [Fact]
    public void Energy_gained_and_paid_is_logged()
    {
        // Thriving Grubs' {e}{e} and Spontaneous Artist's "pay {e}" never showed in the log.
        var game = Started();
        Assert.Contains("got 2 energy", LogFormatter.Format(0, new EnergyChanged(P0, 2), game.State, P0, true).Text);
        Assert.Contains("paid 1 energy", LogFormatter.Format(0, new EnergyChanged(P0, -1), game.State, P0, true).Text);
    }

    // Sweep r998: getting Jace, Unraveler of Secrets' emblem was never logged, and the emblem showed no text.
    [Fact]
    public void Getting_an_emblem_is_logged_with_its_text()
    {
        var game = Started();
        var jace = Put(game, corpus.Catalog.Definition("Jace, Unraveler of Secrets"), P0, Zone.Battlefield);
        var minus = game.State.Object(jace).Card.Abilities.OfType<MTGRulesIR.Model.LoyaltyAbility>().Last();
        var before = game.Log.Count;
        Interpreter.Execute(minus.Effect, new EffectContext(game, P0, jace,
            new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var created = game.Log.Skip(before).OfType<ObjectCreated>().Single(x => x.Object.Zone == Zone.Command);
        Assert.Equal("You got a Jace, Unraveler of Secrets emblem: \"Whenever an opponent casts their first spell each turn, counter that spell.\"",
            LogFormatter.Format(0, created, game.State, P0, true).Text);
        // Negative case: a card created in a hand isn't an emblem got.
        var card = new ObjectCreated(new GameObject(new ObjectId(9999), corpus.Catalog.Definition("Plains"), P0, P0, Zone.Hand));
        Assert.DoesNotContain("emblem", LogFormatter.Format(0, card, game.State, P0, true)?.Text ?? "");
    }

    // Batch 1009: Mind Funeral's "put all cards revealed this way into your graveyard" was logged only as revealed.
    [Theory]
    [InlineData(false, "Plains was put into your graveyard from your library")]
    [InlineData(true, null)]
    public void A_card_put_into_a_graveyard_from_a_library_is_logged(bool milled, string said)
    {
        var game = Started();
        var plains = Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Graveyard);
        List<GameEvent> log = milled ? [new Milled(P0, plains)] : [];
        var moved = new ZoneMoved(plains, Zone.Library, Zone.Graveyard, P0);
        log.Add(moved);
        // Negative case: a mill is logged by its "milled" line alone.
        Assert.Equal(said, LogFormatter.Format(log.Count - 1, moved, game.State, P0, true, log: log)?.Text);
    }

    // Batch 1013: Bomat Courier's "exile the top card of your library face down. (You can't look at it.)" was named in its
    // controller's log each time. No one knows the card, its controller included; nor Necropotence's, by its ruling.
    [Theory]
    [InlineData("Bomat Courier", false)]
    [InlineData("Necropotence", false)]
    [InlineData("Gustha's Scepter", true)]
    public void A_card_exiled_face_down_unlooked_isnt_named(string exiler, bool known)
    {
        var game = Started();
        var source = Put(game, corpus.Catalog.Definition(exiler), P0, Zone.Battlefield);
        var top = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Hand);
        game.MoveToZone(top, Zone.Library, P0, position: 0);
        // (Shuffled to the top: a card no one has seen.)
        game.Emit(new LibraryShuffled(P0, [top, .. game.State.Player(P0).Library.Where(x => x != top)]));
        var exile = game.State.Object(source).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Exile>().First(x => x.Manner == "FaceDown");
        var exiled = exile with { Objects = new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Count, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Card", "ObjectKind")],
            Qualifiers: [new MTGRulesIR.Model.Qualifier("Top", false, "Position")], Zone: new MTGRulesIR.Model.ZoneRef("Library", new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You))), Count: new MTGRulesIR.Model.Fixed(1)) };
        // The card's own exile is noted unlooked as it's read.
        Assert.Equal(!known, Interpreter.Unlooked.TryGetValue(exile, out _));
        if (!known)
            Interpreter.Unlooked.AddOrUpdate(exiled, "(you can't look at it.)");
        var from = game.Log.Count;
        Interpreter.Execute(exiled, new EffectContext(game, P0, source, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        var log = game.Log.ToList();
        var lines = Enumerable.Range(from, log.Count - from).Select(i => LogFormatter.Format(i, log[i], game.State, P0, false, log: log)?.Text).Where(x => x is not null).ToList();
        // Negative case: a face-down card its exiler may look at (Gustha's Scepter's) is named to that player.
        Assert.Equal(known, lines.Any(x => x.Contains("Grizzly Bears")));
    }

    // Batch 1031: after Fabled Passage's search the log read "You looked at: Plains", then "Forest entered the battlefield":
    // the cards offered, seen as the choice is made, aren't a line; a look of its own still is.
    [Fact]
    public void A_searchs_offered_cards_arent_logged_as_a_look()
    {
        var game = Started();
        var plains = Put(game, corpus.Catalog.Definition("Plains"), P0, Zone.Library);
        var searched = new LibrarySearched(P0);
        var look = new Revealed([plains], P0);

        Assert.Null(LogFormatter.Format(1, look, game.State, P0, false, previous: searched));
        Assert.Equal("You looked at: Plains", LogFormatter.Format(1, look, game.State, P0, false)?.Text);
    }
}

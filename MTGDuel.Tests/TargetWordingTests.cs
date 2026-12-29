using System.Collections.Immutable;
using MTGDuel.Server.Assistant;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>
/// A target choice in the card's own terms ("Choose a creature you control to enchant"), the lone legal target picked for
/// the player where the card says whose it must be, and a card exiled until its exiler leaves shown under the exiler.
/// </summary>
public sealed class TargetWordingTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Answers every target choice with its first candidates, keeping each choice it was asked.</summary>
    sealed class Recorder : IDecisionMaker
    {
        public List<ChooseTargets> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return new DecisionResponse();
            Asked.Add(targets);
            return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId player, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, player);
        return id;
    }

    /// <summary>Sheltered by Ghosts cast with one creature of the player's own out and one of the opponent's.</summary>
    (Game Game, Recorder Me, ObjectId Aura, ObjectId Mine, ObjectId Theirs) ShelteredByGhosts()
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var me = new Recorder();
        var game = Game.Start([deck, deck], [me, new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, plains, P0, Zone.Battlefield);
        var bears = corpus.Catalog.Definition("Grizzly Bears");
        var mine = Put(game, bears, P0, Zone.Battlefield);
        var theirs = Put(game, bears, P1, Zone.Battlefield);
        var aura = Put(game, corpus.Catalog.Definition("Sheltered by Ghosts"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == aura), P0);
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        return (game, me, aura, mine, theirs);
    }

    [Fact]
    public void An_auras_target_and_its_triggers_say_what_they_are_and_what_for()
    {
        var (game, me, _, _, _) = ShelteredByGhosts();
        var texts = me.Asked.Select(x => TargetWording.Text(game.State, x)).ToList();
        Assert.Equal(["Choose a creature you control to enchant", "Choose a nonland permanent an opponent controls to exile"], texts);
    }

    [Fact]
    public void Picks_that_must_differ_say_so_and_two_alike_are_refused()
    {
        var plains = corpus.Catalog.Definition("Plains");
        var deck = new Deck("A", Enumerable.Repeat(plains, 30).ToImmutableList());
        var me = new Recorder();
        var game = Game.Start([deck, deck], [me, new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 6))
            Put(game, corpus.Catalog.Definition("Forest"), P0, Zone.Battlefield);
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Graveyard);
        var brute = Put(game, corpus.Catalog.Definition("Runeclaw Bear"), P0, Zone.Graveyard);
        var big = Put(game, corpus.Catalog.Definition("Hill Giant"), P0, Zone.Graveyard);
        var past = Put(game, corpus.Catalog.Definition("Seasons Past"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == past), P0);
        var before = game.State;
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        var asked = me.Asked.Single(x => x.Unlike is not null);
        Assert.Equal((3, 2), (asked.Candidates.Count, asked.Max));
        Assert.EndsWith(", no two with the same mana value", TargetWording.Text(before, asked));
        Assert.Equal("Runeclaw Bear has the same mana value as another you picked", TargetWording.Refused(before, asked, [TargetRef.Of(bears), TargetRef.Of(brute)]));
        Assert.Null(TargetWording.Refused(before, asked, [TargetRef.Of(brute), TargetRef.Of(big)]));
    }

    [Fact]
    public void The_one_creature_an_aura_may_enchant_is_picked_where_the_card_says_whose()
    {
        var (_, me, _, mine, _) = ShelteredByGhosts();
        var enchant = me.Asked[0];
        Assert.Equal([TargetRef.Of(mine)], enchant.Candidates);
        Assert.True(TargetWording.Obvious(enchant));
    }

    [Fact]
    public void Keywords_to_choose_from_are_in_words()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        Assert.Equal(["Double strike", "Trample", "Ward 2"], Prompts.ToPrompt(1, game.State, new ChooseOne(P0, "Choose a keyword", ["DoubleStrike", "Trample", "Ward 2"])).Choices);
    }

    // Report 20261229-155933.
    [Fact]
    public void The_one_opponent_is_picked_and_the_player_themselves_asked_about()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var ping = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(P1)], 1, 1) { Cancelable = true };
        Assert.True(TargetWording.AutoPick(game.State, ping));
        Assert.False(TargetWording.AutoPick(game.State, ping with { Candidates = [TargetRef.Of(P0)] }));
        Assert.False(TargetWording.AutoPick(game.State, ping with { Candidates = [TargetRef.Of(P0), TargetRef.Of(P1)] }));
    }

    // Report 20261229-154810.
    [Fact]
    public void A_counterspell_takes_the_opponents_one_spell_and_asks_about_the_players_own()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var bolt = corpus.Catalog.Definition("Lightning Bolt");
        var theirs = Put(game, bolt, P1, Zone.Stack);
        var mine = Put(game, bolt, P0, Zone.Stack);
        var counter = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(theirs)], 1, 1) { Cancelable = true };
        Assert.True(TargetWording.AutoPick(game.State, counter));
        Assert.False(TargetWording.AutoPick(game.State, counter with { Candidates = [TargetRef.Of(mine)] }));
        Assert.False(TargetWording.AutoPick(game.State, counter with { Candidates = [TargetRef.Of(theirs), TargetRef.Of(mine)] }));
        Assert.False(TargetWording.AutoPick(game.State, counter with { Min = 0 }));
    }

    [Fact]
    public void The_only_legal_discard_from_a_revealed_hand_still_prompts()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var creature = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Hand);
        var land = Put(game, corpus.Catalog.Definition("Plains"), P1, Zone.Hand);
        game.Emit(new Revealed([creature, land], P0));
        var discard = new ChooseTargets(P0, "Choose cards", [TargetRef.Of(creature)], 1, 1);
        Assert.False(TargetWording.AutoPick(game.State, discard));
        Assert.True(ViewProjector.Visible(game.State, game.State.Object(land), P0));
        Assert.True(TargetWording.AutoPick(game.State, discard with { Player = P1 }));
    }

    // Engine round 1006 (batch 1005): Stifle asked for "an activatedOrTriggeredAbility".
    [Theory]
    [InlineData("ActivatedOrTriggeredAbility", "an activated or triggered ability")]
    [InlineData("Creature", "a creature")]
    public void A_run_together_kind_is_worded_in_words(string kind, string noun)
    {
        // Negative case: a one-word kind reads as before.
        var slot = new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Target, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term(kind, "ObjectKind")]));
        Assert.Equal(noun, TargetWording.Noun(slot));
    }

    [Fact]
    public void Any_target_is_worded_as_the_card_says()
    {
        // Shock's "any target" read "Choose an any to deal damage to".
        var slot = new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Target, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Any", "ObjectKind")]));
        Assert.Equal("any target", TargetWording.Noun(slot));
        Assert.Equal("Choose any target", TargetWording.Text(null, new ChooseTargets(P0, TargetWording.Plain, [TargetRef.Of(new ObjectId(9))], 1, 1, null, slot)));
    }

    [Fact]
    public void A_plain_target_with_one_candidate_is_still_asked()
    {
        // "Target creature" names no side: the lone creature may be one the player didn't mean to hit.
        var slot = new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Target, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Creature", "CardType")]));
        var asked = new ChooseTargets(P0, TargetWording.Plain, [TargetRef.Of(new ObjectId(9))], 1, 1, null, slot, Cancelable: true);
        Assert.False(TargetWording.Obvious(asked));
        Assert.Equal("Choose a creature", TargetWording.Text(null, asked));
        // Two to choose from: asked, whatever the card says.
        Assert.False(TargetWording.Obvious(asked with { Candidates = [TargetRef.Of(new ObjectId(9)), TargetRef.Of(new ObjectId(10))] }));
    }

    [Fact]
    public void A_card_exiled_until_its_exiler_leaves_is_shown_under_the_exiler()
    {
        var (game, _, aura, _, theirs) = ShelteredByGhosts();
        Assert.Equal(Zone.Exile, game.State.Object(theirs)?.Zone ?? Zone.Exile);
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        var view = ViewProjector.Project(game.State, P0, context);
        var held = Assert.Single(view.Objects.Single(x => x.Id == aura.Value).Holding!);
        Assert.Equal(Zone.Exile.ToString(), view.Objects.Single(x => x.Id == held).Zone);
        Assert.All(view.Objects.Where(x => x.Id != aura.Value), x => Assert.Null(x.Holding));
    }

    [Fact]
    public void Damage_shows_as_marked_only_on_a_creature()
    {
        // Niv-Mizzet's ping on Teferi left "2 loyalty, 1 damage" on the board; damage to a planeswalker removes loyalty instead.
        var (game, _, _, mine, _) = ShelteredByGhosts();
        var walker = Put(game, corpus.Catalog.Definition("Teferi, Who Slows the Sunset"), P1, Zone.Battlefield);
        game.DealDamage(null, TargetRef.Of(walker), 1, combat: false);
        game.DealDamage(null, TargetRef.Of(mine), 1, combat: false);
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        var view = ViewProjector.Project(game.State, P0, context);
        Assert.Equal(0, view.Objects.Single(x => x.Id == walker.Value).Damage);
        Assert.Equal(1, view.Objects.Single(x => x.Id == mine.Value).Damage);
    }

    [Fact]
    public void A_face_down_permanent_is_named_only_to_whoever_may_look_at_it()
    {
        var (game, _, _, _, theirs) = ShelteredByGhosts();
        var plains = corpus.Catalog.Definition("Plains");
        var hidden = Put(game, plains, P1, Zone.Battlefield);
        var state = game.State.WithObject(game.State.Object(hidden)! with { FaceDown = true });
        var counter = new CountersChanged(hidden, "+1/+1", 1);
        string Said(PlayerId viewer, bool revealAll = false, GameState at = null) => LogFormatter.Format(1, counter, at ?? state, viewer, revealAll, null, Step.Main1)!.Text;
        // The opponent of its controller reads of a face-down creature, not the card (the playtest's manifested Plains).
        Assert.DoesNotContain("Plains", Said(P0));
        Assert.Contains("a face-down creature", Said(P0));
        Assert.DoesNotContain("Plains", LogFormatter.Format(1, counter, state, P0, false, null, Step.Main1)!.Cards ?? []);
        // Its controller may look at it; reveal-all shows everything.
        Assert.Contains("Plains", Said(P1));
        Assert.Contains("Plains", Said(P0, revealAll: true));
        // Turned face up (or gone from the battlefield, where only its last known self remains face down), it's named.
        var gone = state.WithObject(state.Object(hidden)! with { FaceDown = false });
        Assert.Contains("Plains", Said(P0, at: gone));
        // A face-up creature is named as before.
        Assert.Contains("Grizzly Bears", LogFormatter.Format(1, new CountersChanged(theirs, "+1/+1", 1), state, P0, false, null, Step.Main1)!.Text);
    }

    [Fact]
    public void A_face_down_creature_shows_its_counters_and_the_size_they_make_it()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var hidden = Put(game, corpus.Catalog.Definition("Plains"), P1, Zone.Battlefield);
        var state = game.State.WithObject(game.State.Object(hidden)! with { FaceDown = true, Counters = ImmutableDictionary<string, int>.Empty.Add("+1/+1", 1) });
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        // The playtest's manifested Plains with a counter, as its controller's opponent sees it: a 3/3 with no name.
        var seen = ViewProjector.Project(state, P0, context).Objects.Single(x => x.Id == hidden.Value);
        Assert.True(seen.Hidden);
        Assert.True(seen.FaceDown);
        Assert.Null(seen.Name);
        Assert.Equal((3, 3), (seen.Power, seen.Toughness));
        Assert.Equal((2, 2), (seen.BasePower, seen.BaseToughness));
        Assert.Equal(1, seen.Counters!["+1/+1"]);
        // Without the counter, a plain 2/2.
        var plain = ViewProjector.Project(state.WithObject(state.Object(hidden)! with { Counters = null }), P0, context).Objects.Single(x => x.Id == hidden.Value);
        Assert.Equal((2, 2), (plain.Power, plain.Toughness));
        Assert.Null(plain.Counters);
    }

    [Fact]
    public void A_quiet_stretch_is_told_to_say_nothing_and_its_marker_is_dropped()
    {
        Assert.Contains(PlaytestPrompt.NothingToReport, PlaytestPrompt.GoOn(checkIns: false));
        Assert.DoesNotContain(PlaytestPrompt.NothingToReport, PlaytestPrompt.GoOn(checkIns: true));
        Assert.Contains(PlaytestPrompt.NothingToReport, PlaytestPrompt.StretchDone(5, checkIns: false));
        Assert.Contains("two or three sentences", PlaytestPrompt.StretchDone(5, checkIns: true));
        foreach (var quiet in (string[])["(nothing to report)", " (Nothing to report). ", "`(nothing to report)`", "nothing to report", "**(nothing to report)**"])
            Assert.True(DuelAssistant.IsNothingToReport(quiet), quiet);
        foreach (var said in (string[])["Nothing looked wrong so far.", "(nothing to report) but the bot misplayed", "", null])
            Assert.False(DuelAssistant.IsNothingToReport(said), said);
    }

    [Fact]
    public void The_playtesters_picks_become_the_answer_its_decision_takes()
    {
        var blockers = new PromptView(7, 0, "blockers", "Declare blockers", Blocks: [new BlockOption(1, 9), new BlockOption(2, 9)]);
        var answer = MTGDuel.Server.Assistant.PlaytestText.Answer(blockers, null, [1], null, null, false);
        Assert.Equal(7, answer.Seq);
        Assert.Equal(new BlockOption(2, 9), Assert.Single(answer.Blocks!));
        // A pick that wasn't listed, or a decision answered with the wrong field, is refused rather than guessed.
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(blockers, null, [5], null, null, false));
        var action = new PromptView(8, 0, "action", "Play a land or cast a spell, or pass", Actions: [new ActionOption(0, "pass", null, "Pass"), new ActionOption(1, "land", 4, "Play Island")]);
        Assert.Throws<ArgumentException>(() => MTGDuel.Server.Assistant.PlaytestText.Answer(action, null, null, true, null, false));
        Assert.Equal(1, MTGDuel.Server.Assistant.PlaytestText.Answer(action, 1, null, null, null, false).Index);
        var targets = new PromptView(9, 0, "targets", "Choose a target", Candidates: [new TargetView(4, null), new TargetView(null, 1)], Min: 1, Max: 1, Cancelable: true);
        Assert.Equal(new TargetView(null, 1), Assert.Single(MTGDuel.Server.Assistant.PlaytestText.Answer(targets, null, [1], null, null, false).Targets!));
        Assert.True(MTGDuel.Server.Assistant.PlaytestText.Answer(targets, null, null, null, null, true).Cancel);
    }

    // The user's report: an 11/5 Vicious Clown showed its two counters, and not that five came of Chainsaw and two of its own trigger.
    [Fact]
    public void A_creatures_view_says_what_adds_to_its_power_and_toughness()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        var clown = Put(game, corpus.Catalog.Definition("Vicious Clown"), P0, Zone.Battlefield);
        ObjectView View() => ViewProjector.Project(game.State, P1, context).Objects.Single(x => x.Id == clown.Value);
        Assert.Null(View().Buffs);
        var saw = Put(game, corpus.Catalog.Definition("Chainsaw"), P0, Zone.Battlefield);
        game.Emit(new Attached(saw, clown));
        game.Emit(new CountersChanged(saw, "rev", 4));
        game.Emit(new CountersChanged(clown, "+1/+1", 2));
        foreach (var _ in Enumerable.Range(0, 2))
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(clown, 2, 0, [], game.State.Turn) { From = clown }));
        var shown = View();
        Assert.Equal([new BuffView("attached", "Chainsaw", 4, 0), new BuffView("turn", "own ability", 4, 0)], shown.Buffs.OrderBy(x => x.Kind, StringComparer.Ordinal));
        Assert.Equal(shown.Power, shown.BasePower + 2 + shown.Buffs.Sum(x => x.Power));
        Assert.Equal(shown.Toughness, shown.BaseToughness + 2 + shown.Buffs.Sum(x => x.Toughness));
        // What another permanent says of all of them, and a creature that nothing is said of.
        var anthem = Put(game, corpus.Catalog.Definition("Glorious Anthem"), P0, Zone.Battlefield);
        Assert.Contains(new BuffView("static", "Glorious Anthem", 1, 1), View().Buffs);
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1, Zone.Battlefield);
        Assert.Null(ViewProjector.Project(game.State, P1, context).Objects.Single(x => x.Id == bears.Value).Buffs);
    }

    // The user's report: a face-down creature attacked Kaito, and the screen drew nothing, for it wasn't told; and it had every planeswalker's loyalty as 0.
    [Fact]
    public void A_face_down_attackers_view_says_which_planeswalker_it_attacks()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        var kaito = Put(game, corpus.Catalog.Definition("Kaito, Bane of Nightmares"), P1, Zone.Battlefield);
        game.Emit(new CountersChanged(kaito, "loyalty", 4 - game.State.Object(kaito)!.CountersOf("loyalty")));
        var hidden = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P0, Zone.Battlefield);
        var state = game.State.WithObject(game.State.Object(hidden)! with { FaceDown = true, Attacking = true, AttackTarget = TargetRef.Of(kaito) });
        var seen = ViewProjector.Project(state, P1, context).Objects;
        Assert.True(seen.Single(x => x.Id == hidden.Value).Hidden);
        Assert.Equal(kaito.Value, seen.Single(x => x.Id == hidden.Value).AttackTarget?.Object);
        Assert.Equal(4, seen.Single(x => x.Id == kaito.Value).Loyalty);
    }

    [Fact]
    public void A_rooms_view_says_which_doors_are_unlocked()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var room = Put(game, corpus.Catalog.Definition("Surgical Suite // Hospital Room"), P0, Zone.Battlefield);
        var context = new ViewProjector.Context("m", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        IReadOnlyList<bool> Doors() => ViewProjector.Project(game.State, P1, context).Objects.Single(x => x.Id == room.Value).Doors!;
        // Neither door open (put onto the battlefield without being cast); then the first half's, as when it's cast; then both.
        Assert.Equal([false, false], Doors());
        game.Emit(new ChoiceRecorded(room, Game.DoorsChoice, "Front"));
        Assert.Equal([true, false], Doors());
        game.Emit(new ChoiceRecorded(room, Game.DoorsChoice, "Both"));
        Assert.Equal([true, true], Doors());
        // Manifested it's a 2/2 creature like any other, to the player who may look at it too (Unsettling Twins's Derelict Attic lay sideways with two locks).
        game.Emit(new TurnedFace(room, true));
        foreach (var viewer in new[] { P0, P1 })
        {
            var hidden = ViewProjector.Project(game.State, viewer, context).Objects.Single(x => x.Id == room.Value);
            Assert.True(hidden.FaceDown);
            Assert.Null(hidden.Doors);
        }
        // Anything else has no doors.
        Assert.Null(ViewProjector.Project(game.State, P1, context).Objects.First(x => x.Name == "Plains").Doors);
    }

    [Fact]
    public void An_exile_is_told_with_where_the_card_came_from()
    {
        var (game, _, _, _, theirs) = ShelteredByGhosts();
        string Said(Zone from) => LogFormatter.Format(1, new ZoneMoved(theirs, from, Zone.Exile, P1), game.State, P0, false, null, Step.Main1)!.Text;
        Assert.Equal("Grizzly Bears was exiled", Said(Zone.Battlefield));
        Assert.Matches("^Grizzly Bears was exiled from .+'s graveyard$", Said(Zone.Graveyard));
        Assert.Matches("^Grizzly Bears was exiled from .+'s library$", Said(Zone.Library));
        Assert.EndsWith("was exiled from the stack", Said(Zone.Stack));
    }

    [Fact]
    public void A_card_put_into_a_library_from_a_graveyard_is_named()
    {
        // Jötun Grunt's cumulative upkeep: public in the graveyard, so said; a card drawn back (library to hand) isn't.
        var (game, _, _, _, theirs) = ShelteredByGhosts();
        Assert.Matches("^Grizzly Bears was put into .+'s library from .+'s graveyard$",
            LogFormatter.Format(1, new ZoneMoved(theirs, Zone.Graveyard, Zone.Library, P1), game.State, P0, false, null, Step.Main1)!.Text);
        Assert.Null(LogFormatter.Format(1, new ZoneMoved(theirs, Zone.Hand, Zone.Library, P1), game.State, P0, false, null, Step.Main1)?.Text);
    }

    [Fact]
    public void A_card_put_into_a_graveyard_from_a_hand_is_named_unless_discarded()
    {
        // Gifts Ungiven's pile: said; a discard is told by its own line, so the move isn't told again.
        var (game, _, _, _, theirs) = ShelteredByGhosts();
        var moved = new ZoneMoved(theirs, Zone.Hand, Zone.Graveyard, P1);
        Assert.Matches("^Grizzly Bears was put into .+'s graveyard from .+'s hand$", LogFormatter.Format(1, moved, game.State, P0, false, null, Step.Main1, [new Passed(P0), moved])!.Text);
        Assert.Null(LogFormatter.Format(1, moved, game.State, P0, false, null, Step.Main1, [new Discarded(P1, theirs), moved])?.Text);
    }

    [Fact]
    public void A_surveil_names_the_cards_put_into_the_graveyard()
    {
        // Underground Mortuary's surveil 1: the card binned is named; one kept on top, only counted (as a scry always is).
        var (game, _, _, _, theirs) = ShelteredByGhosts();
        string Said(Scryed s) => LogFormatter.Format(1, s, game.State, P0, false, null, Step.Main1)!.Text;
        Assert.Matches("^.+ surveilled 1, putting Grizzly Bears into .+'s graveyard$", Said(new Scryed(P1, [], [theirs], Surveil: true)));
        Assert.Matches("^.+ surveilled 1$", Said(new Scryed(P1, [theirs], [], Surveil: true)));
        Assert.Matches("^.+ scried 1$", Said(new Scryed(P1, [], [theirs])));
    }

    [Fact]
    public void A_modal_land_played_as_its_back_face_isnt_said_to_transform()
    {
        // Lavaglide Pathway played: the play names the face; only a transforming permanent (Delver of Secrets) transforms.
        var (game, _, _, _, _) = ShelteredByGhosts();
        var pathway = Put(game, corpus.Catalog.Definition("Riverglide Pathway // Lavaglide Pathway"), P1, Zone.Battlefield);
        var delver = Put(game, corpus.Catalog.Definition("Delver of Secrets // Insectile Aberration"), P1, Zone.Battlefield);
        Assert.Null(LogFormatter.Format(1, new Transformed(pathway), game.State, P0, false, null, Step.Main1)?.Text);
        // As the log is read later, with the land turned to its back face (Searstep Pathway).
        game.Emit(new Transformed(pathway));
        Assert.Null(LogFormatter.Format(1, new Transformed(pathway), game.State, P0, false, null, Step.Main1)?.Text);
        Assert.EndsWith(" transformed", LogFormatter.Format(1, new Transformed(delver), game.State, P0, false, null, Step.Main1)!.Text);
    }

    [Fact]
    public void An_attack_with_its_defenders_is_saved_whole()
    {
        var (_, _, _, ours, theirs) = ShelteredByGhosts();
        var attack = new AttackersDeclared(P0, [ours], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(ours, TargetRef.Of(P1)));
        var node = MTGDuel.Server.Logs.EventJson.Event(attack)!;
        Assert.Null(node["error"]);
        Assert.Equal(1, (int?)node["targets"]?[ours.Value.ToString()]?["player"]);
        Assert.Equal(ours.Value, (int?)node["attackers"]?[0]);
        _ = theirs;
    }

    [Fact]
    public void A_log_line_carries_its_step_its_targets_and_its_card_names()
    {
        var (game, _, aura, _, theirs) = ShelteredByGhosts();
        var at = game.Log.ToList().FindIndex(e => e is Triggered);
        var line = LogFormatter.Format(at, game.Log[at], game.State, P0, false, game.Log[at - 1], Step.Main1);
        Assert.NotNull(line);
        Assert.Equal("Main1", line.Step);
        Assert.Equal(theirs.Value, Assert.Single(line.Targets!).Object);
        Assert.Contains("Sheltered by Ghosts", line.Cards!);
        Assert.Equal(aura.Value, line.Objects![0]);
        // A step's own line is of that step, whatever the step before it.
        var began = LogFormatter.Format(0, new StepBegan(Step.Draw, P0), game.State, P0, false, null, Step.Upkeep);
        Assert.True(began is null || began.Step == "Draw");
    }

    [Fact]
    public void A_card_in_a_graveyard_isnt_a_card_card()
    {
        // Wildest Dreams read "a card card in your graveyard".
        var you = new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You);
        var card = new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Target, new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Card", "ObjectKind")], Zone: new MTGRulesIR.Model.ZoneRef("Graveyard", you)));
        Assert.Equal("a card in your graveyard", TargetWording.Noun(card));
        // Negative case: a creature card still says "card".
        var creature = card with { Filter = card.Filter with { Kinds = [new MTGRulesIR.Model.Term("Creature", "CardType")] } };
        Assert.Equal("a creature card in your graveyard", TargetWording.Noun(creature));
    }

    // Batch 1011: Nahiri, the Harbinger's -2 ("exile target enchantment, tapped artifact, or tapped creature") asked for "an
    // enchantment tapped permanent", the three kinds read as one.
    [Fact]
    public void A_target_of_several_kinds_names_each()
    {
        var nahiri = corpus.Catalog.Definition("Nahiri, the Harbinger");
        var slot = nahiri.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ObjectSelector>().First(x => x.Quantifier == MTGRulesIR.Model.Quantifier.Target);
        Assert.Equal("an enchantment, tapped artifact, or tapped creature", TargetWording.Noun(slot));
        // Negative case: a target of one kind reads as before.
        Assert.Equal("a tapped creature", TargetWording.Noun(new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.Target,
            new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Creature", "CardType")], Qualifiers: [new MTGRulesIR.Model.Qualifier("Tapped", false, "TapState")]))));
    }

    // Batch 1014: Ranger Class at level 2 showed "1 class-level" (the counters gained after level 1).
    [Fact]
    public void A_class_shows_its_level()
    {
        var shown = ViewProjector.Shown(new Dictionary<string, int> { ["class-level"] = 1, ["+1/+1"] = 2 });
        Assert.Equal(2, shown[ViewProjector.ClassLevel]);
        Assert.False(shown.ContainsKey("class-level"));
        // Negative case: other counters are shown as they are.
        Assert.Equal(2, shown["+1/+1"]);
        var plain = new Dictionary<string, int> { ["Loyalty"] = 3 };
        Assert.Same(plain, ViewProjector.Shown(plain));
        // Batch 1016: Crater Hellion read "1 echo-paid" once its echo was paid.
        Assert.Empty(ViewProjector.Shown(new Dictionary<string, int> { ["echo-paid"] = 1 }));
    }

    [Fact]
    public void Citys_blessing_is_logged_and_visible_to_both_players()
    {
        var (game, _, _, _, _) = ShelteredByGhosts();
        var context = new ViewProjector.Context("test", 1, p => p.Value, _ => null, new Dictionary<ObjectId, List<string>>());
        Assert.All(ViewProjector.Project(game.State, P0, context).Players, p => Assert.False(p.CitysBlessing));

        var blessed = new DesignationGained(P0, "CitysBlessing");
        game.Emit(blessed);

        foreach (var viewer in new[] { P0, P1 })
        {
            var view = ViewProjector.Project(game.State, viewer, context);
            Assert.True(view.Players.Single(p => p.Id == P0.Value).CitysBlessing);
            Assert.False(view.Players.Single(p => p.Id == P1.Value).CitysBlessing);
            Assert.EndsWith(" got the city's blessing", LogFormatter.Format(0, blessed, game.State, viewer, false)?.Text);
        }
    }
}

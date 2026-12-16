using System.Collections.Immutable;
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
    public void The_one_creature_an_aura_may_enchant_is_picked_where_the_card_says_whose()
    {
        var (_, me, _, mine, _) = ShelteredByGhosts();
        var enchant = me.Asked[0];
        Assert.Equal([TargetRef.Of(mine)], enchant.Candidates);
        Assert.True(TargetWording.Obvious(enchant));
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
}

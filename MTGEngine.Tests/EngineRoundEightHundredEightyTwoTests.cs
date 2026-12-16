using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-two, from a playtest report: a player choosing targets for a spell they're casting
/// or an ability they're activating may back out (the duel screen's Cancel, or Escape). Targets come before any cost is paid
/// (601.2c), so the cast or activation simply doesn't happen: the card stays in the hand, nothing is tapped, and the player
/// keeps priority (a backed-out action isn't a stall, so backing out three times doesn't pass for them). Only those choices
/// may be backed out of: a triggered ability's targets, and a spell an effect casts, are asked as before.
/// </summary>
public sealed class EngineRoundEightHundredEightyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// In the first main phase, tries the named action <paramref name="tries"/> times, backing out of each choice of targets
    /// it may back out of (and answering the others with the opponent), then passes.
    /// </summary>
    sealed class BackingOutAgent(string card, int tries, bool activate = false) : IDecisionMaker
    {
        public readonly List<ChooseTargets> Targets = [];
        public int Priorities;
        int _tried;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when state.Step == Step.Main1 && state.ActivePlayer == P0:
                {
                    Priorities++;
                    var index = choose.Options.FindIndex(x => activate
                        ? x is ActivateAbility a && state.Object(a.Source)?.Card.Name == card
                        : x is CastSpell c && state.Object(c.Card)?.Card.Name == card);
                    if (_tried < tries && index >= 0)
                    {
                        _tried++;
                        return DecisionResponse.Choose(index);
                    }
                    return DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority));
                }
                case ChooseAction choose:
                    return DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority));
                case ChooseTargets targets:
                    Targets.Add(targets);
                    if (targets.Cancelable)
                        return new DecisionResponse(Cancel: true);
                    var opponent = targets.Candidates.FirstOrDefault(x => x.IsPlayer && x.Player == P1);
                    return DecisionResponse.Of([opponent.IsPlayer ? opponent : targets.Candidates[0]]);
                case YesNo:
                    return new DecisionResponse(Yes: false);
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker me) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new PassiveAgent(), 0);

    [Fact]
    public void Backing_out_of_a_spells_targets_leaves_it_in_hand_untapped_and_keeps_priority()
    {
        var me = new BackingOutAgent("Lightning Bolt", tries: 1);
        var game = Started(me);
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.PlayTurn(P0);

        var asked = Assert.Single(me.Targets);
        Assert.True(asked.Cancelable);
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.False(game.State.Object(mountain).Tapped);
        Assert.Equal(20, game.State.Player(P1).Life);
        // Asked again after backing out (the cast, then the priority it came back to).
        Assert.True(me.Priorities >= 2);
        Assert.DoesNotContain(game.Log, x => x is SpellCast);
    }

    [Fact]
    public void Backing_out_again_and_again_is_not_taken_as_passing()
    {
        // Three actions that change nothing are taken as a pass; backing out isn't one.
        var me = new BackingOutAgent("Lightning Bolt", tries: 5);
        var game = Started(me);
        Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.PlayTurn(P0);

        Assert.Equal(5, me.Targets.Count);
        Assert.All(me.Targets, x => Assert.True(x.Cancelable));
        // Each try came back to the player in the same main phase: five tries, then the pass.
        Assert.True(me.Priorities >= 6);
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void Backing_out_of_an_abilitys_targets_leaves_its_source_untapped()
    {
        var me = new BackingOutAgent("Prodigal Sorcerer", tries: 1, activate: true);
        var game = Started(me);
        var sorcerer = Put(game, Cards.Named("Prodigal Sorcerer"), 0);
        game.PlayTurn(P0);

        var asked = Assert.Single(me.Targets);
        Assert.True(asked.Cancelable);
        Assert.False(game.State.Object(sorcerer).Tapped);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void A_triggered_abilitys_targets_cant_be_backed_out_of()
    {
        // Flametongue Kavu's "when this creature enters, it deals 4 damage to target creature" (its own the only creature).
        var me = new BackingOutAgent("Flametongue Kavu", tries: 1);
        var game = Started(me);
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Mountain"), 0);
        var kavu = Put(game, Cards.Named("Flametongue Kavu"), 0, Zone.Hand);
        game.PlayTurn(P0);

        // The cast had no targets to choose; the trigger's choice was asked, not cancelable, and taken.
        var asked = Assert.Single(me.Targets);
        Assert.False(asked.Cancelable);
        Assert.Contains(game.Log, x => x is SpellCast cast && cast.Item.Source == kavu);
        Assert.Contains(game.Log, x => x is DamageDealt { Amount: 4 });
    }

    [Fact]
    public void A_cancel_answer_to_a_choice_that_isnt_cancelable_is_ignored()
    {
        // A spell taken outside a player's priority (as an effect or a test does) isn't theirs to back out of.
        var me = new CancellingAgent();
        var game = Started(me);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Assert.Equal(Zone.Stack, game.State.Object(bolt).Zone);
        Assert.False(Assert.Single(me.Asked).Cancelable);
    }

    /// <summary>Answers every choice of targets with Cancel (and the first candidate), whether or not it may.</summary>
    sealed class CancellingAgent : IDecisionMaker
    {
        public readonly List<ChooseTargets> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => Answer(targets),
            ChooseAction choose => DecisionResponse.Choose(choose.Options.FindIndex(x => x is PassPriority)),
            _ => new DecisionResponse(),
        };

        DecisionResponse Answer(ChooseTargets targets)
        {
            Asked.Add(targets);
            return new DecisionResponse(Targets: [targets.Candidates[0]], Cancel: true);
        }
    }
}

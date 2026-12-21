using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Council's dilemma outcomes counted per vote: Messenger Jays' counter per feather vote and draw-then-discard per quill vote,
/// Lieutenants of the Guard's counter or soldier per vote, Capital Punishment's sacrifice per death vote and discard per taxes vote.
/// </summary>
public sealed class StandingCouncilsDilemmaTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Votes(params int[] picks) : IDecisionMaker
    {
        readonly Queue<int> _picks = new(picks);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one => new DecisionResponse(Math.Min(_picks.Count > 0 ? _picks.Dequeue() : 0, one.Options.Count - 1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started(IDecisionMaker mine, IDecisionMaker theirs)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, mine, theirs, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, string name, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    static EffectContext Context(Game game, ObjectId? source = null) =>
        new(game, P0, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static Effect Triggered(string name) =>
        Cards.Named(name).Abilities.Select(x => x is LabeledAbility { Ability: { } inner } ? inner : x).OfType<TriggeredAbility>().Single().Effect;

    [Fact]
    public void Messenger_Jays_counts_feathers_and_quills()
    {
        var game = Started(new Votes(0), new Votes(1));
        var jays = Put(game, "Messenger Jays", P0);
        var hand = game.State.Player(P0).Hand.Count;
        var library = game.State.Player(P0).Library.Count;

        Interpreter.Execute(Triggered("Messenger Jays"), Context(game, jays));

        Assert.Equal(1, game.State.Object(jays).CountersOf("+1/+1"));
        Assert.Equal(library - 1, game.State.Player(P0).Library.Count);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Lieutenants_of_the_Guard_gets_a_counter_and_a_soldier()
    {
        var game = Started(new Votes(0), new Votes(1));
        var lieutenants = Put(game, "Lieutenants of the Guard", P0);

        Interpreter.Execute(Triggered("Lieutenants of the Guard"), Context(game, lieutenants));

        Assert.Equal(1, game.State.Object(lieutenants).CountersOf("+1/+1"));
        Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.Subtypes.Contains("Soldier") && x.IsToken);
    }

    [Fact]
    public void Capital_Punishment_sacrifices_for_each_death_vote()
    {
        var game = Started(new Votes(0), new Votes(0));
        var first = Put(game, "Grizzly Bears", P1);
        var second = Put(game, "Grizzly Bears", P1);
        var third = Put(game, "Grizzly Bears", P1);
        var hand = game.State.Player(P1).Hand.Count;

        var ctx = Context(game);
        foreach (var ability in Cards.Named("Capital Punishment").Abilities)
            if ((ability is LabeledAbility { Ability: SpellAbility labeled } ? labeled : ability as SpellAbility) is { } spell)
                ctx = Interpreter.Execute(spell.Effect, ctx);

        Assert.Equal(1, new[] { first, second, third }.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
        Assert.Equal(hand, game.State.Player(P1).Hand.Count);
    }
}

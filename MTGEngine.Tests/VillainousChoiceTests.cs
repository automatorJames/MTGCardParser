using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "Faces a villainous choice — A, or B": the player facing it picks (ChoiceOf's Chooser), and "they" and "that player" in
/// the options are them.
/// </summary>
public sealed class VillainousChoiceTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Picks(int pick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started(int opponentPicks)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new Picks(opponentPicks), 0);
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

    static EffectContext Context(Game game, Dictionary<IrNode, ImmutableList<TargetRef>> targets = null) =>
        new(game, P0, null, targets ?? new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_opponent_picks_the_dalek_emperors_outcome(int pick)
    {
        var game = Started(pick);
        var theirs = Put(game, "Grizzly Bears", P1);
        var effect = Cards.Named("The Dalek Emperor").Abilities.OfType<TriggeredAbility>().Single().Effect;

        Interpreter.Execute(effect, Context(game));

        Assert.Equal(pick == 0 ? Zone.Graveyard : Zone.Battlefield, game.State.Object(theirs).Zone);
        Assert.Equal(pick == 0 ? 0 : 1, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken));
    }

    [Fact]
    public void The_targeted_opponent_discards_three_for_great_intelligences_plan()
    {
        var game = Started(0);
        var choice = (ChoiceOf)Cards.Named("Great Intelligence's Plan").Abilities.OfType<SpellAbility>().Select(x => x.Effect).OfType<ChoiceOf>().Single();
        for (var i = 0; i < 4; i++)
            game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Basic("Mountain"), P1, P1, Zone.Hand)));
        var hand = game.State.Player(P1).Hand.Count;
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [choice.Chooser] = [TargetRef.Of(P1)] };

        Interpreter.Execute(choice, Context(game, targets));

        Assert.Equal(hand - 3, game.State.Player(P1).Hand.Count);
    }

    [Fact]
    public void The_shuffled_creatures_owner_loses_five_life_from_this_is_how_it_ends()
    {
        var game = Started(0);
        var theirs = Put(game, "Grizzly Bears", P1);
        var steps = ((Sequence)Cards.Named("This Is How It Ends").Abilities.OfType<SpellAbility>().Single().Effect).Steps;
        var target = ((PlayerSelector)((PlayerDoes)steps[0]).Player).Of;
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [target] = [TargetRef.Of(theirs)] };

        Interpreter.Execute(new Sequence(steps), Context(game, targets));

        Assert.Equal(Zone.Library, game.State.Object(theirs).Zone);
        Assert.Equal(15, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}

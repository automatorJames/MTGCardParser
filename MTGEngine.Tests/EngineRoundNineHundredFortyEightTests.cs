using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-eight, from a Sonnet subagent playtest: the bot animated Mutavault in its own
/// declare-attackers step, after attackers were declared, where the creature could neither attack nor block; Siege-Gang
/// Commander's ability went ahead with no goblin sacrificed when the sacrifice choice came back empty; and the bot put Burden
/// of Proof on its own creature with no Detective, shrinking it to 1/1.
/// </summary>
public sealed class EngineRoundNineHundredFortyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    [Theory]
    // At the beginning of combat: the time to animate it, to attack.
    [InlineData(Step.BeginCombat, false)]
    // In the declare-attackers step, attackers already declared: too late on its own turn.
    [InlineData(Step.DeclareAttackers, true)]
    public void Mutavault_animated_after_attackers_are_declared_is_pointless(Step step, bool pointless)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        var vault = Put(game, Cards.Named("Mutavault"), P0);
        Put(game, Cards.Basic("Plains"), P0);
        game.Emit(new StepBegan(step, P0));
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vault && x.Index == 1);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, animate));
    }

    sealed class Empty : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets { Prompt: "Sacrifice" } => DecisionResponse.Of(ImmutableList<TargetRef>.Empty),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void A_sacrifice_cost_answered_with_nothing_still_sacrifices_one()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Empty(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        var commander = Put(game, Cards.Named("Siege-Gang Commander"), P0);
        var pikers = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Goblin Piker"), P0)).ToList();
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Mountain"), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0) { game.ResolveStack(); game.CheckStateAndTriggers(); }
        var goblins = game.State.Battlefield.Count(x => x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Goblin"));
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == commander);
        game.Take(ability, P0);
        Assert.Equal(goblins - 1, game.State.Battlefield.Count(x => x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Goblin")));
    }

    [Theory]
    // No Detective of the player's: the aura is for the opponent's creature.
    [InlineData(false, Intent.Harm)]
    // A Detective to enchant: for the player's own.
    [InlineData(true, Intent.Help)]
    public void Burden_of_proof_helps_only_with_a_detective_to_enchant(bool detective, Intent intent)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), 0);
        var mine = Put(game, detective ? Cards.Named("Forensic Researcher") : Cards.Named("Goblin Piker"), P0);
        var theirs = Put(game, Cards.Named("Goblin Piker"), P1);
        var burden = Put(game, Cards.Named("Burden of Proof"), P0, Zone.Hand);
        var decision = new ChooseTargets(P0, "Enchant", [TargetRef.Of(mine), TargetRef.Of(theirs)], 1, 1, Source: burden);
        Assert.Equal(intent, TargetIntent.Of(game.State, decision).Intent);
    }
}

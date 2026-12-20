using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Choose one at random —" (no one is asked for the mode) and "a number from 0 to 6 chosen at random".</summary>
public sealed class RandomChoiceTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Recorder : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                Prompts.Add(one.Prompt);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Fact]
    public void Umaros_mode_is_chosen_at_random_not_asked()
    {
        var modes = new HashSet<string>();
        // (The fixture's seed is fixed; different opening hand sizes give the RNG different histories.)
        for (var handSize = 0; handSize < 12; handSize++)
        {
            var me = new Recorder();
            var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
            var game = GameExtensions.Started(deck, deck, me, new PassiveAgent(), handSize);
            game.Emit(new StepBegan(Step.Main1, P0));
            var umaro = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(umaro, Cards.Named("Umaro, Raging Yeti"), P0, P0, Zone.Hand)));
            game.MoveToZone(umaro, Zone.Battlefield, P0);
            var hand = game.State.Player(P0).Hand.Count;

            game.PlayTurn(P0);

            Assert.DoesNotContain(me.Prompts, x => x.Contains("mode", StringComparison.OrdinalIgnoreCase));
            modes.Add(game.State.Player(P1).Life < 20 || game.State.Battlefield.Any(x => x.Controller == P0 && x.Id != umaro && game.State.Object(x.Id) is { Card.IsCreature: true }) ? "damage"
                : game.State.Player(P0).Graveyard.Count > 0 ? "wheel" : "pump");
        }
        Assert.True(modes.Count >= 2, string.Join(",", modes));
    }

    [Fact]
    public void A_number_from_zero_to_six_chosen_at_random()
    {
        var seen = new HashSet<int>();
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        for (var i = 0; i < 40; i++)
        {
            var value = Quantities.Evaluate(new RandomNumber(new Fixed(0), new Fixed(6)), ctx);
            Assert.InRange(value ?? -1, 0, 6);
            seen.Add(value.Value);
        }
        Assert.True(seen.Count >= 4, string.Join(",", seen));
    }
}

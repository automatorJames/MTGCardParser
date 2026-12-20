using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Sacrifice that token unless you pay an amount of {e} equal to its mana value" (Satya, Aetherflux Genius): energy as the payment that saves it.</summary>
public sealed class EnergyUnlessPaidTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent(bool pays) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: pays),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static int LifeAfter(bool pays, int energy)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 30));
        var game = GameExtensions.Started(deck, deck, new Agent(pays), new PassiveAgent(), 0);
        if (energy > 0)
            game.Emit(new EnergyChanged(P0, energy));
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(new UnlessPaid(new LoseLife(new PlayerSelector(PlayerKind.You), new Fixed(5)), new PayCost(new PayEnergy(new Fixed(3)))), ctx);
        Assert.Equal(pays && energy >= 3 ? energy - 3 : energy, game.State.Player(P0).Energy);
        return game.State.Player(P0).Life;
    }

    [Fact]
    public void Paying_the_energy_prevents_it() => Assert.Equal(20, LifeAfter(pays: true, energy: 4));

    [Fact]
    public void Declining_lets_it_happen() => Assert.Equal(15, LifeAfter(pays: false, energy: 4));

    [Fact]
    public void Too_little_energy_cant_pay() => Assert.Equal(15, LifeAfter(pays: true, energy: 2));
}

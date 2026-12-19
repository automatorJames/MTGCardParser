using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (b1010): the payer tapped four lands for Soul Snuffers, an Elemental, and left Smokebraider's
    // Elemental-only mana unused. Restricted mana a spell may spend is spent before mana any spell could.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Smokebraiders_mana_pays_for_an_elemental_first(bool elemental)
    {
        var game = Start();
        var braider = Put(game, Cards.Named("Smokebraider"), P0, Zone.Battlefield);
        var swamps = Enumerable.Range(0, 4).Select(_ => Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield)).ToList();
        game.Emit(new SummoningSicknessCleared(P0));
        var spell = Put(game, Cards.Vanilla("Snuffer", "{2}{B}{B}", 3, 3, elemental ? "Elemental" : "Bear"), P0, Zone.Stack);
        Assert.True(game.PayMana(P0, ManaCost.Parse("{2}{B}{B}"), new ManaPayment.Purpose(Spell: game.State.Object(spell))));
        // Negative case: for a spell that isn't an Elemental, its mana can't be spent; the four Swamps pay.
        Assert.Equal(elemental, game.State.Object(braider).Tapped);
        Assert.Equal(elemental ? 2 : 4, swamps.Count(x => game.State.Object(x).Tapped));
    }

    // Batch 1012: Scavenger's Talent's "you may sacrifice three other nonland permanents. If you do, return a creature card"
    // went ahead with only two (and once with the Talent itself among them), and returned a creature each time.
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Scavengers_Talent_sacrifices_three_others_or_none(int others, bool returns)
    {
        var game = Start(new HeuristicAgent(1));
        var talent = Put(game, Cards.Named("Scavenger's Talent"), P0, Zone.Battlefield);
        var fodder = Enumerable.Range(0, others).Select(i => Put(game, Cards.Vanilla($"Bear {i}", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield)).ToList();
        var dead = Put(game, Cards.Vanilla("Big Bear", "{3}{G}", 4, 4, "Bear"), P0, Zone.Graveyard);
        var trigger = game.State.Object(talent).Card.Abilities.OfType<TriggeredAbility>().Last();
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, talent, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Equal(Zone.Battlefield, game.State.Object(talent).Zone);
        // Negative case: with two others, nothing is sacrificed and nothing returns.
        Assert.All(fodder, x => Assert.Equal(returns ? Zone.Graveyard : Zone.Battlefield, (game.State.Object(x) ?? game.State.LastKnownOf(x)).Zone == Zone.Battlefield && game.State.Object(x) is not null ? Zone.Battlefield : Zone.Graveyard));
        Assert.Equal(returns, game.State.Battlefield.Any(x => x.Card.Name == "Big Bear"));
    }
}

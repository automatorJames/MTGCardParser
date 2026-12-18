using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyFourTests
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

    static Game WithHand(params CardDefinition[] cards)
    {
        var game = Start();
        foreach (var held in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(held, Zone.Library, P0);
        foreach (var card in cards)
            Put(game, card, P0, Zone.Hand);
        return game;
    }

    [Fact]
    public void A_modal_double_faced_land_back_counts_as_a_land_when_keeping_a_hand()
    {
        // Mutavault, Sea Gate Restoration (a land on its back) and a free Mox: two lands and a play, a keep.
        var big = Cards.Vanilla("Big", "{4}{U}", 5, 5);
        var game = WithHand(Cards.Named("Mutavault"), Cards.Named("Sea Gate Restoration // Sea Gate, Reborn"), Cards.Named("Mox Amber"), big, big, big, big);
        Assert.True(Mulligans.Keep(game.State, new YesNo(P0, "Keep this opening hand?")));

        // Negative case: with a spell in its place, one land is a mulligan.
        var game2 = WithHand(Cards.Named("Mutavault"), big, Cards.Named("Mox Amber"), big, big, big, big);
        Assert.False(Mulligans.Keep(game2.State, new YesNo(P0, "Keep this opening hand?")));
    }

    static ObjectId Creature(Game game, CardDefinition card, PlayerId owner)
    {
        var id = Put(game, card, owner, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static readonly CardDefinition Mite = Cards.Vanilla("Phyrexian Mite", "{0}", 1, 1, "Phyrexian", "Mite") with { Keywords = ImmutableHashSet.Create("Toxic:1") };

    [Fact]
    public void The_bot_attacks_with_toxic_creatures_when_the_poison_getting_through_is_lethal()
    {
        // Nine toxic 1/1s against four 2/2 blockers, the opponent at 40 life and 9 poison: five get through, lethal.
        var game = Start();
        var mites = Enumerable.Range(0, 9).Select(_ => Creature(game, Mite, P0)).ToList();
        for (var i = 0; i < 4; i++)
            Creature(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        game.Emit(new LifeChanged(P1, 20, "test"));
        game.Emit(new PoisonChanged(P1, 9));
        Assert.Contains(CombatPlans.Attacks(game.State, P0), plan => plan.Count == 9);
        Assert.Equal(9, CombatPlans.SensibleAttack(game.State, P0, mites).Count);

        // Negative case: at no poison, nine counters aren't lethal, and the 1/1s stay home from the 2/2s.
        var game2 = Start();
        var mites2 = Enumerable.Range(0, 9).Select(_ => Creature(game2, Mite, P0)).ToList();
        for (var i = 0; i < 4; i++)
            Creature(game2, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        game2.Emit(new LifeChanged(P1, 20, "test"));
        Assert.DoesNotContain(CombatPlans.Attacks(game2.State, P0), plan => plan.Count > 0);
        Assert.Empty(CombatPlans.SensibleAttack(game2.State, P0, mites2));
    }

    sealed class Answering(Func<Decision, DecisionResponse> answer) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => answer(decision) ?? new DecisionResponse();
    }

    [Fact]
    public void March_of_Wretched_Sorrow_counts_cards_exiled_for_its_cost_in_X_and_payment()
    {
        // Two Swamps' mana and two black cards to exile: X can be 5, and X = 3 costs just {B} with both exiled.
        ObjectId target = default;
        var agent = new Answering(d => d switch
        {
            ChooseNumber => new DecisionResponse(Number: 3),
            ChooseTargets t when t.Prompt.StartsWith("Exile cards") => DecisionResponse.Of(t.Candidates),
            ChooseTargets t when t.Candidates.Contains(TargetRef.Of(target)) => DecisionResponse.Of([TargetRef.Of(target)]),
            _ => null,
        });
        var game = Start(agent);
        target = Creature(game, Cards.Vanilla("Big", "{4}{G}", 5, 5), P1);
        var march = Put(game, Cards.Named("March of Wretched Sorrow"), P0, Zone.Hand);
        var fodder = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Vanilla("Shade", "{B}{B}", 2, 2), P0, Zone.Hand)).ToList();
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == march);
        Assert.Equal(5, cast.MaxX);
        game.Take(cast, P0);
        game.ResolveStack();
        Assert.All(fodder, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
        Assert.Equal(3, game.State.Object(target).Damage);
        Assert.Equal(23, game.State.Player(P0).Life);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);

        // Negative case: with no black card to exile, two mana makes X at most 1.
        var game2 = Start();
        Creature(game2, Cards.Vanilla("Big", "{4}{G}", 5, 5), P1);
        var march2 = Put(game2, Cards.Named("March of Wretched Sorrow"), P0, Zone.Hand);
        Put(game2, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Hand);
        game2.Emit(new ManaAdded(P0, Color.Black, 2));
        Assert.Equal(1, Assert.Single(game2.LegalActions(P0).OfType<CastSpell>(), a => a.Card == march2).MaxX);
    }
}

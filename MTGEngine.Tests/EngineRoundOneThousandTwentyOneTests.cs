using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyOneTests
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

    static Game Start()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Batch 1021: Search spent Bloodtithe Harvester on -0/-0 after using its last Blood token.
    [Theory]
    [InlineData("Bloodtithe Harvester", false, true)]
    [InlineData("Bloodtithe Harvester", true, false)]
    [InlineData("Priest of the Haunted Edge", false, true)]
    [InlineData("Priest of the Haunted Edge", true, false)]
    public void Search_keeps_a_sacrifice_ability_that_would_shrink_by_zero(string name, bool stocked, bool pointless)
    {
        var game = Start();
        var source = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Cards.Vanilla("Elk", "{G}", 1, 1, "Elk"), P1, Zone.Battlefield);
        if (stocked && name == "Bloodtithe Harvester")
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Blood"), P0);
        if (stocked && name == "Priest of the Haunted Edge")
            Put(game, Cards.Named("Snow-Covered Swamp"), P0, Zone.Battlefield);

        var activation = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == source);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, activation));
    }

    // Open item: a Lotus Field made three white and needed only one Island to pay for Supreme Verdict.
    [Theory]
    [InlineData("{1}{W}{W}{U}", false)]
    [InlineData("{2}{W}{W}{U}", true)]
    public void Lotus_Field_leaves_an_unneeded_Plains_untapped(string symbols, bool needsPlains)
    {
        var game = Start();
        var plains = Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var field = Put(game, Cards.Named("Lotus Field"), P0, Zone.Battlefield);
        game.Emit(new Untapped(field));
        Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);

        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(symbols));
        Assert.NotNull(plan);
        Assert.Equal(needsPlains, plan.Any(p => p.Source.Id == plains));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Counted_mana_checks_creature_power_for_Leafkin_Avenger(int creatures, bool canPay)
    {
        var game = Start();
        Put(game, Cards.Named("Leafkin Avenger"), P0, Zone.Battlefield);
        if (creatures == 2)
            Put(game, Cards.Vanilla("Beast", "{3}{G}", 4, 4, "Beast"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Elk", "{G}", 3, 3, "Elk"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));

        Assert.Equal(canPay, game.PayMana(P0, ManaCost.Parse("{G}{G}")));
    }

    // Batch 1021: two Disenchants targeted the same Leyline while Rest in Peace was also in play.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Removal_prefers_a_permanent_that_is_not_already_going_to_be_destroyed(bool pending)
    {
        var game = Start();
        var leyline = Put(game, Cards.Named("Leyline of Sanctity"), P1, Zone.Battlefield);
        var restInPeace = Put(game, Cards.Named("Rest in Peace"), P1, Zone.Battlefield);
        var disenchant = Cards.Named("Disenchant");
        var inHand = Put(game, disenchant, P0, Zone.Hand);
        var effects = disenchant.SpellEffects.ToImmutableList();
        var slot = Assert.Single(TargetSlots.Of(effects)).Selector;
        var prompt = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(leyline), TargetRef.Of(restInPeace)], 1, 1, inHand, slot);
        var before = HeuristicAgent.Rank(game.State, prompt);
        if (pending)
        {
            var onStack = Put(game, disenchant, P0, Zone.Stack);
            game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P0, onStack, StackKind.Spell, effects, [TargetRef.Of(leyline)], Spell: onStack)));
        }

        var ranked = HeuristicAgent.Rank(game.State, prompt);
        Assert.Equal(pending ? TargetRef.Of(restInPeace) : before[0].Target, ranked[0].Target);
        Assert.Equal(!pending, ranked.Single(x => x.Target == TargetRef.Of(leyline)).Score >= 0);
    }

    // Batch 1021: sacrificing a Treasure returned a card exiled by Ugin even though both Spirits remained.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Each_Ugin_activation_returns_its_own_exiled_card_when_its_first_Spirit_leaves(bool uginLeaves, bool doubled)
    {
        var game = Start();
        var ugin = Put(game, Cards.Named("Ugin, the Ineffable"), P0, Zone.Battlefield);
        var ability = game.State.Object(ugin).Card.Abilities.OfType<LoyaltyAbility>().First();
        if (doubled)
            Put(game, Cards.Named("Doubling Season"), P0, Zone.Battlefield);
        var firstCard = game.State.Player(P0).Library[0];
        var secondCard = game.State.Player(P0).Library[1];
        Interpreter.ExecuteSteps([ability.Effect], new EffectContext(game, P0, ugin, new(ReferenceEqualityComparer.Instance)));
        var firstSpirits = game.State.Battlefield.Where(x => x.IsToken).Select(x => x.Id).ToHashSet();
        Interpreter.ExecuteSteps([ability.Effect], new EffectContext(game, P0, ugin, new(ReferenceEqualityComparer.Instance)));
        var secondSpirits = game.State.Battlefield.Where(x => x.IsToken && !firstSpirits.Contains(x.Id)).Select(x => x.Id).OrderBy(x => x.Value).ToList();
        Assert.Equal(doubled ? 2 : 1, secondSpirits.Count);
        var treasure = game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P1);

        game.Sacrifice(P1, treasure);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(firstCard).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(secondCard).Zone);

        if (uginLeaves)
            game.Destroy(ugin);
        game.Destroy(secondSpirits[^1]);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(firstCard).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(secondCard).Zone);

        game.Destroy(firstSpirits.MaxBy(x => x.Value));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(firstCard).Zone);
    }
}

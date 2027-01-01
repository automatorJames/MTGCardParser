
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandSevenTests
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

    // Sweep backlog (r1006 re-probe): "tap three untapped elves you control: add {g}{g}{g}" (Heritage Druid), "tap two untapped
    // elves you control: add one mana of any color" (Birchlore Rangers) never counted toward a payment.
    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Heritage_Druid_pays_by_tapping_summoning_sick_elves(int elves, bool pays)
    {
        var game = Start();
        var druid = Put(game, Cards.Named("Heritage Druid"), P0, Zone.Battlefield);
        var crew = new List<ObjectId> { druid };
        for (var i = 1; i < elves; i++)
            crew.Add(Put(game, Cards.Named("Elvish Visionary"), P0, Zone.Battlefield));
        // Negative case: two elves aren't enough.
        Assert.Equal(pays, game.PayMana(P0, ManaCost.Parse("{G}{G}{G}")));
        if (pays)
            Assert.All(crew, x => Assert.True(game.State.Object(x).Tapped));
    }

    // Batch 1006: the payer sacrificed a Treasure for Negate's {1}{U} with two Snow-Covered Islands untapped.
    [Theory]
    [InlineData("{1}{U}", false)]
    [InlineData("{2}{U}", true)]
    public void A_Treasure_is_spent_after_snow_lands(string cost, bool treasureSpent)
    {
        var game = Start();
        Put(game, Cards.Named("Snow-Covered Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Snow-Covered Island"), P0, Zone.Battlefield);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        var treasure = game.State.Battlefield.Single(x => x.Card.Name == "Treasure").Id;
        Assert.True(game.PayMana(P0, ManaCost.Parse(cost)));
        // Negative case: needed, it's spent.
        Assert.Equal(treasureSpent, game.State.Object(treasure) is not { Zone: Zone.Battlefield });
    }

    // Batch 1006: the payer tapped a Forest animated by Wind Zendikon for {G} with Thornwood Falls (under Fertile Ground)
    // untapped; the 2/2 flier couldn't attack.
    [Theory]
    [InlineData("{G}", false)]
    [InlineData("{G}{G}", false)]
    [InlineData("{G}{G}{G}", true)]
    public void An_animated_land_is_tapped_after_a_land_making_two(string cost, bool forestTapped)
    {
        var game = Start();
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        game.Emit(new Attached(Put(game, Cards.Named("Wind Zendikon"), P0, Zone.Battlefield), forest));
        var falls = Put(game, Cards.Named("Thornwood Falls"), P0, Zone.Battlefield);
        if (game.State.Object(falls).Tapped)
            game.Emit(new Untapped(falls));
        game.Emit(new Attached(Put(game, Cards.Named("Fertile Ground"), P0, Zone.Battlefield), falls));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Characteristics.Of(game.State, game.State.Object(forest)).IsCreature);
        Assert.True(game.PayMana(P0, ManaCost.Parse(cost)));
        Assert.True(game.State.Object(falls).Tapped);
        // Negative case: needed, it's tapped too.
        Assert.Equal(forestTapped, game.State.Object(forest).Tapped);
    }

    // Batch 1006: Chandra, Torch of Defiance's +1 exiled a Mountain, Search answered yes to casting it, and no damage was dealt.
    [Theory]
    [InlineData(true, 2, 18)]
    [InlineData(false, 2, 20)]
    [InlineData(false, 0, 18)]
    public void Chandra_deals_her_damage_when_the_card_exiled_is_a_land(bool land, int mana, int opponentLife)
    {
        var game = Start(new ScriptedAgent().Then((s, d) => d is YesNo ? new DecisionResponse(Yes: true) : null));
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        Put(game, land ? Cards.Basic("Mountain") : Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Library);
        var chandra = Put(game, Cards.Named("Chandra, Torch of Defiance"), P0, Zone.Battlefield);
        if (mana > 0)
            game.Emit(new ManaAdded(P0, Color.Green, mana));
        var plus = game.State.Object(chandra).Card.Abilities.OfType<LoyaltyAbility>().First();
        Interpreter.Execute(plus.Effect, new EffectContext(game, P0, chandra, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: a spell she may cast, and the "yes" takes it, so no damage. With no mana for it she can't, whatever is answered.
        Assert.Equal(opponentLife, game.State.Player(P1).Life);
    }

    // Batch 1006: Lavinia's "if no mana was spent to cast it, counter that spell" countered Greasefang cast for three mana
    // ("at least 0" was read for "no").
    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Graveyard)]
    public void Lavinia_counters_only_a_spell_cast_without_mana(bool free, Zone ends)
    {
        var game = Start();
        Put(game, Cards.Named("Lavinia, Azorius Renegade"), P1, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Hand);
        game.Take(new CastSpell(bear, Free: free), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Negative case: paid for, it resolves.
        Assert.Equal(ends, game.State.Object(bear)?.Zone ?? Zone.Graveyard);
    }

    // Batch 1006: Goldspan Dragon's granted Treasure ability was listed as "{T}, sacrifice: AddMana" (and an Eldrazi Scion's,
    // r998): a granted mana ability has no printed line, so its effect is put in words.
    [Fact]
    public void A_granted_mana_ability_is_described_in_words()
    {
        Assert.Equal("Add {C}", Interpreter.Describe(new AddMana([new ManaAmount(["{c}"])])));
        Assert.Equal("Add two mana of any one color", Interpreter.Describe(new AddMana([new ManaChoice(new Fixed(2), "AnyOneColor")])));
        // Negative case: other effects as before.
        Assert.Equal("Shuffle", Interpreter.Describe(new Shuffle()));
    }

    // Batch 1006: crewing Esika's Chariot was logged as "Search activated Esika's Chariot: Animate".
    [Fact]
    public void Crew_is_named_on_the_stack()
    {
        var game = Start();
        var chariot = Put(game, Cards.Named("Esika's Chariot"), P0, Zone.Battlefield);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Vanilla("Giant", "{3}{R}{R}", 4, 4, "Giant"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var crew = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == chariot
            && game.State.Object(chariot).Card.Abilities.ElementAtOrDefault(a.Index) is ActivatedAbility { Costs: [TapCreaturesWithPower, ..] });
        game.Take(crew, P0);
        Assert.Equal("Esika's Chariot: Crew 4", game.State.Stack.Last().Description);
    }
}

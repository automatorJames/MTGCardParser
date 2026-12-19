
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTenTests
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

    // An attacker that sends the creatures named and declines every payment, noting what it was asked to pay.
    sealed class TaxedAttacker : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public ImmutableList<ObjectId> Attackers { get; set; } = [];
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAttackers:
                    return new DecisionResponse(Objects: Attackers);
                case YesNo { Prompt: var said } when said.StartsWith("Pay ", StringComparison.Ordinal):
                    Asked.Add(said);
                    return new DecisionResponse(Yes: false);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    // Sweep b1008: the block tax asked "Pay {1} so 1 creature(s) may block?", naming neither the creatures nor which was kept
    // when not all could be paid for (Archangel of Tithes). The same for an attack tax (Ghostly Prison).
    [Theory]
    [InlineData(2, "Pay {2} for Ghostly Prison so First Bear (not Second Bear, which can't be paid for too) may attack?")]
    [InlineData(4, "Pay {4} for Ghostly Prison so First Bear and Second Bear may attack?")]
    public void A_combat_tax_names_the_creatures_it_pays_for(int forests, string prompt)
    {
        var attacker = new TaxedAttacker();
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), attacker, 0);
        Put(game, Cards.Named("Ghostly Prison"), P0, Zone.Battlefield);
        var first = Put(game, Cards.Vanilla("First Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        var second = Put(game, Cards.Vanilla("Second Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Battlefield);
        attacker.Attackers = [first, second];
        for (var i = 0; i < forests; i++)
            Put(game, Cards.Basic("Forest"), P1, Zone.Battlefield);
        game.PlayTurn(P1);
        // Negative case: with mana for both, neither is left out.
        Assert.Equal(prompt, Assert.Single(attacker.Asked));
    }

    // Batch 1009: Arni Brokenbrow's boast ("have Arni's base power become 1 plus the greatest power among other creatures you
    // control until end of turn") stayed after the turn: a base power set has no duration of its own, and the one around it was lost.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_base_power_set_until_end_of_turn_ends_with_the_turn(bool timed)
    {
        var game = Start();
        var arni = Put(game, Cards.Vanilla("Arni", "{2}{R}", 3, 3, "Human"), P0, Zone.Battlefield);
        var set = new SetStats(new Self(), "Power", new Fixed(1));
        Effect effect = timed ? new Lasting(set, new UntilPhase(new PhaseRef("EndOfTurn"))) : set;
        Interpreter.Execute(effect, new EffectContext(game, P0, arni, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var held = Assert.Single(game.State.Temporary, x => x.Target == arni);
        // Negative case: "its base power becomes 1" with no duration said holds for good.
        Assert.Equal(timed, held.UntilEndOfTurn is not null);
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(arni)).Power);
    }

    // Batch 1009: Search boasted Arni Brokenbrow from 3 power down to 2 ("base power becomes 1 plus the greatest power among other
    // creatures you control", its others 1/1s), paying {1} for less.
    [Theory]
    [InlineData(2, true)]
    [InlineData(5, false)]
    public void Setting_a_base_power_no_higher_is_pointless(int becomes, bool pointless)
    {
        var game = Start();
        var boast = new ActivatedAbility([new PayMana(["{1}"])], new Optional(new Lasting(new SetStats(new Self(), "Power", new Fixed(becomes)), new UntilPhase(new PhaseRef("EndOfTurn")))));
        var card = new CardDefinition("Booster", ManaCost.Parse("{2}{R}"), [], ["Creature"], ["Human"], 3, 3, null, [boast], [], [Color.Red]);
        var booster = Put(game, card, P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == booster);
        // Negative case: raised to 5, it's worth it.
        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, activate));
    }

    // Batch 1009: Matter Reshaper's "you may put that card onto the battlefield if it's a permanent card with mana value 3 or
    // less. Otherwise, put that card into your hand": declined, Chalice of the Void stayed on top of the library.
    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Battlefield)]
    public void Declining_Matter_Reshapers_card_puts_it_into_the_hand(bool take, Zone ends)
    {
        var game = Start(new ScriptedAgent().Then((s, d) => d is YesNo ? new DecisionResponse(Yes: take) : null));
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        var top = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Library);
        var reshaper = Put(game, Cards.Named("Matter Reshaper"), P0, Zone.Battlefield);
        var dies = game.State.Object(reshaper).Card.Abilities.OfType<TriggeredAbility>().First();
        Interpreter.Execute(dies.Effect, new EffectContext(game, P0, reshaper, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Negative case: taken, it's on the battlefield and not also put into the hand.
        Assert.Equal(ends, game.State.Object(top).Zone);
    }
}

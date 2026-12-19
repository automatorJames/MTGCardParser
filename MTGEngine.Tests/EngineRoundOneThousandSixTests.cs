
namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandSixTests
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

    // Sweep backlog (r1002 probe, re-run): "{t}, tap an untapped creature you control: add one mana of any color" (Springleaf
    // Drum, Citanul Stalwart, Loam Dryad, Jaspera Sentinel and four more) never counted toward a payment.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Springleaf_Drum_pays_by_tapping_a_creature(bool bear, bool pays)
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var drum = Put(game, Cards.Named("Springleaf Drum"), P0, Zone.Battlefield);
        var creature = bear ? Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield) : (ObjectId?)null;
        // Negative case: with no creature to tap, it pays nothing.
        Assert.Equal(pays, game.PayMana(P0, ManaCost.Parse("{G}{G}")));
        if (pays)
        {
            Assert.True(game.State.Object(drum).Tapped);
            Assert.True(game.State.Object(creature.Value).Tapped);
        }
    }

    // Batch 1005: Lim-Dûl's Vault put the five cards it looked at back on top in the order revealed ("on top in any order";
    // 401.4: cards put into a library together are ordered by their owner when the order isn't given).
    [Theory]
    [InlineData("Elk")]
    [InlineData("Ape")]
    public void Lim_Duls_Vault_lets_its_caster_order_the_cards(string chosenTop)
    {
        var asked = new List<string>();
        var agent = new ScriptedAgent()
            .Then((s, d) => { asked.Add(d.Prompt); return d is YesNo ? new DecisionResponse(Yes: false) : null; })
            .Then((s, d) => { asked.Add(d.Prompt + ":" + string.Join("/", (d as ChooseOne)?.Options ?? [])); return d is ChooseOne one ? DecisionResponse.Choose(one.Options.IndexOf(chosenTop)) : null; });
        var game = Start(agent);
        foreach (var card in game.State.Player(P0).Library.ToList())
            game.MoveToZone(card, Zone.Exile);
        foreach (var name in new[] { "Ape", "Bat", "Cat", "Dog", "Elk" })
            Put(game, Cards.Vanilla(name, "{1}{G}", 2, 2, name), P0, Zone.Library);
        var vault = Put(game, Cards.Named("Lim-Dûl's Vault"), P0, Zone.Hand);
        var spell = game.State.Object(vault).Card.Abilities.OfType<SpellAbility>().Single();
        Interpreter.Execute(spell.Effect, new EffectContext(game, P0, vault, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Both ways round: the card chosen is the one on top.
        Assert.True(chosenTop == game.State.Object(game.State.Player(P0).Library[0]).Card.Name, string.Join(" | ", asked) + " || " + string.Join(",", game.State.Player(P0).Library.Take(6).Select(x => game.State.Object(x).Card.Name)));
    }

    // Batch 1005: Search cast Thoughtseize at an empty hand, paying 2 life at 6 for nothing.
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Thoughtseize_isnt_cast_at_an_empty_hand(int cards, bool nothing)
    {
        var game = Start();
        foreach (var card in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        for (var i = 0; i < cards; i++)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P1, Zone.Hand);
        var seize = Put(game, Cards.Named("Thoughtseize"), P0, Zone.Hand);
        // Negative case: a card in hand may be worth taking.
        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P0, new CastSpell(seize)));
    }

    // Batch 1005: Search cast Embercleave mid-combat and attached it to a Fervent Champion left home, not the attacking Anax.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Embercleave_goes_on_the_attacker(bool inCombat)
    {
        var game = Start();
        var cleave = Put(game, Cards.Named("Embercleave"), P0, Zone.Battlefield);
        var home = Put(game, Cards.Vanilla("Giant", "{3}{R}{R}", 5, 5, "Giant"), P0, Zone.Battlefield);
        var attacker = Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), P0, Zone.Battlefield);
        if (inCombat)
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P0));
            game.Emit(new AttackersDeclared(P0, [attacker]));
        }
        var ability = game.State.Object(cleave).Card.Abilities.OfType<TriggeredAbility>().First();
        var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(ability.Effect).OfType<ObjectSelector>().First(x => x.Quantifier == Quantifier.Target);
        var decision = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(home), TargetRef.Of(attacker)], 1, 1, cleave, slot);
        var picked = new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, decision).Targets.Single();
        // Negative case: outside combat, the bigger creature.
        Assert.Equal(inCombat ? attacker : home, picked.Object);
    }
}


namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyThreeTests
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

    // Batch 992: with Prismatic Omen out, Flagstones of Trokair's "search for a Plains card" took a Forest from the library:
    // the search looked at library cards as though on the battlefield, where the Omen made them every basic land type.
    [Fact]
    public void Flagstones_of_Trokair_dying_under_Prismatic_Omen_fetches_only_a_Plains()
    {
        static string Fetched(bool omen)
        {
            var game = Start(new ScriptedAgent().Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of(t.Candidates.Take(1)) : null));
            if (omen)
                Put(game, Cards.Named("Prismatic Omen"), P0, Zone.Battlefield);
            var flagstones = Put(game, Cards.Named("Flagstones of Trokair"), P0, Zone.Battlefield);
            foreach (var id in game.State.Player(P0).Library.ToList())
                game.MoveToZone(id, Zone.Exile);
            Put(game, Cards.Basic("Forest"), P0, Zone.Library);
            game.MoveToZone(flagstones, Zone.Graveyard);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            return string.Join(",", game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsLand).Select(x => x.Card.Name));
        }
        Assert.Equal("", Fetched(omen: true));
        // Negative case: without the Omen, no Forest either.
        Assert.Equal("", Fetched(omen: false));
    }

    // Batch 992: "it deals 3 damage instead" lowered "it" as the creature dealt damage to ("Voja dealt 3 damage to Voja");
    // 14 cards (Shivan Fire, Torch the Tower, Cinder Strike, Acolyte of the Inferno …).
    [Fact]
    public void Frost_Bite_deals_its_damage_itself()
    {
        static (int Damage, bool FromTheSpell) Bite(bool snow)
        {
            var game = Start(new ScriptedAgent().Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of(t.Candidates.Take(1)) : null));
            var giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 5, 5, "Giant"), P1, Zone.Battlefield);
            if (snow)
                for (var i = 0; i < 3; i++)
                    Put(game, Cards.Named("Snow-Covered Mountain"), P0, Zone.Battlefield);
            var bite = Put(game, Cards.Named("Frost Bite"), P0, Zone.Hand);
            game.Emit(new ManaAdded(P0, Color.Red, 1));
            game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == bite), P0);
            game.ResolveStack();
            var dealt = Assert.Single(game.Log.OfType<DamageDealt>(), x => x.Target.Object == giant);
            return (dealt.Amount, dealt.Source == bite);
        }
        Assert.Equal((3, true), Bite(snow: true));
        // Negative case: without three snow permanents, 2 damage, from the spell too.
        Assert.Equal((2, true), Bite(snow: false));
    }

    // Batch 992: Casualties of War's planeswalker and creature modes chosen with only the bot's own to destroy.
    [Fact]
    public void A_destroy_mode_with_nothing_of_the_opponents_to_take_is_dead()
    {
        var game = Start();
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Plains"), P1, Zone.Battlefield);
        var modes = Cards.Named("Casualties of War").Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).OfType<MTGRulesIR.Model.Destroy>().Cast<MTGRulesIR.Model.Effect>().ToList();
        var creature = modes.Single(m => m is MTGRulesIR.Model.Destroy { Objects: MTGRulesIR.Model.ObjectSelector { Filter.Kinds: [{ Value: "Creature" }] } });
        var land = modes.Single(m => m is MTGRulesIR.Model.Destroy { Objects: MTGRulesIR.Model.ObjectSelector { Filter.Kinds: [{ Value: "Land" }] } });
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, creature, null));
        // Negative case: the opponent's land can be taken.
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, land, null));
    }

    // Batch 992: Saiba Trespassers' channel read just "Tap": its "those creatures don't untap" was a static ability of its
    // own, and the line's text went to neither.
    [Fact]
    public void Saiba_Trespassers_channel_reads_as_its_line_and_keeps_them_tapped()
    {
        var card = Cards.Named("Saiba Trespassers");
        var channel = card.Abilities.Select(a => a is ZoneAbility z ? z.Ability : a is MTGRulesIR.Model.LabeledAbility { Ability: var inner } ? inner : a).OfType<MTGRulesIR.Model.ActivatedAbility>().Single();
        Assert.StartsWith("Tap up to two target creatures", Interpreter.Describe(channel.Effect), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(MTGRulesIR.Lowering.NodeWalker.Nodes(channel.Effect), n => n is MTGRulesIR.Model.DoesntUntap);
        // Negative case: no static ability is left over.
        Assert.DoesNotContain(card.Abilities, a => a is MTGRulesIR.Model.StaticAbility { Effect: MTGRulesIR.Model.DoesntUntap });
    }
}

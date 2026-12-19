using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentyTwoTests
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

    // Sweep backlog: pay the filter's input from other sources. Tapped Swamps still count, and the opponent's does not.
    [Theory]
    [InlineData("Cabal Coffers", 3, true)]
    [InlineData("Cabal Coffers", 2, false)]
    [InlineData("Magus of the Coffers", 3, true)]
    [InlineData("Magus of the Coffers", 2, false)]
    public void A_counted_filter_can_pay_with_tapped_permanents_still_in_its_count(string name, int swamps, bool canPay)
    {
        var game = Start();
        var filter = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Swamp"), P1, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);

        Assert.Equal(canPay, game.PayMana(P0, ManaCost.Parse("{B}{B}{B}{B}{B}{B}")));
        Assert.Equal(canPay, game.State.Object(filter).Tapped);
        Assert.Equal(canPay ? swamps : 0, game.Log.OfType<ManaAdded>().Where(m => m.Source == filter).Sum(m => m.Amount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tarnation_Vista_filters_into_the_distinct_colors_of_monocolored_permanents(bool hasWhite)
    {
        var game = Start();
        var vista = Put(game, Cards.Named("Tarnation Vista"), P0, Zone.Battlefield);
        game.Emit(new Untapped(vista));
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Black creature", "{B}", 1, 1), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Two-color creature", "{W}{B}", 1, 1), P0, Zone.Battlefield);
        if (hasWhite)
            Put(game, Cards.Vanilla("White creature", "{W}", 1, 1), P0, Zone.Battlefield);

        Assert.Equal(hasWhite, game.PayMana(P0, ManaCost.Parse("{W}{B}")));
        Assert.Equal(hasWhite, game.State.Object(vista).Tapped);
    }

    // Batch 1022: Anax did not trigger a Runaway Steam-Kin with no counters.
    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public void Casting_Anax_grows_Steam_Kin_only_below_three_counters(int starting, int ending)
    {
        var game = Start();
        var steamKin = Put(game, Cards.Named("Runaway Steam-Kin"), P0, Zone.Battlefield);
        if (starting > 0)
            game.Emit(new CountersChanged(steamKin, "+1/+1", starting));
        var anax = Put(game, Cards.Named("Anax, Hardened in the Forge"), P0, Zone.Stack);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P0, anax, StackKind.Spell, [], [], Spell: anax)));
        game.CheckStateAndTriggers();
        Assert.Equal(starting < 3, game.State.Stack.Any(x => x.Source == steamKin));
        game.ResolveStack();
        Assert.Equal(ending, game.State.Object(steamKin).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(3, true, false)]
    [InlineData(4, false, true)]
    [InlineData(5, false, false)]
    public void Ayaras_Oathsworn_distinguishes_fewer_than_from_exactly(int count, bool fewer, bool exactly)
    {
        var game = Start();
        var oathsworn = Put(game, Cards.Named("Ayara's Oathsworn"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(oathsworn, "+1/+1", count));
        var ctx = EffectContext.Snapshot(game.State, P0, oathsworn);
        var comparisons = game.State.Object(oathsworn).Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)
            .OfType<HasCountersCondition>().ToList();
        Assert.Equal(fewer, Conditions.Evaluate(comparisons.First(x => x.Counters.Prefix == "FewerThan"), ctx));
        Assert.Equal(exactly, Conditions.Evaluate(comparisons.First(x => x.Counters.Prefix == "Exactly"), ctx));
    }

    // Batch 1022: Sleight of Hand was mistaken for a spell that could harm a creature.
    [Theory]
    [InlineData("Sleight of Hand", false, false)]
    [InlineData("Lightning Bolt", true, true)]
    [InlineData("Pyroclasm", false, true)]
    public void A_shield_is_held_unless_the_opposing_spell_can_harm_a_creature(string spell, bool targets, bool threat)
    {
        var game = Start();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{W}", 2, 2), P0, Zone.Battlefield);
        var card = Cards.Named(spell);
        var onStack = Put(game, card, P1, Zone.Stack);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, onStack, StackKind.Spell,
            card.SpellEffects.ToImmutableList(), targets ? [TargetRef.Of(bear)] : [], Spell: onStack)));

        Assert.Equal(threat, Restraint.UnderThreat(game.State, P0));
    }

    // Batch 1022: Battalion triggered once per other attacker while Boros Elite was still on the sidelines.
    [Theory]
    [InlineData("Boros Elite", false, 3, "Human", 0)]
    [InlineData("Boros Elite", true, 1, "Human", 0)]
    [InlineData("Boros Elite", true, 2, "Human", 1)]
    [InlineData("Boros Elite", true, 3, "Human", 1)]
    [InlineData("Paired Tactician", true, 1, "Warrior", 1)]
    [InlineData("Paired Tactician", true, 1, "Human", 0)]
    public void An_attack_together_triggers_once_only_when_the_source_and_enough_others_attack(
        string name, bool joins, int others, string type, int triggers)
    {
        var game = Start();
        var source = Put(game, Cards.Named(name), P0, Zone.Battlefield);
        var attackers = Enumerable.Range(0, others).Select(_ => Put(game, Cards.Vanilla(type, "{1}", 1, 1, type), P0, Zone.Battlefield)).ToList();
        if (joins)
            attackers.Add(source);
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        game.CheckStateAndTriggers();

        Assert.Equal(triggers, game.State.Stack.Count(x => x.Source == source));
    }
}

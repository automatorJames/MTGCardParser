using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-two: override batch 157 — damage prevention and replacement (rules 615 and 616).
/// The affected player or the affected permanent's controller chooses the order of the effects that would apply to
/// damage; a permanent's replacement applies once to all the damage of one event; damage that can't be prevented can
/// still be redirected, and some damage can't be either.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the given option; passes priority. Notes the damage-order questions it's asked.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public List<ChooseOne> Orders { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne { Prompt: Game.DamageOrderPrompt } order)
                Orders.Add(order);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: number ?? asked.Max),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static CardDefinition Bear(string name = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, 2, 2);

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    /// <summary>Deals damage from each source at once, as one combat damage step does.</summary>
    static void AtOnce(Game game, TargetRef target, bool combat, params (ObjectId Source, int Amount)[] portions)
    {
        using var damageEvent = game.DamageEvent();
        foreach (var (source, amount) in portions)
            game.DealDamage(source, target, amount, combat);
    }

    // ---- Bugs in cards already executable ----

    [Fact]
    public void UndergrowthChampionWithoutACounterIsDealtDamage()
    {
        var game = Started();
        var champion = Put(game, Cards.Named("Undergrowth Champion"), 0);
        var bear = Put(game, Bear(), 1);

        // "If damage would be dealt to this creature while it has a +1/+1 counter on it, prevent that damage and remove a
        // +1/+1 counter from this creature": with none on it, the damage is dealt.
        game.DealDamage(bear, TargetRef.Of(champion), 2, combat: false);
        Assert.Equal(2, game.State.Object(champion).Damage);

        game.Emit(new CountersChanged(champion, "+1/+1", 1));
        game.DealDamage(bear, TargetRef.Of(champion), 2, combat: false);
        Assert.Equal(2, game.State.Object(champion).Damage);
        Assert.Equal(0, Counters(game, champion));
    }

    [Fact]
    public void OathswornKnightLosesOneCounterToTwoBlockersAtOnce()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("Oathsworn Knight"), 0);
        var one = Put(game, Bear("One"), 1);
        var two = Put(game, Bear("Two"), 1);
        Assert.Equal(4, Counters(game, knight));

        // Damage from several sources at once is one event: all of it is prevented and one counter removed.
        AtOnce(game, TargetRef.Of(knight), combat: true, (one, 2), (two, 2));
        Assert.Equal(0, game.State.Object(knight).Damage);
        Assert.Equal(3, Counters(game, knight));

        // Two separate events remove one each.
        game.DealDamage(one, TargetRef.Of(knight), 2, combat: false);
        game.DealDamage(two, TargetRef.Of(knight), 2, combat: false);
        Assert.Equal(1, Counters(game, knight));
    }

    [Fact]
    public void UndergrowthChampionWithOneCounterPreventsAllOfOneEvent()
    {
        var game = Started();
        var champion = Put(game, Cards.Named("Undergrowth Champion"), 0);
        game.Emit(new CountersChanged(champion, "+1/+1", 1));
        var one = Put(game, Bear("One"), 1);
        var two = Put(game, Bear("Two"), 1);

        // The condition is read once for the event: the second blocker's damage is prevented too, though the counter is gone.
        AtOnce(game, TargetRef.Of(champion), combat: true, (one, 2), (two, 2));
        Assert.Equal(0, game.State.Object(champion).Damage);
        Assert.Equal(0, Counters(game, champion));
        Assert.Equal(Zone.Battlefield, game.State.Object(champion).Zone);
    }

    [Fact]
    public void UnpreventableDamageIsStillRedirected()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Pariah"), 0, attachTo: bear);
        game.Emit(new UnpreventableDamageCreated(new UnpreventableDamage(null, null, P1, CombatOnly: false, game.State.Turn)));

        // "Damage can't be prevented" stops prevention, not "all damage that would be dealt to you is dealt to enchanted creature instead".
        game.DealDamage(null, TargetRef.Of(P0), 3, combat: false);
        game.CheckStateAndTriggers();
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void AShieldCounterDoesntPreventUnpreventableDamage()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var source = Put(game, Bear("Source"), 1);
        game.Emit(new CountersChanged(bear, Game.ShieldCounter, 1));

        game.DealDamage(source, TargetRef.Of(bear), 1, combat: false);
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(0, Counters(game, bear, Game.ShieldCounter));

        // The shield counter's prevention is prevention: damage that can't be prevented gets through, and the counter is removed all the same (615.12, and the ruling on shield counters).
        game.Emit(new CountersChanged(bear, Game.ShieldCounter, 1));
        game.Emit(new UnpreventableDamageCreated(new UnpreventableDamage(null, null, P1, CombatOnly: false, game.State.Turn)));
        game.DealDamage(source, TargetRef.Of(bear), 1, combat: false);
        Assert.Equal(1, game.State.Object(bear).Damage);
        Assert.Equal(0, Counters(game, bear, Game.ShieldCounter));
    }

    [Fact]
    public void AShieldCounterPreventsAllOfOneEvent()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var one = Put(game, Bear("One"), 1);
        var two = Put(game, Bear("Two"), 1);
        game.Emit(new CountersChanged(bear, Game.ShieldCounter, 1));

        // Two blockers at once: all of the damage is prevented, and one shield counter removed.
        AtOnce(game, TargetRef.Of(bear), combat: true, (one, 2), (two, 2));
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.Equal(0, Counters(game, bear, Game.ShieldCounter));
    }

    [Fact]
    public void BrainspoilDestroysACreatureThatIsntEnchanted()
    {
        var game = Started();
        var blessed = Put(game, Bear("Blessed"), 1);
        Put(game, Cards.Named("Holy Strength"), 1, attachTo: blessed);
        var bear = Put(game, Bear(), 1);

        // "Destroy target creature that isn't enchanted": the enchanted one can't be the target.
        Cast(game, Cards.Named("Brainspoil"));
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(blessed).Zone);
    }

    [Fact]
    public void VolcanoHellionsDamageCantBePrevented()
    {
        var game = Started(new EagerAgent(number: 3));
        var bear = Put(game, Bear(), 1);
        Shield(game, P1, TargetRef.Of(bear), 4);
        Shield(game, P0, TargetRef.Of(P0), 4);

        // "When this creature enters, it deals an amount of damage of your choice to you and target creature. The damage
        // can't be prevented." The rule holds as that damage is dealt, not only after it.
        var hellion = Put(game, Cards.Named("Volcano Hellion"), 0);
        Settle(game);
        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);

        // Only that damage: the creature's damage afterwards can be prevented.
        game.DealDamage(hellion, TargetRef.Of(P0), 2, combat: false);
        Assert.Equal(17, game.State.Player(P0).Life);
    }

    // ---- The order of several effects (rule 616.1) ----

    /// <summary>A "prevent the next <paramref name="amount"/> damage that would be dealt to it this turn" shield.</summary>
    static void Shield(Game game, PlayerId controller, TargetRef to, int amount) =>
        game.Emit(new ShieldCreated(new PreventionShield(0, controller, null, amount, false, [to], null, null, null, game.State.Turn)));

    [Theory]
    [InlineData(0, 18)]
    [InlineData(1, 20)]
    public void TheAffectedPlayerOrdersADoublingAndAShield(int pick, int life)
    {
        var you = new EagerAgent();
        var them = new EagerAgent(false, pick);
        var game = Started(you, them);
        Put(game, Cards.Named("Furnace of Rath"), 0);
        var bear = Put(game, Bear(), 0);
        Shield(game, P1, TargetRef.Of(P1), 4);

        // 3 damage to P1: doubled to 6 then 4 of it prevented, or 3 prevented then nothing left to double. P1 chooses.
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(life, game.State.Player(P1).Life);
        var order = Assert.Single(them.Orders);
        Assert.Equal(2, order.Options.Count);
        Assert.Empty(you.Orders);
        Assert.Equal(pick == 0 ? [] : [1], game.State.ShieldList.Select(x => x.Remaining ?? 0));
    }

    [Fact]
    public void PlainPreventionAsksNothing()
    {
        var them = new EagerAgent(false);
        var game = Started(null, them);
        var bear = Put(game, Bear(), 0);
        var dawn = Put(game, Cards.Named("Dawn Elemental"), 1);
        Cast(game, Cards.Named("Inspire Awe"));

        // Two effects that each prevent all of it and do nothing else: the order can't matter.
        game.DealDamage(bear, TargetRef.Of(dawn), 2, combat: true);
        Assert.Equal(0, game.State.Object(dawn).Damage);
        Assert.Empty(them.Orders);
    }

    [Fact]
    public void DamageThatCantBePreventedLeavesTheShield()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Shield(game, P1, TargetRef.Of(P1), 4);
        game.Emit(new UnpreventableDamageCreated(new UnpreventableDamage(null, null, P0, CombatOnly: false, game.State.Turn)));

        // "Damage can't be prevented this turn": the shield isn't used on it.
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(4, Assert.Single(game.State.ShieldList).Remaining);
        Assert.DoesNotContain(game.Log, x => x is DamagePrevented);
    }

    // ---- The cards ----

    static ObjectId Cast(Game game, CardDefinition card, int player = 0)
    {
        var spell = Put(game, card, player, Zone.Hand);
        Flush(game, player);
        var who = new PlayerId(player);
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == spell), who);
        Settle(game);
        return spell;
    }

    [Fact]
    public void PolukranosLosesCountersForTheDamage()
    {
        var game = Started();
        var polukranos = Put(game, Cards.Named("Polukranos, Unchained"), 0);
        var bear = Put(game, Bear(), 1);
        Assert.Equal(6, Counters(game, polukranos));

        // "If damage would be dealt to Polukranos while it has a +1/+1 counter on it, prevent that damage and remove that many +1/+1 counters from it."
        game.DealDamage(bear, TargetRef.Of(polukranos), 4, combat: false);
        Assert.Equal(0, game.State.Object(polukranos).Damage);
        Assert.Equal(2, Counters(game, polukranos));

        // More damage than counters: all of it is prevented, the counters it has removed.
        game.DealDamage(bear, TargetRef.Of(polukranos), 5, combat: false);
        Assert.Equal(0, game.State.Object(polukranos).Damage);
        Assert.Equal(0, Counters(game, polukranos));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(polukranos).Zone);
    }

    [Fact]
    public void RockHydraPreventsOneDamagePerCounter()
    {
        var game = Started();
        var hydra = Put(game, Cards.Named("Rock Hydra"), 0);
        game.Emit(new CountersChanged(hydra, "+1/+1", 3));
        var bear = Put(game, Bear(), 1);

        // "For each 1 damage that would be dealt to this creature, if it has a +1/+1 counter on it, remove a +1/+1 counter
        // from it and prevent that 1 damage": 3 of 5 prevented, the rest dealt.
        game.DealDamage(bear, TargetRef.Of(hydra), 5, combat: false);
        Assert.Equal(0, Counters(game, hydra));
        Assert.Equal(2, game.State.Object(hydra).Damage);
    }

    [Fact]
    public void RockHydraShareItsCountersAmongOneEventsDamage()
    {
        var game = Started();
        var hydra = Put(game, Cards.Named("Rock Hydra"), 0);
        game.Emit(new CountersChanged(hydra, "+1/+1", 3));
        var one = Put(game, Bear("One"), 1);
        var two = Put(game, Bear("Two"), 1);

        // Two blockers' 2 each at once: 3 counters prevent 3 of the 4.
        AtOnce(game, TargetRef.Of(hydra), combat: true, (one, 2), (two, 2));
        Assert.Equal(0, Counters(game, hydra));
        Assert.Equal(1, game.State.Object(hydra).Damage);
    }

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(1, 2, 1)]
    public void RockHydrasControllerChoosesTheShieldOrTheCounter(int pick, int counters, int shieldsLeft)
    {
        var you = new EagerAgent(pick: pick);
        var game = Started(you);
        var hydra = Put(game, Cards.Named("Rock Hydra"), 0);
        game.Emit(new CountersChanged(hydra, "+1/+1", 3));
        var bear = Put(game, Bear(), 1);

        // "{R}: Prevent the next 1 damage that would be dealt to this creature this turn."
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hydra && x.Text.Contains("Prevent")), P0);
        Settle(game);
        Assert.Single(game.State.ShieldList);

        // 1 damage: the shield or a counter; Rock Hydra's controller chooses.
        game.DealDamage(bear, TargetRef.Of(hydra), 1, combat: false);
        Assert.Single(you.Orders);
        Assert.Equal(counters, Counters(game, hydra));
        Assert.Equal(shieldsLeft, game.State.ShieldList.Count);
        Assert.Equal(0, game.State.Object(hydra).Damage);
    }

    [Fact]
    public void InspireAweSparesEnchantedAndEnchantmentCreatures()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var blessed = Put(game, Bear("Blessed"), 0);
        Put(game, Cards.Named("Holy Strength"), 0, attachTo: blessed);
        var ram = Put(game, Cards.Named("Nyx-Fleece Ram"), 0);
        Cast(game, Cards.Named("Inspire Awe"));

        // "Prevent all combat damage that would be dealt this turn except combat damage that would be dealt by enchanted
        // creatures and enchantment creatures."
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(20, game.State.Player(P1).Life);
        game.DealDamage(blessed, TargetRef.Of(P1), 3, combat: true);
        Assert.Equal(17, game.State.Player(P1).Life);
        game.DealDamage(ram, TargetRef.Of(P1), 1, combat: true);
        Assert.Equal(16, game.State.Player(P1).Life);
        // Noncombat damage isn't prevented.
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(14, game.State.Player(P1).Life);
    }

    [Fact]
    public void WellLaidPlansPreventsDamageBetweenCreaturesThatShareAColor()
    {
        var game = Started();
        Put(game, Cards.Named("Well-Laid Plans"), 0);
        var green = Put(game, Bear("Green"), 0);
        var greenToo = Put(game, Bear("Green Too", "{G}{W}"), 1);
        var red = Put(game, Bear("Red", "{1}{R}"), 1);

        // "Prevent all damage that would be dealt to a creature by another creature if they share a color."
        game.DealDamage(greenToo, TargetRef.Of(green), 1, combat: true);
        Assert.Equal(0, game.State.Object(green).Damage);
        game.DealDamage(green, TargetRef.Of(greenToo), 1, combat: true);
        Assert.Equal(0, game.State.Object(greenToo).Damage);

        // No shared color, a creature's damage to itself, and damage to a player are dealt.
        game.DealDamage(red, TargetRef.Of(green), 1, combat: true);
        Assert.Equal(1, game.State.Object(green).Damage);
        game.DealDamage(red, TargetRef.Of(red), 1, combat: false);
        Assert.Equal(1, game.State.Object(red).Damage);
        game.DealDamage(green, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void WhippoorwillsTargetsDamageCantBePreventedOrRedirected()
    {
        var game = Started();
        var whippoorwill = Put(game, Cards.Named("Whippoorwill"), 0);
        var bear = Put(game, Bear(), 1);
        var other = Put(game, Bear("Other"), 1);
        var decoy = Put(game, Bear("Decoy"), 1);
        Shield(game, P1, TargetRef.Of(bear), 4);
        // "The next 2 damage that would be dealt to it this turn is dealt to the decoy instead."
        foreach (var on in new[] { bear, other })
            game.Emit(new ShieldCreated(new PreventionShield(0, P1, decoy, 2, false, [TargetRef.Of(on)], null, null, null, game.State.Turn, RedirectTo: [TargetRef.Of(decoy)])));

        // "{G}{G}, {T}: Target creature can't be regenerated this turn. Damage that would be dealt to that creature this turn
        // can't be prevented or dealt instead to another permanent or player. When the creature dies this turn, exile the creature."
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == whippoorwill), P0);
        Settle(game);

        game.DealDamage(whippoorwill, TargetRef.Of(bear), 2, combat: false);
        Assert.Equal(0, game.State.Object(decoy).Damage);
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);

        // Another creature's damage is redirected as usual.
        game.DealDamage(whippoorwill, TargetRef.Of(other), 3, combat: false);
        Assert.Equal(2, game.State.Object(decoy).Damage);
        Assert.Equal(1, game.State.Object(other).Damage);
    }

    [Fact]
    public void LavaBurstsDamageToACreatureCantBePreventedOrRedirected()
    {
        var game = Started();
        var elemental = Put(game, Cards.Named("Dawn Elemental"), 1);
        var decoy = Put(game, Bear("Decoy"), 1);
        game.Emit(new ShieldCreated(new PreventionShield(0, P1, decoy, 2, false, [TargetRef.Of(elemental)], null, null, null, game.State.Turn, RedirectTo: [TargetRef.Of(decoy)])));

        // "Lava Burst deals X damage to any target. If Lava Burst would deal damage to a creature, that damage can't be
        // prevented or dealt instead to another permanent or player." Dawn Elemental prevents all damage dealt to it.
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        CastWith(game, Cards.Named("Lava Burst"));
        Assert.Equal(2, game.State.Object(elemental).Damage);
        Assert.Equal(0, game.State.Object(decoy).Damage);
    }

    [Fact]
    public void LavaBurstsDamageToAPlayerCanBePrevented()
    {
        var game = Started();
        Shield(game, P1, TargetRef.Of(P1), 4);
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        CastWith(game, Cards.Named("Lava Burst"));
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    /// <summary>Casts a spell with the mana already in the pool.</summary>
    static void CastWith(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void RiaIvorTurnsCombatDamageToPlayersIntoMites()
    {
        var game = Started();
        // The bear is the first creature of P0's offered as the target.
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Ria Ivor, Bane of Bladehold"), 0);

        // "At the beginning of combat on your turn, the next time target creature would deal combat damage to one or more
        // players this combat, prevent that damage. If damage is prevented this way, create that many 1/1 colorless
        // Phyrexian Mite artifact creature tokens with toxic 1 and 'This token can't block.'"
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var shield = Assert.Single(game.State.ShieldList);
        Assert.True(shield.ThisCombat);

        // Noncombat damage isn't what it waits for.
        game.DealDamage(bear, TargetRef.Of(P1), 1, combat: false);
        Assert.Equal(19, game.State.Player(P1).Life);
        AtOnce(game, TargetRef.Of(P1), combat: true, (bear, 2));
        Settle(game);
        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name.Contains("Mite") && x.Controller == P0));
        Assert.Empty(game.State.ShieldList);
    }

    [Fact]
    public void RiaIvorsShieldEndsWithTheCombat()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Ria Ivor, Bane of Bladehold"), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        Assert.Single(game.State.ShieldList);

        game.Emit(new StepBegan(Step.EndCombat, P0));
        Assert.Empty(game.State.ShieldList);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void AweStrikeGainsTheLifeAsTheDamageIsPrevented()
    {
        var game = Started();
        var bear = Put(game, Bear(), 1);
        // "The next time target creature would deal damage this turn, prevent that damage. You gain life equal to the damage prevented this way."
        Cast(game, Cards.Named("Awe Strike"));
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(22, game.State.Player(P0).Life);
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}

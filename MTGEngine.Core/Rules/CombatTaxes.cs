namespace MTGEngine.Core;

/// <summary>
/// Attack and block taxes: "creatures can't attack you unless their controller pays {2} for each creature they control
/// that's attacking you", "this creature can't attack unless you sacrifice a land", "can't block creatures with power 3
/// or greater unless you pay {1}", "can't be blocked unless defending player pays {3} for each creature blocking it". A
/// tax is a static (an <see cref="UnlessPaid"/> around a <see cref="CombatRestriction"/>) read as attackers or blockers
/// are declared: the payer pays for the creatures it covers (as many as they can afford of a per-creature mana tax), and
/// the rest don't attack or block.
/// </summary>
public sealed partial class Game
{
    /// <summary>The taxes on the battlefield whose restriction names <paramref name="action"/> ("Attack", "Block", "BeBlocked") and whose condition holds.</summary>
    IEnumerable<(UnlessPaid Tax, CombatRestriction Restriction, GameObject Source)> CombatTaxes(string action)
    {
        foreach (var source in State.Battlefield.ToList())
        {
            if (source.FaceDown)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<StaticAbility>())
            {
                var effect = ability.Effect;
                // "Each creature with one or more counters on it can't attack you … unless its controller pays {x}, where x is the number of counters
                // on that creature" (Nils): a tax for each of them, with an x of its own.
                if (effect is LetVariable { Effect: UnlessPaid { Effect: CombatRestriction { Objects: ObjectSelector each } every, Payment.Cost: PayMana { Symbols: var unit } } own, Definition: var count }
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(count).Any(x => x is Reference { Text: "that creature" }))
                {
                    if (every.Cant.Contains(action) && (ability.While is not { } holds || Conditions.Evaluate(holds, Context(source.Controller, source.Id)) == true))
                        foreach (var creature in State.Battlefield.Where(x => Filters.Matches(State, each.Filter, x, source.Controller, source.Id)).ToList())
                        {
                            var due = Math.Max(0, Quantities.Evaluate(count, Context(source.Controller, source.Id) with { Last = [TargetRef.Of(creature.Id)], Subject = TargetRef.Of(creature.Id) }) ?? 0);
                            var only = every with { Objects = new Self() };
                            yield return (own with { Effect = only, Payment = own.Payment with { Cost = new PayMana(unit.Select(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase) ? $"{{{due}}}" : s).ToList()) } }, only, source with { Id = creature.Id });
                        }
                    continue;
                }
                // "… unless their controller pays {x} for each of those creatures, where x is the number of enchantments you control": the tax with its x as it is now.
                if (effect is LetVariable { Effect: UnlessPaid { Payment.Cost: PayMana { Symbols: var symbols } } variable, Definition: var definition })
                {
                    var x = Math.Max(0, Quantities.Evaluate(definition, Context(source.Controller, source.Id)) ?? 0);
                    effect = variable with { Payment = variable.Payment with { Cost = new PayMana(symbols.Select(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase) ? $"{{{x}}}" : s).ToList()) } };
                }
                if (effect is not UnlessPaid { Effect: CombatRestriction restriction } tax || !restriction.Cant.Contains(action))
                    continue;
                if (ability.While is { } condition && Conditions.Evaluate(condition, Context(source.Controller, source.Id)) != true)
                    continue;
                yield return (tax, restriction, source);
            }
        }
        // Taxes an effect set up for a time ("until your next turn, creatures can't attack you unless …"), when what made them is gone
        // (while it's on the battlefield they are among its abilities, above).
        foreach (var held in State.Temporary.Where(t => t.Standing && t.ActiveIn(State) && t.WhileController is not null && t.Abilities is { Count: > 0 }).ToList())
            foreach (var ability in held.Abilities.OfType<StaticAbility>())
                if (ability.Effect is UnlessPaid { Effect: CombatRestriction restriction } tax && restriction.Cant.Contains(action) && (State.Object(held.Target) ?? State.LastKnownOf(held.Target)) is { } maker && !State.Battlefield.Any(x => x.Id == held.Target && !x.FaceDown))
                    yield return (tax, restriction, maker with { Controller = held.WhileController.Value });
    }

    /// <summary>Whether a tax's "for each" counts the creatures it is paid for ("for each creature they control that's attacking you", "for each of those creatures").</summary>
    public static bool PerCreatureTax(Quantity each) =>
        each is not null && (each is CountOf { Of: Reference }
            || MTGRulesIR.Lowering.NodeWalker.Nodes(each).Any(x => x is InCombatWith or Qualifier { Quality: "Attacking" or "Blocking" }));

    EffectContext Context(PlayerId controller, ObjectId? source) =>
        new(this, controller, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    /// <summary>
    /// Whether a tax's restriction covers <paramref name="creature"/>: the source itself, what it enchants, or every creature
    /// its filter matches; "can't attack you" only when it attacks the source's controller (<paramref name="at"/>, the
    /// defending player where none is named), "… or planeswalkers you control" when it attacks their planeswalker too.
    /// </summary>
    bool Taxed(CombatRestriction restriction, GameObject source, GameObject creature, bool attacking, TargetRef? at = null)
    {
        if (attacking && restriction.Recipient is not null && !RecipientCovers(restriction.Recipient, source.Controller, at ?? TargetRef.Of(_defender), State))
            return false;
        return restriction.Objects switch
        {
            null or Self => creature.Id == source.Id,
            ObjectSelector { Quantifier: Quantifier.Attached } => source.AttachedTo == creature.Id,
            ObjectSelector selector => Filters.Matches(State, selector.Filter, creature, source.Controller, source.Id, selector.Other ? source.Id : null, ctx: Context(source.Controller, source.Id)),
            _ => false,
        };
    }

    /// <summary>
    /// Whether <paramref name="payer"/> could pay every tax on one creature attacking (or blocking <paramref name="blocked"/>) by itself.
    /// Where not, it isn't offered: named, it would stay home (Elephant Grass's {2} with no land untapped).
    /// </summary>
    bool TaxPayable(ObjectId id, PlayerId payer, TargetRef? at, ObjectId? blocked = null)
    {
        if (State.Object(id) is not { } creature)
            return false;
        IEnumerable<(UnlessPaid Tax, GameObject Source)> due = blocked is not { } attacked
            ? CombatTaxes("Attack").Where(x => Taxed(x.Restriction, x.Source, creature, attacking: true, at)).Select(x => (x.Tax, x.Source))
            : CombatTaxes("Block").Where(x => Taxed(x.Restriction, x.Source, creature, attacking: false)
                    && (x.Restriction.By is not ObjectSelector by || State.Object(attacked) is { } attacker && Filters.Matches(State, by.Filter, attacker, x.Source.Controller, x.Source.Id, ctx: Context(x.Source.Controller, x.Source.Id))))
                .Concat(CombatTaxes("BeBlocked").Where(x => State.Object(attacked) is { } attacker && Taxed(x.Restriction, x.Source, attacker, attacking: false))).Select(x => (x.Tax, x.Source));
        var (outerAttackers, outerBlockers) = (Filters.DeclaringAttackers, Filters.DeclaringBlockers);
        if (blocked is null)
            Filters.DeclaringAttackers = [id];
        else
            Filters.DeclaringBlockers = [id];
        try
        {
            var (mana, life) = (ManaCost.Free, 0);
            foreach (var (tax, source) in due)
            {
                var times = tax.Payment.PerEach is not { } each || PerCreatureTax(each) ? 1 : Math.Max(0, Quantities.Evaluate(each, Context(source.Controller, source.Id)) ?? 1);
                switch (KeywordAbilities.CostOf(tax.Payment.Cost))
                {
                    case PayMana symbols:
                        for (var i = 0; i < times; i++)
                            mana = mana.Plus(ManaCost.Parse(string.Concat(symbols.Symbols)));
                        break;
                    case PayLife { Amount: var amount }:
                        life += times * (Quantities.Evaluate(amount, Context(payer, source.Id)) ?? 0);
                        break;
                    case ActionCost { Action: var action } when times > 0 && !ActionPayable(action, payer, source.Id, 0):
                        return false;
                }
            }
            return (life <= 0 || State.Player(payer).Life >= life && !CantPayLife(payer)) && (mana.ManaValue == 0 || ManaPayment.CanPay(State, payer, mana));
        }
        finally { (Filters.DeclaringAttackers, Filters.DeclaringBlockers) = (outerAttackers, outerBlockers); }
    }

    /// <summary>The attackers that stay declared once the active player has paid, or not, each attack tax on them.</summary>
    ImmutableList<ObjectId> AfterAttackTaxes(ImmutableList<ObjectId> attackers, PlayerId active, IReadOnlyDictionary<ObjectId, TargetRef> targets)
    {
        var outer = Filters.DeclaringAttackers;
        Filters.DeclaringAttackers = [.. attackers];
        try { return AttackTaxesPaid(attackers, active, targets); }
        finally { Filters.DeclaringAttackers = outer; }
    }

    ImmutableList<ObjectId> AttackTaxesPaid(ImmutableList<ObjectId> attackers, PlayerId active, IReadOnlyDictionary<ObjectId, TargetRef> targets)
    {
        foreach (var (tax, restriction, source) in CombatTaxes("Attack").ToList())
        {
            var covered = attackers.Select(State.Object).Where(x => x is not null && Taxed(restriction, source, x, attacking: true, targets.TryGetValue(x.Id, out var at) ? at : null)).Select(x => x.Id).ToList();
            if (covered.Count == 0)
                continue;
            var paidFor = PayCombatTax(tax, source, active, covered, "attack");
            attackers = attackers.RemoveAll(id => covered.Contains(id) && !paidFor.Contains(id));
        }
        return attackers;
    }

    /// <summary>The blocks that stay declared once the defender has paid, or not, each block tax on them: on the blocker ("can't block unless"), or on the attacker ("can't be blocked unless").</summary>
    List<(ObjectId Blocker, ObjectId Attacker)> AfterBlockTaxes(List<(ObjectId Blocker, ObjectId Attacker)> blocks, PlayerId defender)
    {
        var outer = Filters.DeclaringBlockers;
        Filters.DeclaringBlockers = [.. blocks.Select(x => x.Blocker)];
        try { return BlockTaxesPaid(blocks, defender); }
        finally { Filters.DeclaringBlockers = outer; }
    }

    List<(ObjectId Blocker, ObjectId Attacker)> BlockTaxesPaid(List<(ObjectId Blocker, ObjectId Attacker)> blocks, PlayerId defender)
    {
        foreach (var (tax, restriction, source) in CombatTaxes("Block").ToList())
        {
            var covered = blocks.Where(block => State.Object(block.Blocker) is { } blocker && Taxed(restriction, source, blocker, attacking: false)
                && (restriction.By is not ObjectSelector by || State.Object(block.Attacker) is { } attacker && Filters.Matches(State, by.Filter, attacker, source.Controller, source.Id, ctx: Context(source.Controller, source.Id)))).ToList();
            if (covered.Count == 0)
                continue;
            var paidFor = PayCombatTax(tax, source, defender, covered.Select(x => x.Blocker).ToList(), "block");
            blocks = blocks.Where(block => !covered.Contains(block) || paidFor.Contains(block.Blocker)).ToList();
        }
        foreach (var (tax, restriction, source) in CombatTaxes("BeBlocked").ToList())
        {
            var covered = blocks.Where(block => State.Object(block.Attacker) is { } attacker && Taxed(restriction, source, attacker, attacking: false)).ToList();
            if (covered.Count == 0)
                continue;
            var paidFor = PayCombatTax(tax, source, defender, covered.Select(x => x.Blocker).ToList(), "block");
            blocks = blocks.Where(block => !covered.Contains(block) || paidFor.Contains(block.Blocker)).ToList();
        }
        return blocks;
    }

    /// <summary>
    /// Has <paramref name="payer"/> pay a tax for the creatures it covers: a mana cost, as many times as it says (per
    /// creature when it counts them, else as its quantity evaluates), or an action such as sacrificing a land. Returns
    /// the creatures paid for: all of them, as many as the player could and would pay for, or none.
    /// </summary>
    /// <summary>
    /// The creatures a combat tax is paid for, by name, and those left out when not all can be ("Pay {2} for Archangel of
    /// Tithes so Grizzly Bears and Llanowar Elves may block?" read "so 2 creature(s)", naming none, nor which was kept).
    /// </summary>
    string TaxedNames(IReadOnlyList<ObjectId> paying, IReadOnlyList<ObjectId> covered)
    {
        string Names(IEnumerable<ObjectId> ids)
        {
            var names = ids.Select(x => State.Object(x)?.Card.Name ?? "a creature").ToList();
            return names.Count <= 1 ? names.FirstOrDefault() ?? "" : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];
        }
        var left = covered.Where(x => !paying.Contains(x)).ToList();
        return left.Count == 0 ? Names(paying) : $"{Names(paying)} (not {Names(left)}, which can't be paid for too)";
    }

    ImmutableList<ObjectId> PayCombatTax(UnlessPaid tax, GameObject source, PlayerId payer, List<ObjectId> covered, string verb)
    {
        var payment = tax.Payment;
        var perCreature = PerCreatureTax(payment.PerEach);
        // "Unless its controller pays {1} for each card in your hand" (Cowed by Wisdom): yours, not the payer's.
        var times = payment.PerEach is null ? 1 : perCreature ? covered.Count : Math.Max(0, Quantities.Evaluate(payment.PerEach, Context(source.Controller, source.Id)) ?? 1);
        switch (KeywordAbilities.CostOf(payment.Cost))
        {
            case PayMana mana:
            {
                var unit = ManaCost.Parse(string.Concat(mana.Symbols));
                var count = perCreature ? covered.Count : 1;
                // As many of the creatures as can be paid for, the first chosen first.
                while (count > 0 && !ManaPayment.CanPay(State, payer, Total(unit, perCreature ? count : times)))
                    count--;
                if (count == 0)
                    return [];
                var total = Total(unit, perCreature ? count : times);
                var paying = perCreature ? covered.Take(count).ToImmutableList() : covered.ToImmutableList();
                if (total.ManaValue > 0 && !Decide(new YesNo(payer, $"Pay {total} for {source.Card.Name} so {TaxedNames(paying, covered)} may {verb}?")).Yes)
                    return [];
                return Pay(payer, total) ? paying : [];
            }
            case PayLife life:
            {
                var unit = Quantities.Evaluate(life.Amount, Context(payer, source.Id)) ?? 0;
                var count = perCreature ? covered.Count : 1;
                while (count > 0 && unit * (perCreature ? count : times) is var need && need > 0 && (State.Player(payer).Life < need || CantPayLife(payer)))
                    count--;
                if (count == 0)
                    return [];
                var total = unit * (perCreature ? count : times);
                var paying = perCreature ? covered.Take(count).ToImmutableList() : covered.ToImmutableList();
                if (total > 0 && !Decide(new YesNo(payer, $"Pay {total} life for {source.Card.Name} so {TaxedNames(paying, covered)} may {verb}?") { LifeCost = total }).Yes)
                    return [];
                if (total > 0)
                    ChangeLife(payer, -total, "cost");
                return paying;
            }
            case ActionCost { Action: var action }:
            {
                var ctx = Context(payer, source.Id);
                // "… sacrifices a land of their choice for each green creature they control that's attacking": once for each creature, for as many as are paid for.
                if (perCreature)
                {
                    var paid = ImmutableList.CreateBuilder<ObjectId>();
                    foreach (var creature in covered)
                    {
                        if (!ActionPayable(action, payer, source.Id, 0) || !Decide(new YesNo(payer, $"{Interpreter.Describe(action)} so {State.Object(creature)?.Card.Name} may {verb}?")).Yes)
                            break;
                        ctx = Interpreter.Execute(action, ctx);
                        paid.Add(creature);
                    }
                    return paid.ToImmutable();
                }
                for (var i = 0; i < times; i++)
                    if (!ActionPayable(action, payer, source.Id, 0))
                        return [];
                if (!Decide(new YesNo(payer, $"{Interpreter.Describe(action)} for {source.Card.Name} so {TaxedNames(covered, covered)} may {verb}?")).Yes)
                    return [];
                for (var i = 0; i < times; i++)
                    ctx = Interpreter.Execute(action, ctx);
                return covered.ToImmutableList();
            }
            default:
                Skip(payment.Cost, "combat tax cost kind");
                return [];
        }

        static ManaCost Total(ManaCost unit, int times)
        {
            var total = ManaCost.Free;
            for (var i = 0; i < times; i++)
                total = total.Plus(unit);
            return total;
        }
    }
}

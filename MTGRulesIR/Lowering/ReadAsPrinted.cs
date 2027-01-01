using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// The last of the wordings a hand-written line stood in for, each read as it is printed.
/// <list type="bullet">
/// <item>"Then repeat this process for an enchantment and a planeswalker" (Invoke Despair), "then repeats this process for an artifact, an
/// enchantment, and a land" (Linessa, Zephyr Mage): the process said again of each.</item>
/// <item>"If you cast it from anywhere other than your hand" (Alex Wilder, Runaway): how it was cast, not
/// something done. "As long as an Equipment named Groom's Finery is attached to a creature you control"
/// (Bride's Gown): and of whom it is attached to.</item>
/// <item>"Prevent X of that damage, where X is the amount of mana that player paid this way" (Errant Minion, Power Leak): that amount.</item>
/// <item>"When you spend this mana to cast a spell …, copy that spell …. You may choose new targets for the copy" (Sunken Palace), "when
/// you next activate an exhaust ability …, copy it. You may choose new targets" (Pit Automaton): once there is a copy.</item>
/// <item>"You may cast spells from among those exiled cards, and you may spend mana as though it were mana of any color" (Stolen Strategy,
/// Nassari): two permissions, over the cards exiled.</item>
/// <item>"You may play lands from among those cards for as long as they remain exiled" (The Omenkeel): from exile.</item>
/// <item>"For each of those tokens, you may attach an Equipment you control to it" (Goldwardens' Gambit, Reckless Crew): to the token.</item>
/// <item>"When this Vehicle attacks, exile it at end of combat, then return it to the battlefield transformed" (Conqueror's Galleon): returned then too.</item>
/// </list>
/// </summary>
public static class ReadAsPrinted
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text ??= "";
        abilities = ChosenAsItEnters.Restore(TheirGraveyard.Restore(SaidOfAllListed.Restore(abilities), text));
        abilities = SaidAgain.Restore(AsTheTriggerCounted.Restore(ThePlayerMeant.Restore(NotTheCardItself.Restore(InsteadOfWhat.Restore(abilities, text), text), text), text), text);
        abilities = TheyOfAStatic.Restore(Repeated(abilities));
        var worn = text.Contains(" is attached to a creature you control", StringComparison.OrdinalIgnoreCase);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Did { Effect: PlayCard { From: "AnywhereButHand", Card: { } card, Player: { } by } } =>
                new And([new WasCast(card, by), new WasCast(card, by, new ZoneRef("Hand", by), Negated: true)]),
            EffectLine { Effect: Sequence { Steps: [Pump { Duration: While { Condition: { } first } } stats, Pump { Duration: While { Condition: { } second }, Objects: { } on, Power: null, Toughness: null, Keywords: { } gained }] } }
                when worn && first is Did { Effect: Remains { State: "Attached", Objects: ObjectSelector { } gear } } && second is Did { Effect: Remains { State: "Attached" } } && stats.Objects == on =>
                new StaticAbility(stats with { Duration = null, Keywords = gained }, new ThereAre(gear with { Filter = gear.Filter with { With = [.. gear.Filter.With ?? [], new Related(Relation.AttachedTo,
                    new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.You)))))] } })),
            LetVariable { Name: { } name, Definition: AmountThisWay paid, Effect: PreventDamage { Amount: Variable { Name: var used } } prevented } when used == name => prevented with { Amount = paid },
            Lasting { Effect: Optional { Chooser: { } chooser, Effect: Sequence { Steps: [PlayCard { Card: ObjectSelector { Quantifier: Quantifier.All, Filter: { Kinds: [{ Value: "Spell" }], Qualifiers: null, With: [Related { Relation: Relation.Among, To: Reference { Binding: null } }] } } } play, SpendManaAsThough spend] } } } lasting =>
                lasting with { Effect = new Sequence([new Optional(play with { Card = new ObjectSelector(Quantifier.Those, null) }, chooser), new Optional(spend, chooser)]) },
            MayPlayFrom { From: null, Among: ObjectSelector { Quantifier: Quantifier.Those }, Duration: While { Condition: Did { Effect: Remains { State: "Exiled" } } } } played => played with { From = new ZoneRef("Exile") },
            ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] } tokens }, Effect: Optional { Effect: Attach { To: Self, Attachment: ObjectSelector { Quantifier: Quantifier.Any } gear } attach } } =>
                attach with { Attachment = gear with { Quantifier = Quantifier.All, Binding = null }, To = tokens, OneEach = true },
            ManaSpentRider { On: ObjectSelector { Filter: { Kinds: [{ Value: "SpellOrAbility", Vocabulary: "ObjectKind" }] } kinds } either } spent => spent with { On = either with { Filter = kinds with { Kinds = [new Term("SpellOrAbility", "StackAbilityKind")] } } },
            Sequence { Steps: [Delayed { When: PhaseEvent, Effect: Exile { Objects: Self, Until: null } gone } later, ChangeZone { Objects: Self, To.Zone: "Battlefield" } back] } =>
                later with { Effect = new Sequence([gone, back]) },
            Sequence { Steps: { } steps } sequence when Joined(steps) is { } joined => joined.Count == 1 ? joined[0] : sequence with { Steps = joined },
            _ => node,
        })).ToList();
    }

    static List<Effect> Joined(IReadOnlyList<Effect> steps)
    {
        // (To pay nothing is to decline.)
        if (steps is [Optional { Effect: PayCost { Cost: PayAnyAmount { Resource: "Mana" } } paid }, DealDamage, PreventDamage { Amount: AmountThisWay { Kind: "ManaPaid" } }])
            return [paid, steps[1], steps[2]];
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is Optional { Effect: ChangeTargets { To: null, Spell: ObjectSelector { Filter.Kinds: [{ Value: "TheCopy" }] } } } anew)
            {
                Effect later = steps[i - 1] switch
                {
                    Delayed { Effect: CopySpell copy } delayed => delayed with { Effect = new Sequence([copy, anew]) },
                    ManaSpentRider { Effect: CopySpell copy } rider => rider with { Effect = new Sequence([OfTheMana(copy), anew]) },
                    _ => null,
                };
                if (later is not null)
                    return [.. steps.Take(i - 1), later, .. steps.Skip(i + 1)];
            }
        return null;
    }

    static CopySpell OfTheMana(CopySpell copy) =>
        copy.Spell is ObjectSelector { Filter: { Kinds: [{ Value: "ThatSpellOrAbility" }] } filter } spell ? copy with { Spell = spell with { Filter = filter with { Kinds = [new Term("SpellOrAbility", "CopiedSpell")] } } } : copy;

    static List<Ability> Repeated(List<Ability> abilities)
    {
        if (abilities.Count > 1 && abilities[^1] is SpellAbility { Effect: Repeat { Times: null, ForEach: Union { Members: { } kinds } } }
            && abilities.All(x => x is SpellAbility) && kinds.All(x => x is ObjectSelector { Filter: not null }))
        {
            var process = abilities.Take(abilities.Count - 1).ToList();
            return [.. process, .. kinds.SelectMany(kind => process.Select(x => (Ability)new SpellAbility(Again(((SpellAbility)x).Effect, (ObjectSelector)kind))))];
        }
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: [.., Repeat { Times: null, ForEach: Union { Members: { } each } }] steps } && steps.Count > 1 && each.All(x => x is ObjectSelector { Filter: not null })
                ? new Sequence([.. steps.Take(steps.Count - 1), .. each.SelectMany(kind => steps.Take(steps.Count - 1).Select(x => Again(x, (ObjectSelector)kind)))]) : node)).ToList();
    }

    /// <summary>The step with this kind where it had its own first one.</summary>
    static Effect Again(Effect step, ObjectSelector kind) => (Effect)SelfReferenceRepair.Rewrite(step, node => node is ObjectSelector { Quantifier: Quantifier.Any, Filter: { Kinds.Count: 1 } filter } one
        ? one with { Binding = kind.Binding, Filter = filter with { Kinds = kind.Filter.Kinds, Qualifiers = kind.Filter.Qualifiers } } : node);
}

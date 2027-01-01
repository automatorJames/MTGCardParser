using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "It", "that creature", "that card" and "another", where they had been left open or given to the wrong one, and the engine fell back on the
/// source of the ability or on what was last acted on.
/// <list type="bullet">
/// <item>"You may put a creature card … onto the battlefield. That creature gains haste" (Swift Warkite), "return target … card … to the
/// battlefield. It gains haste" (Moira and Teshar), "put a +1/+1 counter on it and a +1/+1 counter on up to one other target attacking
/// creature. That creature can't be blocked this turn" (Trygon Prime): the one just named.</item>
/// <item>"Whenever equipped creature blocks or becomes blocked by a Vampire, destroy that creature" (Wooden Stake): the Vampire. "Whenever a
/// creature dealt damage by enchanted creature this turn dies, put a +1/+1 counter on that creature" (Vampiric Embrace): the enchanted one.
/// "Whenever a creature dealt damage by this creature this turn dies, return it" (Dread Slaver): what died. "Whenever a creature you control becomes the
/// target of …, put a +1/+1 counter on target creature you control other than that creature" (Pawpatch Recruit): the one targeted first.</item>
/// <item>"Whenever a creature is put into your graveyard from the battlefield, you may sacrifice this enchantment. If you do, return that
/// card" (Angelic Renewal): not the enchantment.</item>
/// <item>"Put three -1/-1 counters on target creature. Its controller loses 3 life unless they sacrifice another nonland permanent" (Torment
/// of Venom), "that player unless they sacrifice another creature" on an Aura (Unnatural Hunger), "destroy target creature. If another creature
/// died this turn" (Chain Assassination): other than that creature.</item>
/// <item>"Counter target spell. Search its controller's graveyard, hand, and library for all cards with the same name as that spell"
/// (Counterbore): the spell countered, which is a card in a graveyard by then.</item>
/// <item>"For each creature token you control that entered this turn, create a … token that's a copy of that token" (Redoubled Stormsinger): each of
/// them in turn. "Choose a creature card in an opponent's graveyard, then that player chooses a creature card in your graveyard. You may return
/// those cards" (Dawnbreak Reclaimer): both. "Put that card onto the battlefield … and lose life equal to that permanent's mana value" (Jhoira): that
/// one of the cards revealed. "Life equal to that creature card's toughness" (Talara's Bane): the card, in a hand.</item>
/// <item>"Counter target spell, activated ability, or triggered ability. Its controller draws a card" (Ertai Resurrected): the controller of what was countered.</item>
/// </list>
/// </summary>
public static class WhichOneIsMeant
{
    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text = (text ?? "").ToLowerInvariant();
        var result = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(Triggered(NotTheOnePaid(ability)), node => node is Sequence { Steps.Count: > 1 } sequence ? AfterTheMove(sequence, ability) : node)).ToList();
        for (var i = 1; i < result.Count; i++)
            if (result[i - 1] is Mode { Effect: CounterSpell { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: null } countered } counter } mode && result[i] is EffectLine { Effect: { } then } line
                && NodeWalker.Nodes(then).Any(x => x is Reference { Binding: null, Text: "its" }))
            {
                result[i - 1] = mode with { Effect = counter with { Objects = countered with { Binding = "#1" } } };
                result[i] = line with { Effect = (Effect)SelfReferenceRepair.Rewrite(then, node => node is Reference { Binding: null, Text: "its" } its ? its with { Binding = "#1" } : node) };
            }
        if (text.Contains("that creature card's "))
            result = result.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Creature" }] } card } amount
                ? amount with { Of = card with { Filter = null } } : node)).ToList();
        result = result.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node switch
        {
            ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Binding: { } each } }, Effect: CreateTokens { Token: TokenCopy { Of: ObjectSelector { Quantifier: Quantifier.Those } } copy } create } many =>
                many with { Effect = create with { Token = copy with { Of = new Reference(each, "that token") } } },
            Sequence { Steps: [ChooseCards, ChooseCards, Optional { Effect: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: var bare } both } back } may, ..] steps } chosen when Bare(bare) =>
                chosen with { Steps = [steps[0], steps[1], may with { Effect = back with { Objects = both with { Filter = new ObjectFilter(Qualifiers: [new Qualifier("Chosen", Vocabulary: "Provenance")]) } } }, .. steps.Skip(3)] },
            // "If that spell is countered this way, exile it instead …, then you may cast it" (Transcendent Dragon).
            Sequence { Steps: [Conditional { Then: CounterSpell { To: null, Objects: ObjectSelector { Binding: { } spell } } countering, Else: null } first,
                Sequence { Steps: [Replacement { Would: ObjectEvent { Events: ["Countered"] }, Instead: Exile { Objects: Reference { Binding: { } same } } }, Optional { Effect: PlayCard { Card: Reference { Binding: null, Text: "it" } it } play } cast] }] } when same == spell =>
                new Sequence([first with { Then = new Sequence([countering with { To = new ZoneRef("Exile") }, cast with { Effect = play with { Card = it with { Binding = spell } } }]) }]),
            // "That player may put a +1/+1 counter on this creature. If they do, they add {C} for each counter on it" (Cheering Crowd): that player.
            Conditional { If: OutcomeCondition { Result: "Did", Player: Reference { Binding: { } player, Text: "they" } they }, Then: ForEachOf { Effect: AddMana } adds } did when text.Contains("they add ") =>
                did with { Then = new PlayerDoes(they, adds) },
            // "Target creature an opponent controls gets -2/-2 until end of turn if that opponent controls no other creatures" (Skulking Killer): than that creature, whose controller it is.
            Conditional { If: Controls { Player: Reference { Text: "that opponent" or "that player" }, Objects: ObjectSelector { Other: true } another } held, Then: Pump { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } aimed } } } only =>
                only with { If = held with { Player = new PlayerSelector(PlayerKind.ControllerOf, Of: new Reference(aimed, "that creature")), Objects = OtherThan(another, new Reference(aimed, "that creature")) } },
            Sequence { Steps: [ChangeZone { To.Zone: "Battlefield" }, LoseLife { Amount: CharacteristicOf { Of: Reference { Binding: null, Text: "that permanent" } } paid } lose] steps } put =>
                put with { Steps = [steps[0], lose with { Amount = paid with { Of = new ObjectSelector(Quantifier.Those, null) } }] },
            _ => node,
        })).ToList();
        // One target and no more in a spell's sentences, by the name they give it.
        var targets = result.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList();
        if (targets is [var only] && result.All(x => x is SpellAbility or KeywordLine))
        {
            if (text.Contains("target creature") && text.Contains("another "))
                result = result.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is ObjectSelector { Other: true, Quantifier: Quantifier.Any } another ? OtherThan(another, new Reference(only, "that creature")) : node)).ToList();
            if (text.StartsWith("counter target ", StringComparison.Ordinal) && text.Contains("the same name as that spell"))
                result = result.Select(x => (Ability)SelfReferenceRepair.Rewrite(x, node => node is SharesCharacteristic { Characteristic: "Name", With: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Spell" }] } } same
                    ? same with { With = new Reference(only, "that spell") } : node)).ToList();
        }
        return result;
    }

    static ObjectSelector OtherThan(ObjectSelector another, Selector one) =>
        another with { Other = false, Filter = (another.Filter ?? new ObjectFilter()) with { With = [.. another.Filter?.With ?? [], new Related(Relation.OtherThan, one)] } };

    /// <summary>
    /// "Sacrifice a white creature: for each attacking red creature, prevent all combat damage that would be dealt by that creature" (Heroism): each
    /// of those, not the one sacrificed.
    /// </summary>
    static Ability NotTheOnePaid(Ability ability)
    {
        if (ability is not ActivatedAbility { Costs: { } costs, Effect: ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Binding: { } each } } } effect } activated)
            return ability;
        var paid = costs.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null && x != each).ToHashSet();
        return activated with
        {
            Effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => node is Reference { Text: "that creature" or "that permanent", Binding: { } named } that && paid.Contains(named) ? that with { Binding = each } : node),
        };
    }

    /// <summary>What a trigger is about, where its effect names the other party.</summary>
    static Ability Triggered(Ability ability)
    {
        if (ability is not TriggeredAbility { Trigger: { } trigger, Effect: { } effect } triggered)
            return ability;
        Func<IrNode, IrNode> change = trigger switch
        {
            CombatEncounterEvent { Subject: ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } bearer }, Other: ObjectSelector { Binding: { } met } } =>
                node => node is Destroy { Objects: Reference { Text: "that creature", Binding: { } named } that } destroy && named == bearer ? destroy with { Objects = that with { Binding = met } } : node,
            // "Whenever equipped creature deals damage to a creature, exile that creature" (Sword of Kaldra), "destroy the other creature" (Venomous Fangs): the one hurt.
            ObjectEvent { Events: ["DealsDamageToACreature" or "DealsCombatDamageToACreature"], Subject: ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } striker } } =>
                node => node is Reference { Text: "that creature" or "the other creature", Binding: { } named } && named == striker ? new Reference(null, "that creature") : node,
            // "Whenever enchanted creature deals combat damage to a player, double its controller's life total" (Celestial Mantle): the creature's.
            ObjectEvent { Events: ["DealsDamageToAPlayer" or "DealsCombatDamageToAPlayer"], Subject: ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } striker } } =>
                node => node is PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Reference { Text: "its", Binding: null } whose } its ? its with { Of = whose with { Binding = striker } } : node,
            ObjectEvent { Events: ["Dies"], Subject: ObjectSelector { Quantifier: Quantifier.Any, Binding: { } died, Filter.With: { } with } } when with.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.DealtDamageBy) is { To: var dealer } =>
                node => node switch
                {
                    PutCounters { Objects: Reference { Text: "that creature", Binding: { } named } } counters when dealer is ObjectSelector { Quantifier: Quantifier.Attached, Binding: { } bound } bearer && named == bound => counters with { Objects = bearer with { Binding = null } },
                    ChangeZone { Objects: Self, To.Zone: "Battlefield" } back when dealer is Self => back with { Objects = new Reference(died, "it") },
                    _ => node,
                },
            ObjectEvent { Events: ["IsPutIntoAGraveyardFromTheBattlefield"], Subject: ObjectSelector { Quantifier: Quantifier.Any, Binding: { } died } } =>
                node => node is Sequence { Steps: [Optional { Effect: Sacrifice { Objects: Self } }, Conditional { If: OutcomeCondition { Result: "Did" }, Then: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: var bare } } back } did, ..] } paid && Bare(bare)
                    ? paid with { Steps = [paid.Steps[0], did with { Then = back with { Objects = new Reference(died, "that card") } }, .. paid.Steps.Skip(2)] } : node,
            PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.ControllerOf, Of: ObjectSelector { Quantifier: Quantifier.Attached } worn } } =>
                node => node is UnlessPaid { Payment.Cost: ActionCost { Action: Sacrifice { Objects: ObjectSelector { Other: true } another } given } cost } unless
                    ? unless with { Payment = unless.Payment with { Cost = cost with { Action = given with { Objects = OtherThan(another, worn with { Binding = null }) } } } } : node,
            // "Whenever a creature you control becomes the target of …, put a +1/+1 counter on target creature you control other than that creature" (Pawpatch Recruit).
            ObjectEvent { Events: ["BecomesTarget"], Subject: ObjectSelector { Quantifier: Quantifier.Any, Binding: { } aimedAt } } =>
                node => node is Related { Relation: Relation.OtherThan, To: Reference { Binding: null, Text: "that creature" or "that permanent" } that } other ? other with { To = that with { Binding = aimedAt } } : node,
            _ => null,
        };
        return change is null ? ability : triggered with { Effect = (Effect)SelfReferenceRepair.Rewrite(effect, change) };
    }

    /// <summary>The step after one that puts a card onto the battlefield, or a counter on a target, where it says "it" or "that creature" of nothing named.</summary>
    static Sequence AfterTheMove(Sequence sequence, Ability ability)
    {
        var steps = sequence.Steps.ToList();
        var changed = false;
        for (var i = 1; i < steps.Count; i++)
        {
            var before = steps[i - 1];
            var moved = before is Optional { Effect: ChangeZone inner } ? inner : before as ChangeZone;
            var target = before as PutCounters;
            var on = moved is { To.Zone: "Battlefield", Objects: ObjectSelector { Quantifier: Quantifier.Target or Quantifier.Any or Quantifier.Those } card } ? card
                : target is { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: not null } counted } && i > 1 ? counted : null;
            if (on is null || !(steps[i] is Pump { Objects: { } gains } && Open(gains) || steps[i] is BecomesAspect { Objects: { } becomes } && Open(becomes)
                || steps[i] is CombatRestriction { Objects: { } restricted } && Open(restricted)))
                continue;
            Selector it;
            if (on.Quantifier == Quantifier.Those)
                it = new ObjectSelector(Quantifier.Those, null);
            else
            {
                var name = on.Binding;
                if (name is null)
                {
                    var used = NodeWalker.Nodes(ability).Select(x => x switch { ObjectSelector selector => selector.Binding, PlayerSelector player => player.Binding, _ => null }).Where(x => x is not null).ToHashSet();
                    var next = 1;
                    while (used.Contains("#" + next))
                        next++;
                    name = "#" + next;
                    var named = moved with { Objects = on with { Binding = name } };
                    steps[i - 1] = before is Optional may ? may with { Effect = named } : named;
                }
                it = new Reference(name, "it");
            }
            // What is said of it goes on being said of it: "exile it at the beginning of the next end step".
            for (var j = i; j < steps.Count; j++)
                if (j == i || steps[j] is Pump or BecomesAspect or CombatRestriction or Delayed { Effect: Exile or Sacrifice or ChangeZone })
                    steps[j] = (Effect)SelfReferenceRepair.Rewrite(steps[j], node => node is Reference { Binding: null, Text: "it" or "that creature" or "the creature" } ? it : node);
            changed = true;
        }
        return changed ? sequence with { Steps = steps } : sequence;
    }

    static bool Bare(ObjectFilter filter) => filter is null or { Kinds: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null, Controller: null };

    static bool Open(Selector named) => named is Reference { Binding: null, Text: "it" or "that creature" or "the creature" };
}

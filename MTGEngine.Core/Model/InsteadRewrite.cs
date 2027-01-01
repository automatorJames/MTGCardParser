using System.Reflection;

namespace MTGEngine.Core;

/// <summary>
/// "Deal 2 damage to any target. If this spell was kicked, it deals 4 damage instead." The second sentence replaces
/// the first rather than adding to it: a step followed by "if C, instead E" becomes "if C then E else the step", with
/// what E leaves unsaid (its target, its source) taken from the step it replaces.
/// </summary>
/// <summary>"1—9 | exile the top card of your library": the row of a die's table whose range the roll fell in.</summary>
public sealed record DieResult(int Low, int High) : Condition;

public static class InsteadRewrite
{
    /// <summary>A die's table of results joins the ability that rolls it: each row a step that happens if the roll fell in its range.</summary>
    static List<Ability> JoinDieRows(List<Ability> list)
    {
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i] is not DieResultRow row)
                continue;
            // ("{t}: … roll a d20. Activate only as a sorcery.": the limits said after the roll are no roller.)
            var roller = list.FindLastIndex(i - 1, a => a is not (DieResultRow or ActivationLimits));
            if (roller < 0)
                continue;
            var step = new Conditional(new DieResult(row.Low, row.High), row.Effect);
            Ability joined = list[roller] switch
            {
                SpellAbility spell => spell with { Effect = new Sequence([spell.Effect, step]) },
                TriggeredAbility triggered => triggered with { Effect = new Sequence([triggered.Effect, step]) },
                ActivatedAbility activated => activated with { Effect = new Sequence([activated.Effect, step]) },
                // "{3}{G}: Roll a d20. Activate only if this card is in your graveyard.": an ability that works from there.
                ZoneAbility { Ability: var there } zoned => zoned with { Ability = there with { Effect = new Sequence([there.Effect, step]) } },
                LoyaltyAbility loyalty => loyalty with { Effect = new Sequence([loyalty.Effect, step]) },
                ChapterAbility chapter => chapter with { Effect = new Sequence([chapter.Effect, step]) },
                _ => null,
            };
            if (joined is null)
                continue;
            list[roller] = joined;
            list.RemoveAt(i);
            i--;
        }
        return list;
    }

    public static IEnumerable<Ability> Rewrite(IEnumerable<Ability> abilities)
    {
        var list = JoinDieRows(abilities.Select(x => RewriteAbility(CountedInside(x))).ToList());
        for (var i = 1; i < list.Count; i++)
            if (list[i] is SpellAbility { Effect: StillOfKind { Kinds: [var kind, ..] } } && list[i - 1] is SpellAbility before)
            {
                list[i - 1] = new SpellAbility(Still(before.Effect, kind));
                list.RemoveAt(i);
                i--;
            }
            // "Enchanted land is a 3/3 black ooze creature. It's still a land.": the same of a standing rule.
            else if (list[i] is EffectLine { Effect: StillOfKind { Kinds: [var kept, ..] } } && list[i - 1] is StaticAbility standing)
            {
                list[i - 1] = standing with { Effect = Still(standing.Effect, kept) };
                list.RemoveAt(i);
                i--;
            }
        // "Destroy all creatures. They can't be regenerated. Threshold — If …, instead destroy all creatures, then create …" (Kirtar's Wrath): instead of both sentences,
        // which are of one destruction. (It was asked after the first, which had filled the graveyard by then.)
        for (var i = 2; i < list.Count; i++)
            if (list[i - 1] is SpellAbility { Effect: CantBeRegenerated barred } && list[i - 2] is SpellAbility { Effect: Destroy destroyed }
                && (list[i] is LabeledAbility { Ability: SpellAbility under } ? under : list[i]) is SpellAbility { Effect: var then } && IsInstead(then))
            {
                list[i - 2] = new SpellAbility(new Sequence([destroyed, barred]));
                list.RemoveAt(i - 1);
                break;
            }
        for (var i = 1; i < list.Count; i++)
            // ("Threshold — Return that card from your graveyard to the battlefield instead if …", Stitch Together: the ability word says nothing more.)
            if ((list[i] is LabeledAbility { Ability: SpellAbility named } ? named : list[i]) is SpellAbility { Effect: var effect } && IsInstead(effect) && list[i - 1] is SpellAbility previous)
            {
                list[i - 1] = new SpellAbility(Merge(previous.Effect, (Conditional)effect));
                list.RemoveAt(i);
                i--;
            }
            // "Investigate. If this spell was cast from a graveyard, investigate twice instead" (Secrets of the Key): the sentence is one keyword, which is done.
            else if (list[i] is SpellAbility { Effect: Conditional { Else: null } again } && InsteadOf(again.Then) is { } done && list[i - 1] is KeywordLine { Keywords: [var said] }
                     && MTGRulesIR.Lowering.NodeWalker.Nodes(done).OfType<KeywordAction>().Any(x => x.Actions is [var action] && action.Keyword == said.Keyword))
            {
                list[i - 1] = new SpellAbility(new Conditional(again.If, done, new KeywordAction([said])));
                list.RemoveAt(i);
                i--;
            }
            // "Return target creature to its owner's hand. If that creature is attacking, you may put it on top of its owner's library
            // instead.": under the condition the replacement is offered, and the step stands if it's declined. (A "you may choose both
            // instead" of modes is the modal rewrite's.)
            // ("Search your library for a basic land card, reveal it, put it into your hand, then shuffle. Morbid — You may put that card onto
            // the battlefield instead of putting it into your hand if …", Caravan Vigil: offered as the card found is put somewhere.)
            else if ((list[i] is LabeledAbility { Ability: SpellAbility worded } ? worded : list[i]) is SpellAbility { Effect: Conditional { Then: Optional { Effect: var maybe, Chooser: null or PlayerSelector { Kind: PlayerKind.You } } may, Else: null } offered }
                     && InsteadOf(maybe) is { } replacement and not ChooseModes && list[i - 1] is SpellAbility before)
            {
                Effect Offer(Effect step) => step is SearchLibrary { Placement: ChangeZone put } search && replacement is ChangeZone { Objects: Reference { Binding: null } } otherwise
                    ? search with { Placement = OfferOf(otherwise with { Objects = put.Objects }, put) } : OfferOf(replacement, step);
                Effect OfferOf(Effect replacement, Effect step) => new Conditional(offered.If,
                    new Sequence([Interpreter.SaidAs(may, may with { Effect = Fill(replacement, step) }), new Conditional(new OutcomeCondition(new PlayerSelector(PlayerKind.You), "DidNot"), step)]), step);
                // "Clash with an opponent, then return target creature to its owner's hand. If you win, you may put that creature on top
                // of its owner's library instead.": the last step is the one replaced.
                list[i - 1] = new SpellAbility(before.Effect is Sequence { Steps: [.., var last] } steps
                    ? steps with { Steps = [.. steps.Steps.Take(steps.Steps.Count - 1), Offer(last)] }
                    : Offer(before.Effect));
                list.RemoveAt(i);
                i--;
            }
        return list;
    }

    /// <summary>
    /// "If this spell was cast from a graveyard, instead create x of those tokens, where x is the number of creature cards in your
    /// graveyard" (The Final Days): the x is the replacement's, and the condition stands before both.
    /// </summary>
    static Ability CountedInside(Ability ability) =>
        ability is SpellAbility { Effect: LetVariable { Effect: Conditional { Then: Instead { Effect: { } counted } instead, Else: null } conditional } let } spell
            ? spell with { Effect = conditional with { Then = instead with { Effect = let with { Effect = counted } } } }
            : ability;

    /// <remarks>
    /// (And in an ability a permanent gives: "equipped creature has "{T}: this creature deals 1 damage …. If this creature is a Wizard,
    /// it deals 2 damage instead"", Sorcerer's Wand, which dealt both.)
    /// </remarks>
    static Ability RewriteAbility(Ability ability) => (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(RewriteOwn(ability), node =>
        node is GrantAbility { Ability: { } given } grant && RewriteOwn(given) is var told && !ReferenceEquals(told, given) ? grant with { Ability = told } : node);

    static Ability RewriteOwn(Ability ability) =>
        ability switch
        {
            SpellAbility spell => spell with { Effect = RewriteEffect(spell.Effect) },
            TriggeredAbility triggered => triggered with { Effect = RewriteEffect(triggered.Effect) },
            ActivatedAbility activated => activated with { Effect = RewriteEffect(activated.Effect) },
            LoyaltyAbility loyalty => loyalty with { Effect = RewriteEffect(loyalty.Effect) },
            ChapterAbility chapter => chapter with { Effect = RewriteEffect(chapter.Effect) },
            // "Channel — {x}{g}{g}, discard this card: …. It becomes a 0/0 green spirit creature with haste. It's still a land."
            ZoneAbility zoned => zoned with { Ability = zoned.Ability with { Effect = RewriteEffect(zoned.Ability.Effect) } },
            LabeledAbility labeled => labeled with { Ability = RewriteOwn(labeled.Ability) },
            FlavorAbility flavor => flavor with { Ability = RewriteOwn(flavor.Ability) },
            _ => ability,
        };

    /// <summary>"Becomes a 3/3 elemental creature. It's still a land.": the animation keeps the kind.</summary>
    static Effect Still(Effect effect, string kind) =>
        effect switch
        {
            Animate animate => animate with { Still = animate.Still ?? kind },
            Lasting lasting => lasting with { Effect = Still(lasting.Effect, kind) },
            Optional optional => Interpreter.SaidAs(optional, optional with { Effect = Still(optional.Effect, kind) }),
            Conditional conditional => conditional with { Then = Still(conditional.Then, kind) },
            // "Becomes an x/x elemental creature …, where x is Obuun's power. It's still a land."
            LetVariable let => let with { Effect = Still(let.Effect, kind) },
            // ("He becomes a human soldier creature … and gains indestructible. He's still a planeswalker.": the step that changes its types.)
            Sequence { Steps: { Count: > 0 } steps } => new Sequence(steps.Select((step, i) => i == Math.Max(Changing(steps), 0) ? Still(step, kind) : step).ToList()),
            _ => effect,
        };

    static int Changing(IReadOnlyList<Effect> steps)
    {
        for (var i = steps.Count - 1; i >= 0; i--)
            if (MTGRulesIR.Lowering.NodeWalker.Nodes(steps[i]).Any(x => x is Animate))
                return i;
        return steps.Count - 1;
    }

    /// <remarks>
    /// (And where all of it stands under one condition: "at the beginning of your end step, if you have the initiative, create a Treasure token.
    /// Create three of those tokens instead if you've completed a dungeon", Safana, Calimport Cutthroat.)
    /// </remarks>
    static Effect RewriteEffect(Effect effect)
    {
        if (effect is Conditional { Then: Sequence under } conditioned && under.Steps.Any(x => x is StillOfKind || IsInstead(x)))
            return conditioned with { Then = RewriteEffect(under) };
        if (effect is not Sequence sequence)
            return effect;
        var steps = JoinStills(sequence with { Steps = sequence.Steps.Select(RewriteEffect).ToList() }).Steps.ToList();
        for (var i = 1; i < steps.Count; i++)
            if (IsInstead(steps[i]) && !IsInstead(steps[i - 1]))
            {
                steps[i - 1] = Merge(steps[i - 1], (Conditional)steps[i]);
                steps.RemoveAt(i);
                i--;
            }
        return new Sequence(steps);
    }

    /// <summary>"It becomes a 0/0 elemental creature with haste. It's still a land." (a mode of Cosmium Confluence): said by the step before, which keeps the land its types.</summary>
    internal static Sequence JoinStills(Sequence sequence)
    {
        var steps = sequence.Steps.ToList();
        for (var i = 1; i < steps.Count; i++)
            if (steps[i] is StillOfKind { Kinds: [var kind, ..] })
            {
                // (Not always the step before: "becomes a creature with haste and "this creature's power and toughness are …."" (Druid Class) grants that between.)
                var animated = Math.Max(Changing(steps.Take(i).ToList()), 0);
                steps[animated] = Still(steps[animated], kind);
                steps.RemoveAt(i);
                i--;
            }
        return sequence with { Steps = steps };
    }

    static bool IsInstead(Effect effect) => effect is Conditional { Else: null } conditional && InsteadOf(conditional.Then) is not null;

    /// <summary>
    /// What an "instead" puts in place of the step before: its effect, or where it's the first of several steps
    /// ("instead that player reveals their hand, you choose a nonland card from it, then that player discards that
    /// card"), all of them.
    /// </summary>
    static Effect InsteadOf(Effect then) =>
        then switch
        {
            Instead instead => instead.Effect,
            Sequence { Steps: [Instead first, ..] } steps => new Sequence([first.Effect, .. steps.Steps.Skip(1)]),
            _ => null,
        };

    /// <remarks>
    /// "You may pay {G/W}. If you do, put a +1/+1 counter on it. If it's a Unicorn, put two +1/+1 counters on it instead" (Emiel the
    /// Blessed): instead of the one counter, so only when that was paid.
    /// </remarks>
    static Effect Merge(Effect previous, Conditional conditional) =>
        previous is Conditional { If: OutcomeCondition { Result: "Did" }, Else: null } did ? did with { Then = Merge(did.Then, conditional) } :
        // "When you do, this creature deals damage equal to the sacrificed creature's power to any target. If the sacrificed creature was a
        // Giant, this creature deals twice that much damage instead" (Surtland Flinger): asked in the "when you do", which has the target.
        previous is WhenDone reflexive ? reflexive with { Effect = Merge(reflexive.Effect, conditional) } :
        // "Search your library for a Vehicle card, reveal it, and put it into your hand. If this spell was cast from a graveyard, put that card
        // onto the battlefield instead" (From Father to Son): instead of where it was put, the search standing.
        previous is Sequence { Steps: [_, .., ChangeZone { Objects: var moved } last] } several && InsteadOf(conditional.Then) is ChangeZone { Objects: var movedInstead } && ThatCard(movedInstead) && moved is ObjectSelector { Quantifier: Quantifier.Those }
            ? new Sequence([.. several.Steps.Take(several.Steps.Count - 1), Merge(last, conditional)]) :
        // "You may search your library for a basic land card, reveal it, then shuffle and put that card on top. If you control a Dragon, put
        // that card onto the battlefield tapped instead" (Embermouth Sentinel).
        previous is Optional { Effect: SearchLibrary { Placement: ChangeZone placement } search } offered && InsteadOf(conditional.Then) is ChangeZone { Objects: var foundInstead } placedInstead && ThatCard(foundInstead)
            ? new Conditional(conditional.If, Interpreter.SaidAs(offered, offered with { Effect = search with { Placement = Fill(placedInstead, placement) } }), previous) :
        new Conditional(conditional.If, Fill(InsteadOf(conditional.Then), previous), previous);

    /// <summary>
    /// "Creatures you control get +1/+1 until end of turn. If this spell was kicked, those creatures get +2/+1 until end of turn instead":
    /// the replacement names, by reference, the objects the replaced effect selected.
    /// </summary>
    static bool SameObjects(object replacement, object previous) =>
        // "Return target creature card … to your hand. If …, return that card to the battlefield instead" (Shepherd of the Clouds, which
        // returned itself, and entered again, without end).
        ThatCard(replacement) && previous is Selector ||
        replacement is ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ Value: "Spell" }], Qualifiers: null, With: null, Controller: null } } && previous is ObjectSelector { Quantifier: Quantifier.Target } ||
        replacement is Reference reference && previous is ObjectSelector selector
        && (reference.Binding is { } bound ? bound == selector.Binding
            : reference.Text is { } text && (text.StartsWith("those ", StringComparison.Ordinal) || text.StartsWith("that ", StringComparison.Ordinal) || text is "it" or "they" or "them"));

    /// <summary>"That card", with no more said of it than where it is.</summary>
    static bool ThatCard(object selector) =>
        selector is ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or [{ Value: "Card" }], Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Controller: null } };

    /// <summary>"Deals twice that much damage instead": the amount the replaced damage would have dealt, which never was dealt.</summary>
    static Quantity ThatMuch(Quantity amount, Quantity replaced) => amount switch
    {
        Special { Kind: "ThatMuch" } => replaced,
        Adjusted { Base: Special { Kind: "ThatMuch" } } adjusted => adjusted with { Base = replaced },
        _ => amount,
    };

    /// <summary><paramref name="replacement"/> with the parts it leaves out (null properties, damage without a recipient) taken from <paramref name="previous"/> when they're the same kind of effect.</summary>
    public static Effect Fill(Effect replacement, Effect previous)
    {
        // "Instead it deals 10 damage to that permanent or player and the damage can't be prevented": the one step of the replaced kind takes what it leaves unsaid.
        if (replacement is Sequence parts && previous is not Sequence && parts.Steps.Count(x => x.GetType() == previous.GetType()) == 1)
            // ("If you have no cards in hand, instead search your library for a card, put it into your hand, then shuffle" (Infernal Tutor): it says its own shuffle.)
            return new Sequence(parts.Steps.Select((x, i) => x.GetType() == previous.GetType()
                ? Fill(x, previous is SearchLibrary { Ending: Shuffle } search && parts.Steps.Skip(i + 1).Any(step => step is Shuffle) ? search with { Ending = null } : previous) : x).ToList());
        // "If you control a white or blue permanent, this deals 1 damage to target creature. If you control a white permanent and a blue
        // permanent, this deals 3 damage instead" (Raka Sanctuary): the step replaced stands under a condition of its own.
        if (previous is Conditional { Then: { } under, Else: null } && replacement.GetType() == under.GetType())
            return Fill(replacement, under);
        if (replacement is LetVariable { Effect: { } measured } let && previous is not LetVariable)
            return let with { Effect = Fill(measured, previous) };
        if (replacement.GetType() != previous.GetType())
            return replacement;

        // "Counter that spell unless its controller pays {4} instead" (We Say Thee Nay!): the spell the replaced price was asked for.
        if (replacement is UnlessPaid { Effect: { } spared } unless && previous is UnlessPaid { Effect: { } sparedBefore })
            return unless with { Effect = Fill(spared, sparedBefore) };

        // "Create a token that's a copy of target creature. If this spell was kicked, create five of those tokens instead" (Rite of Replication): copies of
        // the target the replaced step declared, which the spell kicked had asked for no more.
        if (replacement is CreateTokens { Token: ThoseTokens } more && previous is CreateTokens { Token: TokenCopy copied })
            replacement = more with { Token = copied };

        // "Instead it deals 4 damage to that creature": a recipient left out, or named only as the one the replaced damage had.
        if (replacement is DealDamage damage && previous is DealDamage before)
            return damage with
            {
                // "Target creature you control deals damage … If this spell was kicked, the creature you control deals twice that much
                // damage instead": the replaced damage's source, named by reference, is still the target it declared.
                Source = damage.Source is null || damage.Source is Reference { Binding: { } named } && before.Source is ObjectSelector { Binding: var declared } && named == declared ? before.Source : damage.Source,
                Portions = damage.Portions.Select((portion, i) => portion.To is null or Reference { Binding: null, Text: "that permanent or player" or "that creature" or "that permanent" or "that player" or "that player or that planeswalker" or "those permanents or those players" } && before.Portions.Count > 0
                    ? portion with { To = before.Portions[Math.Min(i, before.Portions.Count - 1)].To, Amount = ThatMuch(portion.Amount, before.Portions[Math.Min(i, before.Portions.Count - 1)].Amount) }
                    : portion with { Amount = before.Portions.Count > 0 ? ThatMuch(portion.Amount, before.Portions[Math.Min(i, before.Portions.Count - 1)].Amount) : portion.Amount }).ToList(),
            };

        var clone = (Effect)replacement.GetType().GetMethod("<Clone>$")!.Invoke(replacement, null);
        foreach (var property in replacement.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            // ("Exile that creature until this creature leaves the battlefield. If …, instead exile the chosen creature" (Turncoat Kunoichi): for good.)
            if (property.CanWrite && !(replacement is Exile && property.Name == nameof(Exile.Until)) && property.GetValue(previous) is { } value && (property.GetValue(replacement) is null || SameObjects(property.GetValue(replacement), value)))
                property.SetValue(clone, value);
            // "Target player mills x cards. If …, that player mills twice that many cards instead": the replaced step's number,
            // which was never done (so nothing counts "that many" after it).
            else if (property.CanWrite && property.GetValue(previous) is Quantity said && property.GetValue(replacement) is Special { Kind: "ThatMany" or "ThatMuch" or "TwiceThatMany" } stated)
                property.SetValue(clone, stated.Kind == "TwiceThatMany" ? new Product(new Fixed(2), said) : said);
        return clone;
    }
}

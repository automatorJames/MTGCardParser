using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Exile the top card of your library. If it's a land card, …" on a trigger about another creature, "create a 1/1 Kor Soldier
/// creature token. You may attach an Equipment you control to it", "the owner of target permanent shuffles it into their library,
/// then reveals the top card of their library. If it's a permanent card, they put it onto the battlefield" (Chaos Warp): the token
/// just made or the card just turned up is what "it" means, not the target or the trigger's subject named before. Read in order,
/// through "you may", "if you do" and "otherwise", and from one sentence of a spell to the next. After "reveal cards from the top of
/// your library until you reveal a land card", "that card" is the land card, not every card revealed (Clifftop Lookout). "Return target
/// Equipment card from your graveyard to the battlefield, then attach it to that token" (Ratonhnhaké꞉ton): the Equipment, not the card itself.
/// </summary>
public static class WhatWasMade
{
    static readonly ObjectSelector _token = new(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", nameof(ObjectKind))]));
    static readonly ObjectSelector _card = new(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))]));

    static readonly Regex _revealIt = new(@"\breveal it\b", RegexOptions.IgnoreCase);
    static readonly Regex _drawnIt = new(@"\bdraw a card and reveal it\b", RegexOptions.IgnoreCase);
    static readonly Regex _onIt = new(@"\bcreate an? [^.""]*\btoken\b[^.""]*(\. (then )?|,? (and|then) )put [^.""]*\bcounters? on it\b", RegexOptions.IgnoreCase);

    static readonly Regex _quoted = new(@"""[^""]*""");

    /// <summary>Whether the text puts counters of that kind on "it", and none on "this …" or on the card by name.</summary>
    static bool OnlyOnIt(string kind, string text) =>
        kind is not null && Regex.IsMatch(text, $@"(?<!\S){Regex.Escape(kind)} counters? on it\b", RegexOptions.IgnoreCase)
        && !Regex.IsMatch(text, $@"(?<!\S){Regex.Escape(kind)} counters? on (?:\{{this\}}|~|this \w+)", RegexOptions.IgnoreCase);

    // "You may cast that card … if the spell's mana value is less than …" (Solstice Revelations): the card's, before it's cast.
    static readonly Regex _castIf = new(@"\bcast (it|that card)\b[^.]* if (that|the) spell's mana value\b", RegexOptions.IgnoreCase);

    static readonly Regex _several = new(@"\b(those cards|them)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        // "You may look at the top card of your library. If it shares a creature type with this creature, you may reveal it"
        // (Leaf-Crowned Elder): the card looked at, where the creature had revealed itself.
        if (text is not null && _revealIt.IsMatch(text))
            abilities = abilities.Select(ability => NodeWalker.Nodes(ability).Any(x => x is LookAt { What: ObjectSelector top, AnyTime: false } && OneFromTheTop(top))
                ? (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reveal { What: Self } reveal ? reveal with { What = _card } : node) : ability).ToList();
        // "Whenever equipped creature attacks, draw a card and reveal it" (Pact Weapon): the card drawn, where the creature had been revealed.
        if (text is not null && _drawnIt.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reveal { What: Reference { Binding: not null, Text: "it" } } reveal ? reveal with { What = _card } : node)).ToList();
        // Whether the line speaks of one card found ("that card", "it"), never of several.
        var one = text is not null && !_several.IsMatch(text);
        // "Create a 0/0 Fractal creature token. Put X +1/+1 counters on it" (Paradox Zone, Lattice Library, Fractal Harness): on the
        // token, where "it" was already taken for the card itself. (What the token is quoted to do ends its sentence; and with counters
        // for the card too, "put a +1/+1 counter on it for each invasion counter on this enchantment, then put an invasion counter on
        // this enchantment", Alien Invasion, those of the kind the text puts on "it".)
        if (text is not null && _onIt.IsMatch(_quoted.Replace(text, ".")) && abilities.SelectMany(NodeWalker.Nodes).OfType<PutCounters>().Where(x => x.Objects is Self).ToList() is { Count: > 0 } placed)
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is PutCounters { Objects: Self } put && (placed.Count == 1 || OnlyOnIt(put.Counters?.Kind, text))
                ? put with { Objects = new Reference(null, "it") } : node)).ToList();
        if (text is not null && _castIf.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is Conditional { If: CompareCount { Count: CharacteristicOf { Of: Reference { Binding: null, Text: "ThatSpell" } } measured } compared, Then: Optional { Effect: PlayCard } } asked
                    ? asked with { If = compared with { Count = measured with { Of = new Reference(null, "it") } } } : node)).ToList();
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Sequence { Steps: [ChangeZone { Objects: ObjectSelector { Filter.Qualifiers: { } kinds }, To.Zone: "Battlefield" } back, Attach { Attachment: Self } attach] } && kinds.Any(x => x is { Quality: "Equipment", Negated: false })
                ? new Sequence([back, attach with { Attachment = new Reference(null, "it") }]) : node)).ToList();
        Selector latest = null;
        return abilities.Select(ability =>
        {
            if (ability is SpellAbility { Effect: { } spell } said)
                return Told(spell, one, ref latest) is var told && ReferenceEquals(told, spell) ? ability : said with { Effect = told };
            latest = null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                TriggeredAbility { Effect: { } effect } triggered => Alone(effect, one) is var told && ReferenceEquals(told, effect) ? node : triggered with { Effect = told },
                ActivatedAbility { Effect: { } effect } activated => Alone(effect, one) is var told && ReferenceEquals(told, effect) ? node : activated with { Effect = told },
                ChapterAbility { Effect: { } effect } chapter => Alone(effect, one) is var told && ReferenceEquals(told, effect) ? node : chapter with { Effect = told },
                LoyaltyAbility { Effect: { } effect } loyalty => Alone(effect, one) is var told && ReferenceEquals(told, effect) ? node : loyalty with { Effect = told },
                _ => node,
            });
        }).ToList();
    }

    static Effect Alone(Effect effect, bool one)
    {
        Selector latest = null;
        return Told(effect, one, ref latest);
    }

    static Effect Told(Effect effect, bool one, ref Selector latest)
    {
        switch (effect)
        {
            case Sequence sequence:
            {
                List<Effect> steps = null;
                for (var i = 0; i < sequence.Steps.Count; i++)
                    if (Told(sequence.Steps[i], one, ref latest) is var step && !ReferenceEquals(step, sequence.Steps[i]))
                        (steps ??= [.. sequence.Steps])[i] = step;
                return steps is null ? sequence : new Sequence(steps);
            }
            case Optional { Effect: { } inner } optional:
                return Told(inner, one, ref latest) is var may && ReferenceEquals(may, inner) ? effect : optional with { Effect = may };
            // "For each creature exiled this way, its controller reveals cards … until they reveal a creature card, puts that card onto the
            // battlefield" (Chaos Mutation): within each turn of it; what was brought before, or in the turn before, isn't meant.
            case ForEachOf { Effect: { } inner } forEach when NodeWalker.Nodes(inner).Any(x => x is RevealUntil):
            {
                latest = null;
                return Alone(inner, one) is var each && ReferenceEquals(each, inner) ? effect : forEach with { Effect = each };
            }
            case PlayerDoes { Effect: { } inner } does:
                return Told(inner, one, ref latest) is var done && ReferenceEquals(done, inner) ? effect : does with { Effect = done };
            case Lasting { Effect: { } inner } lasting:
                return Told(inner, one, ref latest) is var lasts && ReferenceEquals(lasts, inner) ? effect : lasting with { Effect = lasts };
            case Otherwise { Effect: { } inner } otherwise:
                return Told(inner, one, ref latest) is var other && ReferenceEquals(other, inner) ? effect : otherwise with { Effect = other };
            // "Create a … token named Axe …. When you do, attach it to target creature you control" (Dáin Ironfoot).
            case WhenDone { Effect: { } inner } when latest is not null && ReferenceEquals(latest, _token):
                return Told(inner, one, ref latest) is var reflexive && ReferenceEquals(reflexive, inner) ? effect : ((WhenDone)effect) with { Effect = reflexive };
            case Delayed { Effect: { } inner } delayed:
                return Told(inner, one, ref latest) is var later && ReferenceEquals(later, inner) ? effect : delayed with { Effect = later };
            case Conditional { If: { } condition, Then: { } then } conditional:
            {
                var before = latest;
                var asked = before is null ? condition : (Condition)SelfReferenceRepair.Rewrite(condition, Meant(before, []));
                var held = Told(then, one, ref latest);
                var otherwise = before;
                var not = conditional.Else is null ? null : Told(conditional.Else, one, ref otherwise);
                // After the condition "it" is still what was asked about, if anything was.
                latest = before ?? latest;
                return ReferenceEquals(asked, condition) && ReferenceEquals(held, then) && ReferenceEquals(not, conditional.Else) ? effect
                    : conditional with { If = asked, Then = held, Else = not };
            }
        }
        var own = NodeWalker.Nodes(effect).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        // (A token's own abilities and a granted one keep their "it": whoever has them says it. "If you cast a spell this way, pay life
        // equal to its mana value rather than paying its mana cost" (Nashi, Moon Sage's Scion): the spell's, not every card's exiled.)
        var result = latest is null || NodeWalker.Nodes(effect).Any(x => x is Ability or PayLife) ? effect : (Effect)SelfReferenceRepair.Rewrite(effect, Meant(latest, own));
        latest = Brought(effect, one) ?? (NodeWalker.Nodes(effect).OfType<ObjectSelector>().Any(x => x.Quantifier is Quantifier.Target or Quantifier.Any or Quantifier.Count) ? null : latest);
        return result;
    }

    /// <summary>The token a step makes or the one card it turns up from a library; null for any other step.</summary>
    static Selector Brought(Effect step, bool one) => step switch
    {
        CreateTokens { Token: TokenCopy or TokenSpec { Predefined: null } } => _token,
        RevealUntil { Until: PlayerAction { What: ObjectSelector { Filter: { } sought } } } when one && (sought.Qualifiers is { Count: > 0 } || sought.With is { Count: > 0 }) =>
            new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: sought.Kinds, Qualifiers: sought.Qualifiers, With: sought.With)),
        RevealUntil => _card,
        Exile { Objects: ObjectSelector top } when OneFromTheTop(top) => _card,
        Reveal { What: ObjectSelector top } when OneFromTheTop(top) => _card,
        LookAt { What: ObjectSelector top, AnyTime: false } when OneFromTheTop(top) => _card,
        _ => null,
    };

    static bool OneFromTheTop(ObjectSelector cards) =>
        cards is { Count: null or Fixed { Value: 1 }, Filter: { Zone.Zone: "Library", Qualifiers: { } qualifiers } } && qualifiers.Any(x => x.Quality == "Top");

    static Func<IrNode, IrNode> Meant(Selector latest, HashSet<string> own)
    {
        var card = !ReferenceEquals(latest, _token);
        var found = card && !ReferenceEquals(latest, _card);
        bool It(Selector x) => x is Reference { Text: { } text } it && (it.Binding is null || !own.Contains(it.Binding))
            && (text is "it" or "it's" or "its" || text == (card ? "that card" : "that token") || !card && it.Binding is not null && text is "they" or "them")
            || found && x is ObjectSelector { Quantifier: Quantifier.Those, Binding: null, Count: null, Filter: null or { Kinds: null or [{ Value: nameof(ObjectKind.Card) }], Qualifiers: null, With: null, Zone: null, Controller: null } };
        return node => node switch
        {
            IsKind { Object: { } of } kind when It(of) => kind with { Object = latest },
            ObjectIs { Object: { } of, Tense: null } state when It(of) => state with { Object = latest },
            CharacteristicOf { Of: { } of } measure when It(of) => measure with { Of = latest },
            ChangeZone { Objects: ObjectSelector, To.Zone: "Library" } => node,
            ChangeZone { Objects: { } of } move when It(of) => move with { Objects = latest },
            Exile { Objects: { } of } exile when It(of) => exile with { Objects = latest },
            PlayCard { Card: { } of } play when card && It(of) => play with { Card = latest },
            Reveal { What: { } of } reveal when card && It(of) => reveal with { What = latest },
            PutCounters { Objects: { } of } put when !card && It(of) => put with { Objects = latest },
            Pump { Objects: { } of } pump when !card && It(of) => pump with { Objects = latest },
            Sacrifice { Objects: { } of } sacrifice when !card && It(of) => sacrifice with { Objects = latest },
            Animate { Objects: { } of } animate when !card && It(of) => animate with { Objects = latest },
            BecomesAspect { Objects: { } of } becomes when !card && It(of) => becomes with { Objects = latest },
            // (To a creature it aims at; "if that enchantment is an aura, you may attach it to the token", Ajani's Chosen, is the enchantment.)
            Attach { Attachment: { } of, To: ObjectSelector { Quantifier: Quantifier.Target } } attach when !card && It(of) => attach with { Attachment = latest },
            Attach { To: { } of } attach when !card && It(of) => attach with { To = latest },
            _ => node,
        };
    }
}

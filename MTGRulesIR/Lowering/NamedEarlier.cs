using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What a sentence names that an earlier one brought up, where the words alone don't say which.
/// "Separate them into two piles. An opponent chooses one of those piles. Put that pile into your hand" (Steam Augury): you separate
/// them and the opponent picks. "Draw a card for each creature you control with a +1/+1 counter on it. Those creatures gain
/// indestructible" (Inspiring Call): the ones counted, and not the cards drawn. "Choose target creature …. You may sacrifice an artifact
/// or creature. If you do, put a stun counter on the chosen creature" (Vengeful Villagers): not the one sacrificed. "Each of those
/// creatures you don't control" (Lost in the Maze): only those. "When the token leaves the battlefield" (Dance of Many), in a line that
/// makes none: the one the permanent made.
/// </summary>
public static class NamedEarlier
{
    static readonly Regex _narrowed = new(@"^(those|the chosen) (?:creature|permanent)s you (don't )?control$", RegexOptions.IgnoreCase);
    static readonly Regex _putsRevealed = new(@"^each (player|opponent) reveals [^.]*, puts all [^.]* onto the battlefield", RegexOptions.IgnoreCase);
    static readonly Regex _exceptIf = new(@"\bexcept it enters with [^.,]* if you control that creature", RegexOptions.IgnoreCase);

    static readonly Regex _mayPutRevealed = new(@"\bthat player reveals the top card of their library\. if it's [^.]*, the player may put it onto the battlefield", RegexOptions.IgnoreCase);
    static readonly Regex _opponentsOf = new(@"^[^""]*\bthat player's opponents\b", RegexOptions.IgnoreCase);
    static readonly Regex _threeTimes = new(@"\bwhere x is three times (this|that|its|the)\b", RegexOptions.IgnoreCase);
    static readonly Regex _thoseCards = new(@"\b(?:those|that) (land|creature|artifact|permanent|enchantment) cards?\b", RegexOptions.IgnoreCase);
    static readonly Regex _theOthers = new(@"\bchooses one of those cards\. shuffle that card into your library\. you may cast the other cards\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        text ??= "";
        abilities = Piles(abilities);
        abilities = abilities.Select(Drawn).ToList();
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Sequence sequence => OnceCopied(Placed(sequence)),
            _ => node,
        })).ToList();
        abilities = TheChosen(abilities);
        abilities = Counted(abilities);
        abilities = TheToken(abilities);
        // "If it has one or more +1/+1 counters on it, you may remove all of them": the +1/+1 counters, and no others there are.
        if (text.Contains("remove all of them", StringComparison.OrdinalIgnoreCase)
            && abilities.SelectMany(NodeWalker.Nodes).OfType<HasCountersCondition>().Select(x => x.Counters?.Kind).Distinct().ToList() is [{ } counted])
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is RemoveCounters { Counters: { Kind: null, Count: Special { Kind: "All" } } counters } remove
                ? remove with { Counters = counters with { Kind = counted } } : node)).ToList();
        // "If the copy is a permanent spell, it gains haste" (Spider-Verse): "it" is the copy, not the spell cast.
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
            node is Conditional { If: IsKind { Object: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: nameof(ObjectKind.Copy) }] } copy }, Then: { } then } so
                ? so with { Then = (Effect)SelfReferenceRepair.Rewrite(then, inner => inner is Reference { Binding: null, Text: "it" } ? copy : inner) } : node)).ToList();
        if (_putsRevealed.IsMatch(text) || _mayPutRevealed.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ChangeZone { UnderControlOf: null, To.Zone: nameof(Zone.Battlefield) } put
                ? put with { UnderControlOf = new PlayerSelector(PlayerKind.OwnerOf) } : node)).ToList();
        abilities = Cards(abilities, text);
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            // "With a hexproof counter and an indestructible counter on it" (Perennation, Gilraen): each of them.
            ChangeZone { With: { } with } put when with.Any(x => x is Sequence) => put with { With = with.SelectMany(x => x is Sequence several ? several.Steps : [x]).ToList() },
            // "An opponent chooses target creature they control" (Echo Chamber): the one who chooses.
            ChooseEffect { Chooser: PlayerSelector { Kind: PlayerKind.AnyOpponent } chooser, From: [ObjectSelector { Quantifier: Quantifier.Target, Filter: { With: null, Controller.Player: Reference { Binding: null, Text: "they" } } theirs } target] } choose =>
                choose with { From = [target with { Filter = theirs with { Controller = theirs.Controller with { Player = chooser }, With = [new ChosenBy(chooser)] } }] },
            // "Reveal cards until you reveal a creature card for each wild vote" (Selvala's Stampede): that many, and not the first one again each time.
            ForEachOf { Effect: RevealUntil { Until: PlayerAction { Count: null } found } until, Count: { } many } => until with { Until = found with { Count = many } },
            Sequence sequence => ItGains(sequence),
            _ => node,
        })).ToList();
        if (_opponentsOf.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is PlayerSelector { Kind: PlayerKind.EachOpponent, Of: null } each ? each with { Of = new PlayerSelector(PlayerKind.ThatPlayer) } : node)).ToList();
        if (_threeTimes.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is LetVariable { Definition: CharacteristicOf or CountOf } let ? let with { Definition = new Product(new Fixed(3), let.Definition) } : node)).ToList();
        if (_exceptIf.IsMatch(text))
            abilities = abilities.Select(ExceptIf).ToList();
        return abilities;
    }

    /// <summary>"Each land you control of that type becomes a copy of target creature you control and gains haste" (March from Velis Vel): those that did, which aren't lands of the type any more.</summary>
    static IrNode OnceCopied(IrNode node)
    {
        if (node is not Sequence { Steps: var steps } sequence || steps.OfType<BecomeCopy>().Select(x => x.Objects).OfType<ObjectSelector>().FirstOrDefault(x => x is { Binding: not null, Quantifier: Quantifier.Each or Quantifier.All }) is not { } copied)
            return node;
        var at = steps.ToList().FindIndex(x => x is BecomeCopy);
        return sequence with { Steps = steps.Select((x, i) => i > at && x is Pump { Objects: ObjectSelector { Binding: { } binding } } pump && binding == copied.Binding ? pump with { Objects = new Reference(binding, "them") } : x).ToList() };
    }

    static List<Ability> Piles(List<Ability> abilities)
    {
        var at = abilities.FindIndex(x => x is SpellAbility { Effect: ChooseEffect { Kinds: null, Chooser: { } chooser, From: [ObjectSelector { Quantifier: Quantifier.Count, Filter: { Kinds: null, With: [Related { Relation: Relation.Among, To: Reference { Binding: null, Text: "those" } }] } }] } }
            && chooser is PlayerSelector);
        if (at < 1 || at + 1 >= abilities.Count || !NodeWalker.Nodes(abilities[at - 1]).Any(x => x is SeparateIntoPiles)
            || !NodeWalker.Nodes(abilities[at + 1]).Any(IsPile))
            return abilities;
        var picks = ((ChooseEffect)((SpellAbility)abilities[at]).Effect).Chooser;
        var made = abilities.ToList();
        // (Whoever separates them where the text doesn't say is the one it speaks to.)
        made[at - 1] = (Ability)SelfReferenceRepair.Rewrite(made[at - 1], node => node is SeparateIntoPiles { By: null } apart ? apart with { By = new PlayerSelector(PlayerKind.You) } : node);
        made[at + 1] = (Ability)SelfReferenceRepair.Rewrite(made[at + 1], node => IsPile(node) && node is ObjectSelector pile ? pile with { Filter = pile.Filter with { With = [new ChosenBy(picks)] } } : node);
        made.RemoveAt(at);
        return made;
    }

    static bool IsPile(IrNode node) => node is ObjectSelector { Quantifier: Quantifier.Any, Filter: { Kinds: [{ Value: "Pile" }], With: null } };

    /// <summary>"If you would draw a card, instead look at the top three cards of your library, then put one into your hand and the rest into
    /// your graveyard" (Underrealm Lich): all of it is what happens instead.</summary>
    static Ability Drawn(Ability ability) =>
        ability is EffectLine { Effect: Sequence { Steps: [Replacement { Instead: Instead { Effect: LookAt } first } replacement, ..] } line } && line.Steps.Skip(1).All(x => x is ChangeZone)
            ? new ReplacementAbility(replacement with { Instead = new Sequence([first, new Sequence(line.Steps.Skip(1).ToList())]) })
            : ability;

    /// <summary>"Each player may search their library for … and put them onto the battlefield tapped" (New Frontiers): what each found, where it was a step
    /// of its own in which every player put all of it.</summary>
    static Sequence Placed(Sequence sequence)
    {
        if (sequence.Steps is not [SearchLibrary { Placement: null, Searcher: PlayerSelector { Kind: PlayerKind.ThatPlayer } } search, PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent }, Effect: ChangeZone { To.Zone: nameof(Zone.Battlefield) } put }]
            || put.Objects is not (Reference { Binding: null, Text: "them" or "it" } or ObjectSelector { Quantifier: Quantifier.Those }))
            return sequence;
        var found = new ObjectSelector(Quantifier.Those, new ObjectFilter([new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], [new Qualifier("Found", Vocabulary: "Provenance")]));
        return new Sequence([search with { Placement = put with { Objects = found } }]);
    }

    static List<Ability> TheChosen(List<Ability> abilities)
    {
        var chosen = abilities.SelectMany(NodeWalker.Nodes).OfType<ChooseEffect>().Where(x => x.From is not null).ToList();
        var names = chosen.SelectMany(x => x.From).OfType<ObjectSelector>().Select(x => x.Binding).ToList();
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
        {
            // "Choose a nonlegendary creature on the battlefield. Target creature becomes a copy of that creature" (Cytoshape): of the one chosen, not of itself.
            if (node is BecomeCopy { Objects: ObjectSelector { Binding: { } copier }, Of: Reference { Text: "that creature", Binding: { } copied } original } copy && copier == copied && names is [{ } picked] && picked != copier)
                return copy with { Of = original with { Binding = picked } };
            if (node is not Reference { Text: { } said } reference)
                return node;
            if (_narrowed.Match(said) is { Success: true } narrowed)
            {
                var whose = new Controlled(new PlayerSelector(PlayerKind.You), "Control", narrowed.Groups[2].Success);
                var kind = said.Contains("creature") ? new Term("Creature", "CardType") : new Term(nameof(ObjectKind.Permanent), nameof(ObjectKind));
                if (narrowed.Groups[1].Value == "those" && reference.Binding is null)
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter([kind], Controller: whose));
                if (narrowed.Groups[1].Value != "those" && chosen.Count == 1 && names.Count > 1 && !names.Contains(null))
                    return new ObjectSelector(Quantifier.All, new ObjectFilter([kind], Controller: whose, With: [new Related(Relation.Among, new Union(names.Select(x => (Selector)new Reference(x, "the chosen permanents")).ToList()))]));
            }
            // One thing was chosen, and this isn't it.
            return said is "the chosen creature" or "the chosen permanent" or "the chosen card" && reference.Binding is not null && chosen.Count == 1 && names is [{ } only] && reference.Binding != only
                ? reference with { Binding = only, Antecedent = null } : node;
        })).ToList();
    }

    static List<Ability> Counted(List<Ability> abilities)
    {
        var said = abilities.SelectMany(NodeWalker.Nodes).ToList();
        // "Any number of target players each mill two cards. … each of those players mills ten cards instead" (Court of Cunning).
        if (said.Any(x => x is Reference { Binding: null, Text: "those players" })
            && said.OfType<ObjectSelector>().Where(x => x is { Binding: not null, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] }).DistinctBy(x => x.Binding).ToList() is [var players])
            return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reference { Binding: null, Text: "those players" } they ? they with { Binding = players.Binding } : node)).ToList();
        if (!said.Any(x => x is Reference { Binding: null, Text: "those creatures" }))
            return abilities;
        var named = said.OfType<ObjectSelector>().Where(x => x.Binding is not null).DistinctBy(x => x.Binding).ToList();
        // "Deals damage to each of those creatures equal to the number of attacking creatures" (Lightmine Field): what is only counted isn't meant.
        if (said.OfType<TriggeredAbility>().Any(x => x.Trigger is ObjectEvent { Subject: ObjectSelector { Count: Special { Kind: "OneOrMore" } } }))
            named.RemoveAll(x => said.OfType<CountOf>().Any(c => ReferenceEquals(c.Of, x)));
        // (Also "one or more Mutants, Ninjas, and/or Turtles", Heroes in a Half Shell: creatures by the types they have.)
        if (named is not [{ Filter.Kinds: { Count: > 0 } kinds } one] || kinds is not [{ Value: "Creature" }] && kinds.Any(x => x.Vocabulary != "CreatureType")
            || !(said.OfType<ForEachOf>().Any(x => x is { Effect: Draw, Count: CountOf { Of: ObjectSelector counted } } && counted.Binding == one.Binding)
                // "X target creatures can't be blocked this turn. Until end of turn, those creatures gain …" (Open into Wonder): the rule about them does nothing to them that could name them.
                || said.OfType<CombatRestriction>().Any(x => x.Objects is ObjectSelector { Quantifier: Quantifier.Target } restricted && restricted.Binding == one.Binding)
                || said.OfType<TriggeredAbility>().Any(x => x.Trigger is ObjectEvent { Subject: ObjectSelector { Count: Special { Kind: "OneOrMore" } } several } && several.Binding == one.Binding)))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Reference { Binding: null, Text: "those creatures" } those ? those with { Binding = one.Binding } : node)).ToList();
    }

    /// <summary>"Reveal cards until you reveal two land cards. Put those land cards onto the battlefield" (Skyserpent Seeker, The Ring Goes South): cards
    /// of that kind, and not lands, which only a permanent is. "You may cast the other cards" (Emergent Ultimatum): all but the one chosen.</summary>
    static List<Ability> Cards(List<Ability> abilities, string text)
    {
        if (_theOthers.IsMatch(text))
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those } } play ? play with { Card = new ObjectSelector(Quantifier.Rest, new ObjectFilter()) } : node)).ToList();
        var kinds = _thoseCards.Matches(text).Select(x => x.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (kinds.Count == 0 || !abilities.SelectMany(NodeWalker.Nodes).Any(x => x is RevealUntil))
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ } kind], Qualifiers: null, With: null } filter } those } put && kinds.Contains(kind.Value)
            ? put with { Objects = those with { Filter = filter with { Kinds = [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers = [new Qualifier(kind.Value, Vocabulary: kind.Vocabulary)] } } } : node)).ToList();
    }

    /// <summary>"Put a land card from their graveyard onto the battlefield. It gains '…'" (Realmbreaker): the card put there, and not what says it.
    /// "Target creature gets +1/+0, becomes black, and gains shadow" (Traitor's Clutch): the creature gains it.</summary>
    static Sequence ItGains(Sequence sequence)
    {
        List<Effect> steps = null;
        for (var i = 1; i < sequence.Steps.Count; i++)
        {
            if (sequence.Steps[i] is GrantAbility { Objects: Self } grant && sequence.Steps[i - 1] is ChangeZone { To.Zone: nameof(Zone.Battlefield) })
                (steps ??= [.. sequence.Steps])[i] = grant with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) };
            if (sequence.Steps[i] is Pump { Objects: null } pump && sequence.Steps[i - 1] is BecomesAspect { Objects: Reference { Binding: not null } one })
                (steps ??= [.. sequence.Steps])[i] = pump with { Objects = one };
        }
        return steps is null ? sequence : new Sequence(steps);
    }

    static List<Ability> TheToken(List<Ability> abilities)
    {
        if (abilities is not [TriggeredAbility { Trigger: ObjectEvent { Events: ["LeavesTheBattlefield"] } } leaves] || NodeWalker.Nodes(leaves).Any(x => x is CreateTokens or TokenSpec))
            return abilities;
        ObjectSelector Made(ObjectSelector token, Quantifier quantifier) => token with { Quantifier = quantifier, Filter = token.Filter with { With = [new Related(Relation.CreatedWith, new Self())] } };
        static bool Named(IrNode node) => node is ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ Value: "Token" }], With: null } };
        var trigger = (ObjectEvent)leaves.Trigger;
        return
        [
            leaves with
            {
                Trigger = Named(trigger.Subject) ? trigger with { Subject = Made((ObjectSelector)trigger.Subject, Quantifier.Any) } : trigger,
                Effect = trigger.Subject is Self ? (Effect)SelfReferenceRepair.Rewrite(leaves.Effect, node => Named(node) ? Made((ObjectSelector)node, Quantifier.All) : node) : leaves.Effect,
            },
        ];
    }

    /// <summary>"… enter as a copy of any creature on the battlefield, except it enters with a shield counter on it if you control that creature"
    /// (Undercover Operative): the condition is about the counter, and not about being a copy at all.</summary>
    static Ability ExceptIf(Ability ability)
    {
        if (ability is not EffectLine { Effect: Conditional { Else: null, If: Controls condition, Then: Optional { Effect: BecomeCopy { Exceptions: [PutCounters counters], Of: ObjectSelector of } copy } may } } line)
            return ability;
        var original = of.Binding is null ? of with { Binding = "#1" } : of;
        var asked = condition with { Objects = new Reference(original.Binding, "that creature") };
        return line with { Effect = may with { Effect = copy with { Of = original, Exceptions = [new Conditional(asked, counters)] } } };
    }
}

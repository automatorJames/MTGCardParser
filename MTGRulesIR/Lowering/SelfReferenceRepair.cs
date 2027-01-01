using System.Collections;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Repairs "it" and "them" bound to the card itself where they mean cards the effect just found: "look at the top
/// four cards of your library. you may reveal a human card from among them and put it into your hand" on a creature
/// had "from among them" and "put it" both meaning this creature, which would put the creature into its owner's hand.
/// After a step that reveals, looks at or searches for other cards, moving "this" means moving those cards, and
/// "from among this" means from among them; so does a later "it" bound outside the steps ("whenever this creature or
/// another elemental you control enters, look at the top card of your library. if it's a land card, you may put it
/// onto the battlefield tapped" had "it" as the elemental).
/// </summary>
public static class SelfReferenceRepair
{
    static readonly ObjectSelector _thoseCards = new(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))]));

    /// <summary>What the step before made: the token created, the creature manifested.</summary>
    static readonly ObjectSelector _thoseMade = new(Quantifier.Those, new ObjectFilter());

    public static Ability Repair(Ability ability) => (Ability)Rewrite(ability, Fix);

    /// <summary>
    /// A line's spell abilities read as one sequence of steps: "reveal the top card of target opponent's library. if
    /// it's a land, you gain 1 life" lowers as two spell abilities, and "it's" is the card revealed by the first.
    /// </summary>
    public static List<Ability> RepairLine(List<Ability> abilities)
    {
        // "Counter target spell. If that spell is countered this way, put it on top of its owner's library instead of
        // into that player's graveyard": the second sentence is where the countering puts it.
        for (var i = abilities.Count - 1; i > 0; i--)
            if (abilities[i] is SpellAbility { Effect: CounterSpell { Objects: null } instead } && abilities[i - 1] is SpellAbility { Effect: CounterSpell { Objects: not null, To: null } counter } countering)
            {
                abilities = abilities.ToList();
                abilities[i - 1] = countering with { Effect = counter with { To = instead.To, UnderControlOf = instead.UnderControlOf, Only = instead.Only } };
                abilities.RemoveAt(i);
            }
        // "{X}, {T}: this creature deals X damage to target creature. Spend only red mana on X": the rule is the cost's.
        // After anything else (a mode) it has no cost to be a rule of, and stays unread.
        for (var i = abilities.Count - 1; i > 0; i--)
            if (abilities[i] is XManaOnly only)
            {
                abilities = abilities.ToList();
                if (abilities[i - 1] is ActivatedAbility { Costs: { } costs } activated && costs.OfType<PayMana>().FirstOrDefault(x => x.Symbols.Contains("{x}")) is { } withX)
                {
                    abilities[i - 1] = activated with { Costs = costs.Select(x => ReferenceEquals(x, withX) ? withX with { XColor = only.Color } : x).ToList() };
                    abilities.RemoveAt(i);
                }
                else
                    abilities[i] = new OpaqueAbility($"spend only {only.Color.ToLowerInvariant()} mana on x", "SpendOnlyManaOnX");
            }
        // "{T}: add one mana of any color. Spend this mana only to cast a legendary spell, and that spell can't be countered":
        // what the mana brings with it stays with it, and what it may be spent on stands beside it.
        for (var i = abilities.Count - 1; i >= 0; i--)
            if (abilities[i] is ActivatedAbility { Effect: Sequence { Steps: [AddMana added, Sequence { Steps: [ManaRestriction restricted, ManaSpentRider rider] }] } } makes)
            {
                abilities = abilities.ToList();
                abilities[i] = makes with { Effect = new Sequence([added, rider]) };
                abilities.Insert(i + 1, new StaticAbility(restricted));
            }
        var spells = abilities.Select((ability, i) => (ability, i)).Where(x => x.ability is SpellAbility).ToList();
        var result = abilities.ToList();
        if (spells.Count >= 2 && Repaired(spells.Select(x => ((SpellAbility)x.ability).Effect).ToList()) is { } repaired)
            for (var n = 0; n < spells.Count; n++)
                result[spells[n].i] = ((SpellAbility)spells[n].ability) with { Effect = repaired[n] };
        result = result.Select(ability => (Ability)AttachToIt(Rewrite(ability, AttachAfterMaking))).ToList();
        return result.Select(ability => (Ability)Rewrite(ability, node => node switch
        {
            // "Exile the top card of target player's library. if it's a land card": "it" is a card, not the player.
            ObjectIs { Object: Reference { Antecedent: "player" or "opponent" } } objectIs => objectIs with { Object = _thoseCards },
            // "All slivers have '{2}, sacrifice this permanent: draw a card'": in an ability a permanent is given, the one
            // who acts is its controller, not the permanents it's given to (the sentence's subject outside the quotes).
            GrantAbility { Ability: { } given } grant => (Rewrite(given, ActorIsYou) is var acted && !ReferenceEquals(acted, given) ? grant with { Ability = (Ability)acted } : grant),
            // "Look at target player's hand and choose two cards from it. Put them on top of that player's library": the cards.
            ChangeZone { Objects: Reference { Antecedent: "player" or "opponent", Text: "them" or "it" } } moved => moved with { Objects = _thoseMade },
            IsKind { Object: Reference { Antecedent: "player" or "opponent" } } isKind => isKind with { Object = _thoseCards },
            // "When this creature dies, target player loses life equal to its power": a player has no power or mana value; "its"
            // is the object the line is about (what the trigger is about, or the card just acted on), not the player.
            CharacteristicOf { Of: Reference { Antecedent: "player" or "opponent", Text: "its" } } ofPlayer => ofPlayer with { Of = new Reference(null, "its") },
            // "Put up to x +1/+0 counters on this creature. This ability can't cause the total number of +1/+0 counters on
            // this creature to be greater than four": the limit is the counters'.
            Sequence { Steps: var capped } when capped.OfType<CounterCap>().FirstOrDefault() is { } cap && capped.Any(x => x is PutCounters { Counters: { } limited } && limited.Kind == cap.Kind) =>
                capped.Where(x => !ReferenceEquals(x, cap)).Select(x => x is PutCounters { Counters: { } spec } put && spec.Kind == cap.Kind ? put with { Counters = spec with { Cap = cap.Limit } } : x).ToList() is var kept && kept.Count == 1
                    ? kept[0]
                    : new Sequence(kept),
            // "Prevent the next 5 damage that would be dealt this turn to any number of targets, divided as you choose".
            PreventDamage { To: DividedAmong shared } prevented => prevented with { To = shared.Recipients, Divided = true },
            // "As long as you control exactly one creature, that creature gets +2/+0": the one that is counted.
            StaticAbility { While: CompareCount { Count: CountOf { Of: ObjectSelector counted }, Comparison: Comparison.Equal, Threshold: Fixed { Value: 1 } }, Effect: { } standing } only =>
                only with { Effect = (Effect)Rewrite(standing, x => x is Reference { Binding: null, Text: "that creature" or "that permanent" } ? counted : x) },
            // "If enchanted equipment is attached to a creature, destroy that creature": the one it's attached to.
            Conditional { If: Did { Effect: Remains { State: "Attached" or "WasAttached", Objects: { } worn } }, Then: { } hostNamed } hosted =>
                hosted with { Then = (Effect)Rewrite(hostNamed, x => x is Reference { Binding: null, Text: "that creature" or "that permanent" }
                    ? new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Permanent), nameof(ObjectKind))], With: [new Related(Relation.HostOf, worn)]))
                    : x) },
            // "{this} deals 3 damage to any target. If it's a creature, it can't be regenerated this turn": the target, which the rest names.
            SpellAbility { Effect: Conditional { If: IsKind { Object: Self } spellIs, Then: { } about } ofTarget } said
                when NodeWalker.Nodes(about).OfType<Reference>().FirstOrDefault(x => x is { Binding: not null, Text: "it" }) is { } meant =>
                said with { Effect = ofTarget with { If = spellIs with { Object = meant } } },
            // "Put a +1/+1 counter on target creature you control if it's legendary", "… on equipped creature if it's
            // white": an "it's" nothing before it named is the object the effect names.
            Conditional { If: { } condition, Then: { } then } conditional when UnboundSubject(condition) && SubjectOf(then) is { } subject =>
                conditional with { If = (Condition)Rewrite(condition, x => x switch
                {
                    ObjectIs { Object: Reference { Binding: null } } objectIs => objectIs with { Object = subject },
                    IsKind { Object: Reference { Binding: null } } isKind => isKind with { Object = subject },
                    _ => x,
                }) },
            _ => node,
        })).ToList();
    }

    /// <summary>An effect whose actor is lowered as permanents (no player, no target) with "you" as its actor instead.</summary>
    static IrNode ActorIsYou(IrNode node)
    {
        // "All Slivers have '{t}: choose a card name …'" (Dementia Sliver): who chooses, likewise.
        if (node is ChooseEffect { Chooser: ObjectSelector { Quantifier: not Quantifier.Target } } choosing)
            return choosing with { Chooser = new PlayerSelector(PlayerKind.You) };
        if (node is not Effect || node.GetType().GetProperty("Player") is not { CanWrite: true } property
            || property.GetValue(node) is not ObjectSelector { Quantifier: not Quantifier.Target } actor
            || actor.Filter?.Kinds?.Any(k => k.Value == nameof(ObjectKind.Player) || k.Vocabulary == "PlayerIdentity") == true)
            return node;
        var copy = (IrNode)node.GetType().GetMethod("<Clone>$")!.Invoke(node, null);
        property.SetValue(copy, new PlayerSelector(PlayerKind.You));
        return copy;
    }

    /// <summary>What an effect acts on, as a condition about "it" would name it: its one target (by binding), or the one permanent it names ("equipped creature").</summary>
    static Selector SubjectOf(Effect effect)
    {
        if (TargetOf(effect) is { } target)
            return new Reference(target, "it");
        var named = NodeWalker.Nodes(effect).OfType<ObjectSelector>().Where(x => x.Quantifier is Quantifier.Attached).ToList();
        if (named is [var only])
            return only;
        // "Counter that spell if it has the same mana value as the revealed card": the spell.
        return effect is CounterSpell { Objects: ObjectSelector { Quantifier: Quantifier.Those } spell } ? spell : null;
    }

    static bool UnboundSubject(Condition condition) =>
        condition is ObjectIs { Object: Reference { Binding: null, Text: "it's" or "it" } } or IsKind { Object: Reference { Binding: null, Text: "it's" or "it" } };

    /// <summary>The trigger's subject or the other creature, as "the blocking creature" or "the attacking creature" names it.</summary>
    static Selector Combatant(CombatEncounterEvent encounter, Reference role)
    {
        // "Blocks": the subject is the blocker; "becomes blocked by": the attacker.
        var subject = (encounter.Encounter == "Blocks") == (role.Text == "the blocking creature");
        if (subject)
            return encounter.Subject switch { ObjectSelector { Binding: { } named } => role with { Binding = named }, Self or null => new Self(), _ => role };
        return encounter.Other is ObjectSelector { Binding: { } other } ? role with { Binding = other } : new Reference(null, "that creature");
    }

    static bool SizedByOwnCounters(Ability ability) =>
        ability is StaticAbility { Effect: SetStats { Objects: Self, Amount: CountOf { Of: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Counter) }], With: { } with } } } } }
        && with.Any(x => x is Related { Relation: Relation.On, To: Self });

    /// <summary>The token with its size counted from the counters on what made it, where it was from those on itself.</summary>
    public static TokenSpec SizedByItsMaker(TokenSpec spec) => spec with
    {
        Abilities = spec.Abilities?.Select(x => SizedByOwnCounters(x) ? (Ability)Rewrite(x, part => part is Related { Relation: Relation.On, To: Self } on ? on with { To = new Creator() } : part) : x).ToList(),
    };

    static IrNode Fix(IrNode node) =>
        node switch
        {
            Related { Relation: Relation.Among, To: Self } among => among with { To = _thoseCards },
            // "You may have target creature block it this turn if able": "it" is this creature, not the blocker.
            MustBlock { Blockers: ObjectSelector { Binding: { } blockers }, Attacker: Reference { Binding: var it } } must when it == blockers => must with { Attacker = new Self() },
            Sequence sequence when Repaired(sequence.Steps) is { } steps => steps is [var only] ? only : new Sequence(steps),
            // A duration or condition said before steps that no sequence took up (see Lowerer.Coerce).
            LeadIn => new OpaqueEffect("until or if", nameof(LeadIn)),
            // "It has "this token's power and toughness are each equal to the number of fade counters on {this}"": a new
            // token has no such counters; the card's name in its ability is the permanent that made it.
            TokenSpec { Abilities: { } granted } spec when granted.Any(SizedByOwnCounters) => SizedByItsMaker(spec),
            // "Whenever a creature becomes blocked by a creature with lesser power, destroy the blocking creature": the
            // one of the trigger's two creatures that has that part in the block.
            TriggeredAbility { Trigger: CombatEncounterEvent { Encounter: "Blocks" or "BecomesBlockedBy" } encounter, Effect: { } combat } triggered =>
                triggered with { Effect = (Effect)Rewrite(combat, x => x is Reference { Binding: null, Text: "the attacking creature" or "the blocking creature" } role ? Combatant(encounter, role) : x) },
            // "Destroy target creature if its toughness is 2 or less": "its" is the target the effect names.
            Conditional { If: { } condition, Then: { } then } conditional when TargetOf(then) is { } target && Unbound(condition) =>
                conditional with { If = (Condition)Rewrite(condition, x => x is CharacteristicOf { Of: Reference { Binding: null, Text: "its" or "it" or "it's" } it } of ? of with { Of = it with { Binding = target } } : x) },
            // "As long as this creature is on the battlefield, it's a land in addition to its other types" (Awakened Skyclave): this creature.
            StaticAbility { Effect: BecomesAspect { Objects: Reference { Binding: null, Text: "it" } } becomes, While: SelfOnBattlefield } standing =>
                standing with { Effect = becomes with { Objects = new Self() } },
            _ => node,
        };

    /// <summary>Keyword abilities with a number that a token can be made with ("crew 2", "toxic 1"), never something done.</summary>
    static readonly HashSet<string> _tokenKeywords = ["Crew", "Toxic", "Annihilator", "Afflict", "Bushido", "Rampage", "Absorb", "Fading", "Vanishing", "Modular", "Renown", "Bloodthirst", "Backup", "Dethrone", "Frenzy"];

    static List<Effect> Repaired(IReadOnlyList<Effect> steps)
    {
        List<Effect> repaired = null;
        var local = steps.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        var found = false;
        var made = false;
        var exiled = false;
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            // "Create a 3/3 … vehicle artifact token with flying and crew 2": the keyword after "and" is the token's, though it
            // read as something done next.
            if (i > 0 && step is KeywordAction { Objects: null, Actions: { Count: > 0 } had } && had.All(x => _tokenKeywords.Contains(x.Keyword))
                && (repaired?[i - 1] ?? steps[i - 1]) is CreateTokens { Token: TokenSpec spec } creates)
            {
                repaired ??= [.. steps];
                repaired[i - 1] = creates with { Token = spec with { Keywords = [.. spec.Keywords ?? [], .. had] } };
                repaired[i] = null;
                continue;
            }
            // "Except it's an enchantment and loses all other card types": the type-setting copy exception
            // already replaces the types. The second clause isn't a separate change to the original.
            if (i > 0 && step is OpaqueEffect { Glyph: "LosesOtherCharacteristics", Text: "loses all other card types" })
            {
                var copyStep = repaired?[i - 1] ?? steps[i - 1];
                var exceptions = copyStep is CreateTokens { Token: TokenCopy token } ? token.Exceptions : EntersAsCopy(copyStep)?.Exceptions;
                if (exceptions is [Animate { Types.Count: > 0, InAddition: false, Still: null }])
                {
                    repaired ??= [.. steps];
                    repaired[i] = null;
                    continue;
                }
            }
            // "Enter as a copy of a creature you control, except it's a dragon in addition to its other types and it has flying"
            // (Deceptive Frostkite): with no comma before "and", the last exception read as a step of its own, on the creature copied.
            if (i > 0 && step is Pump { Objects: Reference { Text: "it" } } or Animate { Objects: Reference { Text: "it" } } or BecomesAspect { Objects: Reference { Text: "it" } }
                && (repaired?[i - 1] ?? steps[i - 1]) is var entering && EntersAsCopy(entering) is { Exceptions.Count: > 0 } copy)
            {
                var exception = (Effect)step.GetType().GetMethod("<Clone>$")!.Invoke(step, null);
                exception.GetType().GetProperty("Objects")!.SetValue(exception, new Reference(null, "it"));
                var extended = copy with { Exceptions = [.. copy.Exceptions, exception] };
                repaired ??= [.. steps];
                repaired[i - 1] = entering is Optional optional ? optional with { Effect = extended } : extended;
                repaired[i] = null;
                continue;
            }
            // "Irma becomes a copy of up to one other target creature you control, except her name is {this} and she has this
            // ability", "volrath becomes a copy of target creature with a counter on it, except it's 7/5 and it has this ability":
            // the last exception read as an empty pump and the ability on its own; the copy keeps the ability that made it.
            if (i > 0 && i + 1 < steps.Count && step is Pump { Power: null, Toughness: null, Keywords: null or { Count: 0 }, BaseStats: null, ChoiceOf: null }
                && steps[i + 1] is OpaqueEffect { Glyph: "SelfAbility" }
                && (repaired?[i - 1] ?? steps[i - 1]) is var becoming && (becoming as BecomeCopy ?? (becoming as Optional)?.Effect as BecomeCopy) is { } becomes)
            {
                var keeping = becomes with { Exceptions = [.. becomes.Exceptions ?? [], new GrantAbility(new Reference(null, "it"), new SameAbility())] };
                repaired ??= [.. steps];
                repaired[i - 1] = becoming is Optional mayBecome ? mayBecome with { Effect = keeping } : keeping;
                repaired[i] = null;
                repaired[i + 1] = null;
                i++;
                continue;
            }
            // "Exile target instant or sorcery card from an opponent's graveyard. You may cast that card this turn": "that card" is what was exiled, not this.
            if (exiled)
                // "Whenever another goblin you control dies, exile the top card of your library. You may play it …": likewise an
                // "it" tied to what the trigger is about (The Great Goblin would have let the dead goblin be played), in the step
                // right after the exile (with a step between, "those" could be what that step acted on).
                step = (Effect)Rewrite(step, node => node is PlayCard { Card: Self or Reference { Text: "it" or "that card" } } play
                    && (play.Card is Self || steps[i - 1] is Exile && play.Card is Reference { Binding: var bound } && (bound is null || !local.Contains(bound))) ? play with { Card = _thoseCards } : node);
            // "Manifest dread, then attach this equipment to that creature", "create a 1/1 token, then attach this to it".
            if (made)
                step = (Effect)Rewrite(step, node => node is Reference { Text: "it" or "that creature" or "that token" } that && that.Binding is null ? _thoseMade : node);
            // "Search your library for a card named …, reveal it, and put it into your hand": what was found, revealed, then moved.
            var previous = i > 0 ? repaired?[i - 1] ?? steps[i - 1] : null;
            if (previous is not null && step is Reveal { What: Self } shown && FindsOtherCards(previous))
                step = shown with { What = _thoseCards };
            // "… reveal it, then shuffle and put the card on top": a shuffle between doesn't change what "it" is.
            if (previous is not null && step is ChangeZone { Objects: Self } move && (FindsOtherCards(previous) || found && previous is Shuffle))
                step = move with { Objects = _thoseCards };
            // "Whenever {this} deals combat damage to a player, look at the top card of that player's library, then exile it face
            // down" (Klaw): the card looked at, not this creature.
            if (previous is not null && step is Exile { Objects: Self } exiling && FindsOtherCards(previous))
                step = exiling with { Objects = _thoseCards };
            // "Untap and goad that creature" (Besmirch), "tap and goad ...": the untap says no object of its own; it's the next step's.
            if (step is KeywordAction { Actions: [{ Keyword: "Untap" or "Tap" } bare], Objects: null } && i + 1 < steps.Count
                && steps[i + 1].GetType().GetProperty("Objects")?.GetValue(steps[i + 1]) is Selector { } shared and not Self)
                step = bare.Keyword == "Untap" ? new Untap(shared) : new Tap(shared);
            // "Tap that creature and it doesn't untap …", "destroy that creature. it can't be regenerated": "it" is what was just tapped or destroyed.
            if (i > 0 && step is DoesntUntap { Objects: Self } held && steps[i - 1] is Tap { Objects: not (Self or null) } tapped)
                step = held with { Objects = tapped.Objects };
            if (i > 0 && step is CantBeRegenerated { Objects: Self } doomed && steps[i - 1] is Destroy { Objects: not (Self or null) } destroyed)
                step = doomed with { Objects = destroyed.Objects };
            // "An opponent chooses a permanent you control other than this creature and exiles it", "choose target permanent card in your graveyard … return it to your hand": "it" is what was chosen.
            if (i > 0 && steps[i - 1] is ChooseEffect { From: [ObjectSelector { Binding: { } chosen }] } && WithObjects(step, new Reference(chosen, "it")) is { } acting)
                step = acting;
            // (The choice with nothing bound, Salvager of Ruin's "choose target permanent card in your graveyard that was put there
            // from the battlefield this turn. Return it to your hand": what was chosen, not the creature sacrificed for it.)
            else if (i > 0 && steps[i - 1] is ChooseEffect { From: [ObjectSelector { Binding: null, Quantifier: Quantifier.Target }] } && WithObjects(step, _thoseMade) is { } actingOnChosen)
                step = actingOnChosen;
            // "When this creature dies, turn the exiled card face up. If it's a creature card, put it onto the battlefield" (Summoner's
            // Egg): "it" is the card turned face up.
            if (i > 0 && steps[i - 1] is TurnFace { Objects: ObjectSelector turned } && step is Conditional { If: IsKind { Object: Self } kind, Then: { } faceUpThen } faceUp)
                step = faceUp with { If = kind with { Object = turned }, Then = WithObjects(faceUpThen, turned) ?? faceUpThen };
            // "Reveal the top card of your library and put that card into your hand. You gain life equal to its mana value" (Augury
            // Adept): the mana value of the card found, not of this creature.
            if (found && step is GainLife or LoseLife or DealDamage or Draw or Mill)
                step = (Effect)Rewrite(step, node => node is CharacteristicOf { Of: Self, Characteristic: "ManaValue" } of ? of with { Of = _thoseCards } : node);
            // "Choose up to two other target creatures you control. For each {w}{w} spent to cast this creature, put a +1/+1 counter on each of them."
            if (i > 0 && steps[i - 1] is ChooseEffect { From: [ObjectSelector { Binding: { } several }] } && step is ForEachOf { Effect: { } repeated } each
                && WithObjects(repeated, new Reference(several, "them")) is { } onEach)
                step = each with { Effect = onEach };
            // "Cloak the top card of your library, then attach this equipment to it": what was just put onto the battlefield.
            if (i > 0 && steps[i - 1] is KeywordAction { Actions: [{ Keyword: "Cloak" or "Manifest" }] } && step is Attach { Attachment: Self, To: Self } worn)
                step = worn with { To = new ObjectSelector(Quantifier.Those, new ObjectFilter()) };
            // "Choose a player. That player adds {g}{g}{g}": the mana is theirs.
            if (i > 0 && steps[i - 1] is ChooseEffect { Kinds: ["Player"] } && step is AddMana theirs)
                step = new PlayerDoes(new PlayerSelector(PlayerKind.ThatPlayer), theirs);
            // "Choose up to one target creature. If it's suspected, exile it. Otherwise, suspect it": each "it" is the one chosen.
            if (i > 0 && steps[i - 1] is ChooseEffect { From: [ObjectSelector { Binding: { } picked }] } && step is Conditional { If: ObjectIs { Object: Reference about }, Then: { } then } judged
                && about.Binding == picked && WithObjects(then, new Reference(picked, "it")) is { } done)
                step = judged with { Then = done };
            if (i > 1 && steps[i - 2] is ChooseEffect { From: [ObjectSelector { Binding: { } before }] } && steps[i - 1] is Conditional { If: ObjectIs { Object: Reference told } } && told.Binding == before
                && step is Otherwise { Effect: { } instead } && WithObjects(instead, new Reference(before, "it")) is { } otherwise)
                step = new Otherwise(otherwise);
            // "Create a 2/1 black skeleton creature token and suspect it": the token, not this.
            if (i > 0 && steps[i - 1] is CreateTokens && step is KeywordAction { Actions: [{ Keyword: "Suspect" }], Objects: Self } suspects)
                step = suspects with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Token), nameof(ObjectKind))])) };
            // "You draw cards equal to the sacrificed creature's power, then you gain life equal to its toughness": "its" is that creature.
            if (i > 0 && NodeWalker.Nodes(steps[i - 1]).OfType<CharacteristicOf>().Select(x => x.Of).OfType<ObjectSelector>().FirstOrDefault(x => x.Quantifier == Quantifier.Those) is { } measured)
                step = (Effect)Rewrite(step, node => node is CharacteristicOf { Of: Reference { Binding: null, Text: "its" or "it" } } of ? of with { Of = measured } : node);
            if (found)
                step = (Effect)Rewrite(step, node => node switch
                {
                    Reference { Text: "it" or "it's" } it when it.Binding is null || !local.Contains(it.Binding) => _thoseCards,
                    // "You lose life equal to its mana value" (not "its owner's hand", which is the card's own).
                    CharacteristicOf { Of: Reference { Text: "its" } its } of when its.Binding is null || !local.Contains(its.Binding) => of with { Of = _thoseCards },
                    _ => node,
                });
            if (!ReferenceEquals(step, steps[i]))
            {
                repaired ??= [.. steps];
                repaired[i] = step;
            }
            found |= FindsOtherCards(steps[i]);
            exiled |= (repaired?[i] ?? steps[i]) is Exile { Objects: not (Self or null) };
            made = steps[i] is CreateTokens || steps[i] is KeywordAction { Actions: [{ Keyword: "Manifest" or "ManifestDread" or "Amass" }, ..] } || made && steps[i] is not (Reveal or LookAt or SearchLibrary);
        }
        return repaired?.Where(x => x is not null).ToList();
    }

    /// <summary>The "enter as a copy" a step is, optional or not; null for any other step.</summary>
    static BecomeCopy EntersAsCopy(Effect step) =>
        step switch
        {
            BecomeCopy { Verb: "EntersAs" } copy => copy,
            Optional { Effect: BecomeCopy { Verb: "EntersAs" } copy } => copy,
            _ => null,
        };

    /// <summary>The binding of the one target an effect names; null when it names none or several.</summary>
    static string TargetOf(Effect effect)
    {
        var bindings = NodeWalker.Nodes(effect).OfType<ObjectSelector>().Where(x => x.Quantifier == Quantifier.Target).Select(x => x.Binding).Distinct().ToList();
        return bindings is [{ } only] ? only : null;
    }

    /// <summary>Whether the condition reads a characteristic of an unbound "its" ("if its toughness is 2 or less").</summary>
    static bool Unbound(Condition condition) =>
        NodeWalker.Nodes(condition).OfType<CharacteristicOf>().Any(x => x.Of is Reference { Binding: null, Text: "its" or "it" or "it's" });

    /// <summary><paramref name="step"/> acting on <paramref name="objects"/> where it acted on this object; null when it doesn't.</summary>
    static Effect WithObjects(Effect step, Selector objects)
    {
        var property = step.GetType().GetProperty("Objects");
        if (property is null || !property.CanWrite || property.PropertyType != typeof(Selector) || property.GetValue(step) is not Self)
            return null;
        var copy = (Effect)step.GetType().GetMethod("<Clone>$")!.Invoke(step, null);
        property.SetValue(copy, objects);
        return copy;
    }

    static bool FindsOtherCards(Effect step) =>
        step switch
        {
            Reveal { What: not (Self or null) } => true,
            LookAt { What: not (Self or null) } => true,
            SearchLibrary => true,
            // "You may search your library and/or graveyard for …, reveal it, and put it into your hand".
            Optional { Effect: SearchLibrary } => true,
            _ => false,
        };

    /// <summary>
    /// "Whenever a creature enters, this enchantment deals 2 damage to it", "{this} deals 4 damage to it instead": what
    /// a thing deals damage to with "it" isn't the thing dealing it (that is "itself"). The pronoun had been tied to the
    /// source named just before it; it is the line's one target where there is one, else whatever the ability is about.
    /// </summary>
    public static List<Ability> DamageToIt(List<Ability> abilities, string text)
    {
        if (text is null || !System.Text.RegularExpressions.Regex.IsMatch(text, @"\bdamage to it\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            return abilities;
        var targets = abilities.SelectMany(x => NodeWalker.Nodes(x)).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null }).Select(x => x.Binding).Distinct().ToList();
        var it = new Reference(targets.Count == 1 ? targets[0] : null, "it");
        return abilities.Select(x => (Ability)Rewrite(x, node =>
            node is DealDamage { Source: Self, Portions: { } portions } deals && portions.Any(p => p.To is Self)
                ? deals with { Portions = portions.Select(p => p.To is Self ? p with { To = it } : p).ToList() }
                : node)).ToList();
    }

    /// <summary>
    /// "Enchanted creature gets +2/+1, has haste, and attacks each combat if able", "has base power and toughness 0/2, has
    /// defender, and loses all other abilities": in a standing rule's list of things said of one subject, a later part
    /// that was left without the subject gets the first part's; and "loses all other abilities" goes before what the same
    /// sentence gives.
    /// </summary>
    public static List<Ability> SharedSubject(List<Ability> abilities, string text)
    {
        static Selector SubjectOf(Effect effect) =>
            effect switch
            {
                Pump pump => pump.Objects,
                BecomesAspect becomes => becomes.Objects,
                CantBeTargeted cant => cant.Objects,
                CombatRestriction restriction => restriction.Objects,
                _ => null,
            };
        static Effect WithSubject(Effect effect, ObjectSelector subject) =>
            effect switch
            {
                Pump { Objects: null } pump => pump with { Objects = subject },
                LoseAllAbilities { Objects: null } lose => lose with { Objects = subject },
                CantBeAttached { Objects: null } cant => cant with { Objects = subject },
                CantHaveKeywords { Objects: null } cant => cant with { Objects = subject },
                SetStats { Objects: null } set => set with { Objects = subject },
                // What an aura or an equipment says of combat is said of what it's on, not of itself.
                MustCombat { Objects: null or Self } must when subject is { Quantifier: Quantifier.Attached } => must with { Objects = subject },
                CombatRestriction { Objects: null or Self } restriction when subject is { Quantifier: Quantifier.Attached } => restriction with { Objects = subject },
                CanAsThough { Objects: null or Self } asThough when subject is { Quantifier: Quantifier.Attached } => asThough with { Objects = subject },
                CanBlock { Objects: null or Self } canBlock when subject is { Quantifier: Quantifier.Attached } => canBlock with { Objects = subject },
                _ => effect,
            };
        Effect Shared(Effect effect)
        {
            if (effect is not Sequence { Steps: [{ } first, _, ..] } sequence)
                return effect;
            var steps = SubjectOf(first) is ObjectSelector { Quantifier: not Quantifier.Target } subject ? sequence.Steps.Select(x => WithSubject(x, subject)).ToList() : sequence.Steps.ToList();
            if (text?.Contains("all other abilities", StringComparison.OrdinalIgnoreCase) == true && steps.Any(x => x is LoseAllAbilities))
                steps = [.. steps.Where(x => x is LoseAllAbilities), .. steps.Where(x => x is not LoseAllAbilities)];
            return steps.SequenceEqual(sequence.Steps) ? effect : sequence with { Steps = steps };
        }
        return abilities.Select(x => x switch
        {
            EffectLine line => line with { Effect = Shared(line.Effect) },
            StaticAbility { Effect: Effect stated } standing => standing with { Effect = Shared(stated) },
            FlavorAbility { Ability: EffectLine line } flavored => flavored with { Ability = line with { Effect = Shared(line.Effect) } },
            FlavorAbility { Ability: StaticAbility { Effect: Effect stated } standing } flavored => flavored with { Ability = standing with { Effect = Shared(stated) } },
            _ => x,
        }).ToList();
    }

    /// <summary>
    /// A legend named by the first part of its name, where that word is also a type ("chandra deals 2 damage to any
    /// target", "tyvar gains indestructible", "you may have sarkhan become a copy of it"): the card itself, not every
    /// permanent of the type; "him" or "her" after it likewise.
    /// </summary>
    /// <summary>
    /// "Him", "her" on a permanent card: the character the card is, not the nearest creature ("garruk deals 3 damage to target
    /// creature. that creature deals damage equal to its power to him" dealt it to the creature; Oko, the Trickster's "prevent
    /// all damage that would be dealt to him", Amy Rose's "attach up to one target equipment to her"). A spell's (Liliana's
    /// Defeat, "her controller") names what it targets.
    /// </summary>
    public static List<Ability> Pronouns(List<Ability> abilities) =>
        abilities.Select(ability => ability is SpellAbility ? ability
            : (Ability)Rewrite(ability, node => node is Reference { Text: "he" or "she" or "him" or "her" or "himself" or "herself" } ? new Self() : node)).ToList();

    public static List<Ability> NamedSelf(List<Ability> abilities, string cardName)
    {
        if (cardName is null || !cardName.Contains(','))
            return abilities;
        var names = cardName.Split(" // ").Where(x => x.Contains(',')).Select(x => x.Split(',')[0].Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Named(IrNode node) =>
            node is ObjectSelector { Quantifier: Quantifier.All, Count: null, Other: false, Filter: { Kinds: [{ } kind], Qualifiers: null or { Count: 0 }, Controller: null, With: null or { Count: 0 }, Zone: null } }
            && names.Contains(kind.Value);
        // "The beast enters tapped with six stun counters on him" (The Beast, Deathless Prince): with its article it reads as something named before.
        bool Called(IrNode node) => node is Reference { Binding: null, Text: { } said } && names.Contains(said);
        var named = abilities.SelectMany(x => NodeWalker.Nodes(x)).Where(x => Named(x) || Called(x)).ToList();
        if (named.Count == 0)
            return abilities;
        var bindings = named.OfType<ObjectSelector>().Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        return abilities.Select(x => (Ability)Rewrite(x, node => Named(node) || Called(node) || node is Reference { Binding: { } binding } && bindings.Contains(binding) ? new Self() : node)).ToList();
    }

    /// <summary>The tree with <paramref name="fix"/> applied bottom-up; nodes whose children didn't change are kept as they are.</summary>
    /// <summary>
    /// "You may play lands and cast spells from the top of your library. If you cast a spell this way, pay life equal
    /// to its mana value rather than pay its mana cost": the cost the permission before it is used for, where it had
    /// been an offer of its own with nothing to be offered on.
    /// </summary>
    /// <summary>
    /// "Enchanted creature has "{t}: create a token that's a copy of this creature, except it has haste. exile that token at
    /// the beginning of the next end step."": the sentences after the first, inside the quotes to the line's end, are more of
    /// the ability given, not lines of the card that gives it.
    /// </summary>
    public static List<Ability> GrantedTail(List<Ability> abilities, string text)
    {
        if (abilities.Count == 0 || !text.TrimEnd().EndsWith('"'))
            return abilities;
        // "… activate only during your turn.": the given ability's own limit, last in the quotes.
        var limits = abilities[^1] as ActivationLimits;
        var end = limits is null ? abilities.Count : abilities.Count - 1;
        var at = end - 1;
        // (As a spell gives it: "target Time Lord you control gains "when this creature dies, reveal …. Put that card …"",
        // Time Lord Regeneration, whose second sentence had been done as the spell resolved. And "surveil 1" last in the quotes.)
        static bool Gives(Ability ability) => NodeWalker.Nodes(ability).Skip(1).Any(x => x is ActivatedAbility or TriggeredAbility or LoyaltyAbility);
        while (at >= 0 && (abilities[at] is EffectLine or SpellAbility && !Gives(abilities[at]) || Acts(abilities[at]) is not null))
            at--;
        if (at < 0 || at == end - 1 && limits is null)
            return abilities;
        // The ability in quotes: the last one inside what comes before ("has "…"", "gets +1/+0 and has "…"", a token "with "…"").
        var host = abilities[at];
        var given = NodeWalker.Nodes(host).Where(x => !ReferenceEquals(x, host)).LastOrDefault(x => x is ActivatedAbility or TriggeredAbility or LoyaltyAbility);
        if (given is null || limits is not null && given is not ActivatedAbility)
            return abilities;
        var tail = abilities.Skip(at + 1).Take(end - at - 1).Select(x => x is EffectLine line ? line.Effect : x is SpellAbility spell ? spell.Effect : Acts(x)).ToList();
        // "This ability costs {x} less to activate": a rule of the ability, not a step of what it does.
        if (tail.Any(x => NodeWalker.Nodes(x).Any(n => n is CostModification)))
            return abilities;
        Effect Joined(Effect first) => tail.Count == 0 ? first : new Sequence([.. first is Sequence { Steps: var steps } ? steps : [first], .. tail]);
        Ability joined = given switch
        {
            ActivatedAbility activated => activated with { Effect = Joined(activated.Effect) },
            TriggeredAbility triggered => triggered with { Effect = Joined(triggered.Effect) },
            LoyaltyAbility loyalty => loyalty with { Effect = Joined(loyalty.Effect) },
            _ => null,
        };
        var placed = limits is null;
        var rewritten = Rewrite(host, node => node switch
        {
            _ when ReferenceEquals(node, given) => joined,
            GrantAbility grant when limits is not null && ReferenceEquals(grant.Ability, joined) && grant.Limits is null && (placed = true) => grant with { Limits = limits },
            TokenSpec token when limits is not null && token.Abilities is { } list && list.Any(x => ReferenceEquals(x, joined)) && (placed = true) =>
                token with { Abilities = list.SelectMany(x => ReferenceEquals(x, joined) ? new Ability[] { x, limits } : [x]).ToList() },
            _ => node,
        });
        if (!placed)
            return abilities;
        return [.. abilities.Take(at), (Ability)rewritten];
    }

    /// <summary>"Surveil 1" as something done, where it is a keyword that says to do something; else null.</summary>
    static Effect Acts(Ability ability) =>
        ability is KeywordLine { Keywords: { Count: > 0 } actions } && actions.All(x => CorpusLowering._keywordActions.Contains(x.Keyword)) ? new KeywordAction(actions) : null;

    /// <summary>
    /// "Equipped creature has "{t}, sacrifice {this}: {this} deals 2 damage to any target."": in what a permanent gives, "{this}"
    /// is the permanent giving it ("#granter", which the engine names as it gives the ability), and "this creature" the one
    /// that has it. The quotes are read against the abilities given in order; where a quote names both, the selves are matched
    /// to its words in order, and left as they are where the count doesn't agree.
    /// </summary>
    public static List<Ability> GranterSelf(List<Ability> abilities, string text)
    {
        var quotes = System.Text.RegularExpressions.Regex.Matches(text, "\"([^\"]*)\"").Select(x => x.Groups[1].Value).ToList();
        if (quotes.Count == 0 || !quotes.Any(x => x.Contains("{this}")))
            return abilities;
        // A permanent's standing grants: a static's, one under a flavor word or a label ("invoke duplicity — equipped creature …
        // has "…""), and a line left as an effect ("enchanted creature can't attack or block and has "…"").
        static bool Standing(Ability ability) => ability switch
        {
            StaticAbility or EffectLine => true,
            FlavorAbility { Ability: var inner } => Standing(inner),
            LabeledAbility { Ability: var inner } => Standing(inner),
            _ => false,
        };
        var grants = abilities.Where(Standing).SelectMany(x => NodeWalker.Nodes(x, n => n is not TokenSpec)).OfType<GrantAbility>().ToList();
        if (grants.Count != quotes.Count)
            return abilities;
        var fixedGrants = new Dictionary<GrantAbility, GrantAbility>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < grants.Count; i++)
        {
            var quote = quotes[i];
            if (!quote.Contains("{this}"))
                continue;
            var words = System.Text.RegularExpressions.Regex.Matches(quote, "\\{this\\}|\\bthis (creature|permanent|land|artifact|enchantment|equipment|aura)\\b")
                .Select(x => x.Value == "{this}").ToList();
            var selves = 0;
            Rewrite(grants[i].Ability, node => { if (node is Self) selves++; return node; });
            // "Sacrifice an artifact other than {this}. When you do, this creature deals damage equal to its power" (Dire Blunderbuss):
            // "its" is the creature's too. (Not where the quote names no creature: "unattach {this}: it deals 1 damage …. Return {this} to its
            // owner's hand", Razor Boomerang.)
            if (words.Count != selves && !words.All(x => x) && System.Text.RegularExpressions.Regex.Matches(quote, "\\{this\\}|\\bthis (creature|permanent|land|artifact|enchantment|equipment|aura)\\b|\\bits\\b") is var withIts && withIts.Count == selves)
                words = withIts.Select(x => x.Value == "{this}").ToList();
            // "Whenever this creature attacks, you may have it fight {this}" (Grothama, All-Devouring): and so "it".
            if (words.Count != selves && !words.All(x => x) && System.Text.RegularExpressions.Regex.Matches(quote, "\\{this\\}|\\bthis (creature|permanent|land|artifact|enchantment|equipment|aura)\\b|\\bits?\\b") is var withIt && withIt.Count == selves)
                words = withIt.Select(x => x.Value == "{this}").ToList();
            if (selves == 0)
                continue;
            List<bool> granter;
            if (words.Count == selves)
                granter = words;
            else if (words.All(x => x))
                granter = Enumerable.Repeat(true, selves).ToList();
            else
                continue;
            var at = 0;
            var given = (Ability)Rewrite(grants[i].Ability, node => node is Self && granter[at++] ? new Reference(Granter, "{this}") : node);
            if (!ReferenceEquals(given, grants[i].Ability))
                fixedGrants[grants[i]] = grants[i] with { Ability = given };
        }
        if (fixedGrants.Count == 0)
            return abilities;
        return abilities.Select(ability => Standing(ability)
            ? (Ability)Rewrite(ability, node => node is GrantAbility grant && fixedGrants.TryGetValue(grant, out var now) ? now : node)
            : ability).ToList();
    }

    /// <summary>
    /// "{this} is colorless." on an instant: what the card is, in every zone (a characteristic-defining ability), not a step of
    /// what the spell does.
    /// </summary>
    /// <summary>
    /// "At the beginning of each player's first main phase, that player adds {g}{g}", "whenever a player casts a creature spell, that
    /// player adds {g}": the mana is that player's, not the ability's controller's. (A permanent tapped for mana gives the mana its
    /// triggered mana abilities add to whoever tapped it as they resolve.)
    /// </summary>
    public static List<Ability> ThatPlayerAdds(List<Ability> abilities, string text)
    {
        // ("At the beginning of each postcombat main phase, the active player adds {c}{c}": whose phase it is.)
        var active = text is not null && text.Contains("the active player adds", StringComparison.OrdinalIgnoreCase);
        if (text is null || !active && !text.Contains("that player adds", StringComparison.OrdinalIgnoreCase))
            return abilities;
        static Effect Theirs(Effect effect) => effect switch
        {
            AddMana or ForEachOf { Effect: AddMana } => new PlayerDoes(new PlayerSelector(PlayerKind.ThatPlayer), effect),
            PlayerDoes { Player: Reference, Effect: AddMana adding } => new PlayerDoes(new PlayerSelector(PlayerKind.ThatPlayer), adding),
            ForEachOf { Effect: PlayerDoes { Player: Reference, Effect: AddMana adding } } times => new PlayerDoes(new PlayerSelector(PlayerKind.ThatPlayer), times with { Effect = adding }),
            Conditional { Then: { } then } conditional when Theirs(then) is var wrapped && !ReferenceEquals(wrapped, then) => conditional with { Then = wrapped },
            _ => effect,
        };
        return abilities.Select(ability => ability is TriggeredAbility { Trigger: var trigger } triggered
            && !(trigger is ObjectEvent { Events: var events } && events.Contains("IsTappedForMana"))
            && (!active || trigger is PhaseEvent)
            ? triggered with { Effect = Theirs(triggered.Effect) }
            : (Ability)Rewrite(ability, node => node is TriggeredAbility { Trigger: ObjectEvent { Events: var tapped } } within && tapped.Contains("IsTappedForMana")
                ? Rewrite(within, OfItsOwn)
                : node is Delayed { When: ObjectEvent { Events: var then } } later && then.Contains("IsTappedForMana") ? Rewrite(later, OfItsOwn) : node)).ToList();
        static IrNode OfItsOwn(IrNode node) => node is PlayerDoes { Player: Reference, Effect: AddMana adding } ? adding : node;
    }

    static readonly System.Text.RegularExpressions.Regex _orAToken = new(@"\bsacrifice another \w+ or an? (?<token>\w+) token\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>"Sacrifice another creature or a Blood token" (Anje, Maid of Dishonor): a token, which another Blood artifact isn't.</summary>
    public static List<Ability> OrAToken(List<Ability> abilities, string text)
    {
        if (text is null || _orAToken.Match(text) is not { Success: true } said)
            return abilities;
        return abilities.Select(ability => (Ability)Rewrite(ability, node => node is Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Any, Other: true, Filter: { Kinds: [var one, var token] } filter } objects } sacrifice
            && token.Value.Equals(said.Groups["token"].Value, StringComparison.OrdinalIgnoreCase)
            ? sacrifice with { Objects = new Union([objects with { Filter = filter with { Kinds = [one] }, Binding = null }, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Token), nameof(ObjectKind))], Qualifiers: [new Qualifier(token.Value, Vocabulary: "CreatureType")]))], Connective.Or) }
            : node)).ToList();
    }

    /// <summary>"Target player adds three mana of the chosen color for each artifact sacrificed this way" (Radiant Lotus): theirs, and a target, which makes it no mana ability.</summary>
    public static List<Ability> TargetPlayerAdds(List<Ability> abilities, string text)
    {
        if (text?.Contains("target player adds", StringComparison.OrdinalIgnoreCase) != true || abilities.SelectMany(NodeWalker.Nodes).Any(x => x is PlayerSelector { Kind: PlayerKind.TargetPlayer }))
            return abilities;
        return abilities.Select(ability => (Ability)Rewrite(ability, node => node is ForEachOf { Effect: AddMana } adds ? new PlayerDoes(new PlayerSelector(PlayerKind.TargetPlayer), adds) : node)).ToList();
    }

    /// <summary>
    /// "Mogis deals 2 damage to that player unless they sacrifice a creature", "target player discards two cards unless they discard
    /// an artifact card": the cost's "you" is whoever the effect is against, who pays to be spared it, not the ability's controller.
    /// "Each player sacrifices a permanent unless they discard a card": each player in turn, paying for themselves.
    /// </summary>
    public static List<Ability> UnlessTheyPay(List<Ability> abilities, string text)
    {
        if (text is null || !(text.Contains("unless they ", StringComparison.OrdinalIgnoreCase) || text.Contains("unless that player ", StringComparison.OrdinalIgnoreCase)
            || text.Contains("unless its controller ", StringComparison.OrdinalIgnoreCase) || text.Contains("unless that creature's controller ", StringComparison.OrdinalIgnoreCase)))
            return abilities;
        var theirsToSpare = text.Contains("unless that player ", StringComparison.OrdinalIgnoreCase) && text.Contains("for each opponent", StringComparison.OrdinalIgnoreCase);
        static Selector Against(Effect effect) => effect switch
        {
            Discard discard => discard.Player,
            Sacrifice sacrifice => sacrifice.Player,
            LoseLife lose => lose.Player,
            DealDamage { Portions: [{ To: PlayerSelector or Reference } portion] } => portion.To,
            _ => null,
        };
        static Effect Yours(Effect effect) => effect switch
        {
            Discard discard => discard with { Player = new PlayerSelector(PlayerKind.You) },
            Sacrifice sacrifice => sacrifice with { Player = new PlayerSelector(PlayerKind.You) },
            LoseLife lose => lose with { Player = new PlayerSelector(PlayerKind.You) },
            _ => null,
        };
        IrNode Fix(IrNode node)
        {
            if (node is not UnlessPaid { Payment: { Player: null, Cost: ActionCost { Action: var action } } payment } unless
                || action.GetType().GetProperty("Player")?.GetValue(action) is not PlayerSelector { Kind: PlayerKind.You }
                || Against(unless.Effect) is not { } against)
            {
                // "For each opponent, you create a 2/2 zombie token unless that player sacrifices a creature": the player of the
                // iteration, whatever the effect does for you.
                return theirsToSpare && node is ForEachOf { Count: CountOf { Of: ObjectSelector { Binding: { } iterated } }, Effect: UnlessPaid { Payment: { Player: null, Cost: ActionCost { Action: var made } } named } spared } forEach
                    && made.GetType().GetProperty("Player")?.GetValue(made) is PlayerSelector { Kind: PlayerKind.You }
                    ? forEach with { Effect = spared with { Payment = named with { Player = new Reference(iterated, "that player") } } } : node;
            }
            if (against is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } each)
                return Yours(unless.Effect) is { } theirs ? new PlayerDoes(each, unless with { Effect = theirs }) : node;
            if (against is PlayerSelector { Kind: PlayerKind.You })
                return node;
            var payer = against switch
            {
                PlayerSelector { Binding: { } bound } => new Reference(bound, "that player"),
                Reference { Binding: { } bound } => new Reference(bound, "that player"),
                PlayerSelector { Kind: PlayerKind.ThatPlayer } or Reference => against,
                _ => null,
            };
            return payer is null ? node : unless with { Payment = payment with { Player = payer } };
        }
        return abilities.Select(ability => (Ability)Rewrite(ability, Fix)).ToList();
    }

    public static List<Ability> WhatItIs(List<Ability> abilities) =>
        abilities.Select(ability => ability is SpellAbility { Effect: BecomesAspect { Objects: Self, Duration: null, Negated: false } says } ? new StaticAbility(says) : ability).ToList();

    /// <summary>What a given ability calls the permanent giving it (the engine's CardDefinition.GranterBinding).</summary>
    const string Granter = "#granter";

    public static List<Ability> PaidWithLife(List<Ability> abilities)
    {
        static bool Offer(Effect effect) =>
            effect is Conditional
            {
                If: Happened { Event: PlayerAction { Action: "Cast" }, Span: "ThisWay" },
                Then: AlternativeCostOffer { Alternative: { Cost: PayLife { Amount: CharacteristicOf { Characteristic: "ManaValue" } }, Replaces: "ItsManaCost" } },
                Else: null,
            };
        static bool Permits(IrNode node) => NodeWalker.Nodes(node).Any(n => n is MayPlayFrom { Using: null, Free: false } or PlayCard { ByPaying: null, Free: false });
        if (!abilities.Any(ability => NodeWalker.Nodes(ability).OfType<Effect>().Any(Offer)))
            return abilities;
        Cost life = new PayLife(new CharacteristicOf(new Reference(null, "its"), "ManaValue"));
        IrNode Paying(IrNode node) =>
            Rewrite(node, n => n switch
            {
                MayPlayFrom { Using: null, Free: false } permission => permission with { Using = life },
                PlayCard { ByPaying: null, Free: false } play => play with { ByPaying = life },
                _ => n,
            });
        // Said in the same ability: the steps before it.
        var result = abilities.Select(ability => (Ability)Rewrite(ability, n =>
            n is Sequence { Steps: { Count: > 1 } steps } && Offer(steps[^1]) && steps.Take(steps.Count - 1).Any(Permits)
                ? steps.Count == 2 ? Paying(steps[0]) : new Sequence(steps.Take(steps.Count - 1).Select(step => (Effect)Paying(step)).ToList())
                : n)).ToList();
        // Said in a sentence of its own: the ability before it.
        for (var i = 1; i < result.Count; i++)
            if (result[i] is SpellAbility { Effect: { } said } && Offer(said) || result[i] is EffectLine { Effect: { } stated } && Offer(stated))
                if (Permits(result[i - 1]))
                {
                    result[i - 1] = (Ability)Paying(result[i - 1]);
                    result.RemoveAt(i--);
                }
        return result;
    }

    static readonly HashSet<string> _abilityKeywords =
        ["Flying", "FirstStrike", "DoubleStrike", "Trample", "Vigilance", "Haste", "Lifelink", "Deathtouch", "Reach", "Menace", "Hexproof", "Indestructible", "Defender"];

    /// <summary>
    /// "It becomes a … with base power and toughness 8/8, flying, and first strike", "create …, a legendary 16/16 … token
    /// with flying, trample, and 'whenever … attacks, destroy target land'": abilities listed after the first lowered as
    /// keyword actions done and a delayed trigger, where they are keywords and an ability of what was named.
    /// </summary>
    public static List<Ability> KeywordsOfWhatWasNamed(List<Ability> abilities) =>
        abilities.Select(ability => (Ability)Rewrite(ability, n => n is Sequence { Steps: [Animate or CreateTokens { Token: TokenSpec }, KeywordAction, ..] } sequence ? Folded(sequence) : n)).ToList();

    static Effect Folded(Sequence sequence)
    {
        var steps = sequence.Steps.ToList();
        var at = 1;
        List<KeywordInstance> keywords = [];
        while (at < steps.Count && steps[at] is KeywordAction { Objects: null } had && had.Actions.All(x => _abilityKeywords.Contains(x.Keyword)))
        {
            keywords.AddRange(had.Actions);
            at++;
        }
        if (keywords.Count == 0)
            return sequence;
        List<Ability> granted = [];
        if (steps[0] is CreateTokens)
            while (at < steps.Count && steps[at] is Delayed { When: ObjectEvent { Subject: Self } when, Effect: var then })
            {
                granted.Add(new TriggeredAbility(when, then));
                at++;
            }
        var head = steps[0] switch
        {
            Animate animate => animate with { Keywords = [.. animate.Keywords ?? [], .. keywords] },
            CreateTokens { Token: TokenSpec spec } create => create with { Token = spec with { Keywords = [.. spec.Keywords ?? [], .. keywords], Abilities = granted.Count == 0 ? spec.Abilities : [.. spec.Abilities ?? [], .. granted] } },
            var other => other,
        };
        List<Effect> rest = [head, .. steps.Skip(at)];
        return rest.Count == 1 ? rest[0] : sequence with { Steps = rest };
    }

    /// <summary>
    /// "Choose any target. Draw three cards, then discard a card. {this} deals damage … to that permanent or player":
    /// the choice is a target like any other, and "that permanent or player" is it.
    /// </summary>
    public static List<Ability> ChosenAnyTarget(List<Ability> abilities)
    {
        if (!abilities.Any(ability => NodeWalker.Nodes(ability).Any(n => n is ChooseEffect { Kinds: ["AnyTarget"], From: null or { Count: 0 } })))
            return abilities;
        const string binding = "#any";
        var target = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Any), nameof(ObjectKind))]), Binding: binding);
        return abilities.Select(ability => (Ability)Rewrite(ability, n => n switch
        {
            ChooseEffect { Kinds: ["AnyTarget"], From: null or { Count: 0 } } choose => choose with { Kinds = null, From = [target] },
            Reference { Binding: null, Text: "that permanent or player" } named => named with { Binding = binding },
            _ => n,
        })).ToList();
    }

    static bool IsSelfToSelf(IrNode node) => node is Attach { Attachment: Self, To: Self };

    static bool Has(IrNode node, Func<IrNode, bool> found)
    {
        var any = false;
        Rewrite(node, x => { any |= found(x); return x; });
        return any;
    }

    /// <summary>
    /// "Create a 1/1 white soldier creature token, then attach this equipment to it", "put a creature card from your hand onto
    /// the battlefield and attach this equipment to it": "it" is what the step before made, which the lowering had as this
    /// permanent itself. "Return target equipment card from your graveyard to the battlefield. If you do, you may attach it to
    /// this creature", "search … for an aura card and put it onto the battlefield attached to this creature": the card the
    /// step before moved is what's attached, to this.
    /// </summary>
    static IrNode AttachAfterMaking(IrNode node)
    {
        if (node is not Sequence { Steps: var steps } sequence || !steps.Any(x => Has(x, IsSelfToSelf)))
            return node;
        Effect maker = null;
        var fixedSteps = new List<Effect>();
        foreach (var step in steps)
        {
            if (maker is not null && Has(step, IsSelfToSelf))
            {
                var attachable = Has(maker, x => x is Qualifier { Quality: "Aura" or "Equipment" or "Rune", Negated: false } or Term { Value: "Aura" or "Equipment" or "Rune" });
                fixedSteps.Add((Effect)ReplaceAttaches(step, () => attachable ? new Attach(_thoseMade, new Self()) : new Attach(new Self(), _thoseMade)));
            }
            else
                fixedSteps.Add(step);
            if (Has(step, x => x is CreateTokens or ChangeZone { To.Zone: "Battlefield" }))
                maker = step;
        }
        return sequence with { Steps = fixedSteps };
    }

    /// <summary>"Whenever a legendary creature you control enters, you may attach this equipment to it": what the trigger is about.</summary>
    static IrNode AttachToIt(IrNode node) => ReplaceAttaches(node, () => new Attach(new Self(), new Reference(null, "it")));

    /// <summary>
    /// The attaches of this to itself in <paramref name="node"/> made by <paramref name="make"/>; not one a zone change comes in
    /// with ("put it onto the battlefield attached to this creature": this is where it goes, already right).
    /// </summary>
    static IrNode ReplaceAttaches(IrNode node, Func<Attach> make)
    {
        var made = new HashSet<IrNode>(ReferenceEqualityComparer.Instance);
        return Rewrite(node, x => x switch
        {
            Attach when IsSelfToSelf(x) => Track(make()),
            ChangeZone { With: { } with } moved when with.Any(made.Contains) => moved with { With = with.Select(w => made.Contains(w) ? new Attach(new Self(), new Self()) : w).ToList() },
            _ => x,
        });
        IrNode Track(IrNode made_) { made.Add(made_); return made_; }
    }

    /// <summary>
    /// "Aura and Equipment spells", "other Ninja and Rogue creatures", "all Mount and Vehicle cards": subtypes listed with "and" or "or"
    /// are either of them, not both (as "Goblin Wizard" is) — the filter's two qualifiers become a choice between them.
    /// </summary>
    public static List<Ability> EitherSubtype(List<Ability> abilities, string text)
    {
        if (text is null || !(text.Contains(" and ", StringComparison.OrdinalIgnoreCase) || text.Contains(" or ", StringComparison.OrdinalIgnoreCase)))
            return abilities;
        var lowered = text.ToLowerInvariant();
        static bool Subtype(Qualifier q) => !q.Negated && q.Vocabulary is "CreatureType" or "ArtifactType" or "EnchantmentType" or "PermanentSubtype" or "LandType" or "Keyword";
        bool Listed(string a, string b) =>
            System.Text.RegularExpressions.Regex.IsMatch(lowered, $@"\b{System.Text.RegularExpressions.Regex.Escape(a.ToLowerInvariant())}s?,? (and|or|and/or) {System.Text.RegularExpressions.Regex.Escape(b.ToLowerInvariant())}");
        IrNode Fix(IrNode node)
        {
            if (node is not ObjectFilter { Qualifiers: { Count: >= 2 } qualifiers } filter)
                return node;
            var subtypes = qualifiers.Where(Subtype).ToList();
            if (subtypes.Count != 2 || !(Listed(subtypes[0].Quality, subtypes[1].Quality) || Listed(subtypes[1].Quality, subtypes[0].Quality)))
                return node;
            return filter with
            {
                Qualifiers = qualifiers.Where(x => !subtypes.Contains(x)).ToList(),
                With = [.. filter.With ?? [], new QualifierChoice(subtypes, Connective.Or)],
            };
        }
        return abilities.Select(x => (Ability)Rewrite(x, Fix)).ToList();
    }

    /// <summary>
    /// "{3}, {T}: Exile the top card of your library. Until the beginning of your next upkeep, you may play that card.": the second
    /// sentence is how long the permission lasts, not a trigger at that upkeep — folded into the ability as a lasting permission.
    /// </summary>
    public static List<Ability> UntilNextPhasePlay(List<Ability> abilities, string text)
    {
        if (text is null || !text.Contains("until the beginning of your next ", StringComparison.OrdinalIgnoreCase)
            || !text.Contains(", you may play ", StringComparison.OrdinalIgnoreCase))
            return abilities;
        var result = new List<Ability>();
        for (var i = 0; i < abilities.Count; i++)
        {
            if (abilities[i] is ActivatedAbility activated && i + 1 < abilities.Count
                && abilities[i + 1] is TriggeredAbility { Trigger: PhaseEvent { At: { Next: true } at }, Effect: Optional { Effect: PlayCard } play })
            {
                var lasting = new Lasting(play, new UntilPhase(at with { Part = null }));
                result.Add(activated with { Effect = new Sequence([activated.Effect, lasting]) });
                i++;
                continue;
            }
            result.Add(abilities[i]);
        }
        return result;
    }

    /// <summary>
    /// "Put a +1/+1 counter on target creature you control. If that creature is a Human, put two +1/+1 counters on it instead": the
    /// "it" took the condition's noun ("human") for its antecedent and a binding nothing declares, so it named nothing. Under a
    /// condition about a bound object, an object pronoun bound to nothing is that object.
    /// </summary>
    public static List<Ability> ConditionSubject(List<Ability> abilities)
    {
        var declared = abilities.SelectMany(x => NodeWalker.Nodes(x)).Where(x => x is not Reference).Select(BindingOf).Where(x => x is not null).ToHashSet();
        if (declared.Count == 0)
            return abilities;
        static string BindingOf(IrNode node) => node.GetType().GetProperty("Binding")?.GetValue(node) as string;
        static string SubjectOf(Condition condition) => condition switch
        {
            IsKind { Object: Reference { Binding: { } kindOf } } => kindOf,
            ObjectIs { Object: Reference { Binding: { } isOf } } => isOf,
            _ => null,
        };
        static bool Pronoun(string text) => text is "it" or "its" or "it's" || text?.StartsWith("that ", StringComparison.Ordinal) == true && text is not ("that player" or "that opponent" or "that player's");
        IrNode Fix(IrNode node) =>
            node is Conditional conditional && SubjectOf(conditional.If) is { } subject && declared.Contains(subject)
                ? conditional with
                {
                    Then = (Effect)Rewrite(conditional.Then, x => x is Reference { Binding: { } loose } dangling && !declared.Contains(loose) && Pronoun(dangling.Text)
                        ? dangling with { Binding = subject } : x),
                }
                : node;
        return abilities.Select(x => (Ability)Rewrite(x, Fix)).ToList();
    }

    /// <summary>
    /// "Choose target creature you control and target creature you don't control. The creature you control gets +2/+1 … if it's a
    /// Knight": a reference that says whose creature it is, bound to a declared target of the other controller, rebinds to the one
    /// declared selector whose controller it names. Then "if it's a Knight" under an effect on that reference is about the same creature.
    /// </summary>
    public static List<Ability> ControlledReference(List<Ability> abilities)
    {
        var selectors = abilities.SelectMany(x => NodeWalker.Nodes(x)).OfType<ObjectSelector>().Where(x => x.Binding is not null)
            .GroupBy(x => x.Binding).ToDictionary(x => x.Key, x => x.First());
        if (selectors.Count < 2)
            return abilities;
        static bool? Yours(ObjectSelector selector) => selector.Filter?.Controller switch
        {
            { Player: PlayerSelector { Kind: PlayerKind.You }, Relation: "Control", Negated: var negated } => !negated,
            { Player: PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents or PlayerKind.TargetOpponent }, Relation: "Control", Negated: false } => false,
            _ => null,
        };
        static bool? Says(string text) => text switch
        {
            null => null,
            _ when !text.StartsWith("the ", StringComparison.Ordinal) => null,
            _ when text.EndsWith(" you don't control", StringComparison.Ordinal) || text.EndsWith(" you do not control", StringComparison.Ordinal)
                || text.EndsWith(" an opponent controls", StringComparison.Ordinal) || text.EndsWith(" your opponent controls", StringComparison.Ordinal) => false,
            _ when text.EndsWith(" you control", StringComparison.Ordinal) => true,
            _ => null,
        };
        string Rebound(Reference reference) =>
            reference is { Binding: { } bound } && Says(reference.Text) is { } yours && selectors.TryGetValue(bound, out var declared) && Yours(declared) == !yours
            && selectors.Where(x => Yours(x.Value) == yours).Select(x => x.Key).ToList() is [var only]
                ? only
                : null;
        // Within one conditional, "it" bound where the rebound reference was bound means the same creature: "if the creature you control
        // entered this turn, put a +1/+1 counter on it"; "the creature you control gets +2/+1 … if it's a Knight".
        static bool Pronoun(string text) => text is "it" or "its" or "it's";
        IrNode Sentence(IrNode node)
        {
            if (node is not Conditional conditional)
                return node;
            var moved = NodeWalker.Nodes(conditional).OfType<Reference>().Where(x => !Pronoun(x.Text) && Rebound(x) is not null)
                .GroupBy(x => x.Binding).Select(x => (From: x.Key, To: Rebound(x.First()))).ToList();
            if (moved is not [var only])
                return node;
            return Rewrite(conditional, x => x is Reference { Binding: var at } reference && at == only.From && (Pronoun(reference.Text) || Rebound(reference) is not null)
                ? reference with { Binding = only.To } : x);
        }
        IrNode Rebind(IrNode node) => node is Reference reference && Rebound(reference) is { } to ? reference with { Binding = to } : node;
        return abilities.Select(x => (Ability)Rewrite(Rewrite(x, Sentence), Rebind)).ToList();
    }

    public static IrNode Rewrite(IrNode node, Func<IrNode, IrNode> fix)
    {
        if (node is null)
            return null;
        IrNode copy = null;
        foreach (var property in NodeWalker.PropertiesOf(node.GetType()))
        {
            if (!property.CanWrite)
                continue;
            var value = property.GetValue(node);
            object replaced = value switch
            {
                IrNode child => Rewrite(child, fix) is var rewritten && !ReferenceEquals(rewritten, child) ? rewritten : null,
                IEnumerable list and not string when property.PropertyType.IsGenericType && typeof(IrNode).IsAssignableFrom(property.PropertyType.GetGenericArguments()[0]) => RewriteList(list, property.PropertyType, fix),
                _ => null,
            };
            if (replaced is null)
                continue;
            copy ??= (IrNode)node.GetType().GetMethod("<Clone>$")!.Invoke(node, null);
            property.SetValue(copy, replaced);
        }
        return fix(copy ?? node);
    }

    /// <summary>A list of nodes rewritten, as the type the property holds (a <c>List</c>, or an <c>ImmutableList</c> such as
    /// the engine's <c>ModalEffect.Modes</c>: Cabaretti Confluence's token-copy mode), or null when nothing changed.</summary>
    static object RewriteList(IEnumerable list, Type listType, Func<IrNode, IrNode> fix)
    {
        var element = listType.GetGenericArguments()[0];
        var items = list.Cast<object>().ToList();
        var rewritten = items.Select(x => x is IrNode child ? Rewrite(child, fix) : x).ToList();
        if (rewritten.Zip(items).All(x => ReferenceEquals(x.First, x.Second)))
            return null;
        var typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element))!;
        foreach (var item in rewritten)
            typed.Add(item);
        if (listType.IsAssignableFrom(typed.GetType()))
            return typed;
        return typeof(System.Collections.Immutable.ImmutableList).GetMethods()
            .Single(x => x.Name == nameof(System.Collections.Immutable.ImmutableList.CreateRange) && x.GetParameters().Length == 1)
            .MakeGenericMethod(element).Invoke(null, [typed]);
    }
}

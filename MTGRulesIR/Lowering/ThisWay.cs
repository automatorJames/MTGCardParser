using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// A sentence of its own about what the sentence before it permits or gives: "a spell cast this way costs {2} more to cast" (Elite
/// Spellbinder), "mana of any type can be spent to cast spells this way" (Black Cat), "you may spend mana as though it were mana of any
/// color to activate those abilities" (Drana and Linvala).
/// </summary>
public static class ThisWay
{
    static readonly Regex _anyType = new(@"^mana of any type can be spent to cast (?:a spell|spells) this way$");

    public static List<Ability> Restore(List<Ability> abilities)
    {
        abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            // "That creature's controller may play that card and they may spend mana as though …" (Curse of Hospitality): the same player.
            Sequence { Steps: [Optional { Effect: PlayCard { Player: { } player } } plays, Optional { Effect: SpendManaAsThough { Player: Reference { Binding: null, Text: "they" } } spend } spends] } =>
                new Sequence([plays, spends with { Effect = spend with { Player = player }, Chooser = player }]),
            Sequence sequence => WhileFaceDown(ExiledBefore(sequence, ability), ability),
            StaticAbility { Effect: Sequence said } standing => standing with { Effect = OfThoseNamed(said) },
            // "If you cast a spell this way, you may spend mana as though it were mana of any type to cast it": a permission there from
            // the start, and not something asked once as the ability resolves, when nothing has been cast yet.
            Conditional { If: Happened { Span: "ThisWay", Event: PlayerAction { Action: "Cast" } }, Then: Optional { Effect: SpendManaAsThough } spend, Else: null } => spend,
            // "By paying an amount of {e} equal to its mana value": a cost of the spell, which is what "its" is there, however the card was named.
            PlayCard { Extra: PayEnergy { Amount: CharacteristicOf { Characteristic: "ManaValue", Of: not Self } value } } played when value.Of.Equals(played.Card) || value.Of is ObjectSelector { Quantifier: Quantifier.Those } =>
                played with { Extra = new PayEnergy(value with { Of = new Self() }) },
            _ => node,
        })).ToList();
        // "You may play lands and cast spells from among cards exiled with this creature. If you cast a spell this way, you may spend mana as
        // though it were mana of any color to cast it": on a permanent, "it" is any of those cards (Intellect Devourer).
        for (var i = 1; i < abilities.Count; i++)
            if (Unlabeled(abilities[i - 1]) is EffectLine { Effect: Optional { Effect: MayPlayFrom { Among: { } among } } }
                && abilities[i] is EffectLine { Effect: Optional { Effect: SpendManaAsThough { For: [{ What: ObjectSelector { Quantifier: Quantifier.Those } or Reference } played] } spend } allowed })
                abilities[i] = new EffectLine(allowed with { Effect = spend with { For = [played with { What = among }] } });
        // "Turn target creature face down. It's a 2/2 cyberman artifact creature", a spell's two sentences (Cyber Conversion).
        for (var i = 1; i < abilities.Count; i++)
            if (abilities[i - 1] is SpellAbility { Effect: TurnFace turn } && abilities[i] is SpellAbility { Effect: Animate shown } after)
                abilities[i] = after with { Effect = WhileFaceDown(new Sequence([turn, shown]), after).Steps[1] };
        for (var i = 1; i < abilities.Count; i++)
        {
            Ability joined = abilities[i] switch
            {
                StaticAbility { While: null, Effect: CostModification { Spells: OpaqueSelector { Glyph: "SpellCastThisWay" } cast, Change: "More", Action: "Cast", PerEach: null, Condition: null, Amount: { } more } }
                    when !cast.Text.Contains(" by ") => Permission(abilities[i - 1], (play, steps) => Costing(play, more, steps)),
                OpaqueAbility { Glyph: "SpendAnyManaRule", Text: { } said } when _anyType.IsMatch(said) =>
                    Permission(abilities[i - 1], (play, steps) => steps[^1] is Optional { Effect: PlayCard { Duration: While { Condition: Did { Effect: Remains { State: "Exiled" } } } } }
                        ? [.. steps, new SpendManaAsThough(play.Player, AsThough: "Type", For: [new Playable("Cast", play.Card)])] : null),
                _ => null,
            };
            if (joined is null)
                continue;
            abilities = [.. abilities[..(i - 1)], joined, .. abilities[(i + 1)..]];
            i--;
        }
        return ThoseAbilities(abilities);
    }

    /// <summary>
    /// "Exile two of them face down, then put the rest on the bottom of their library. You may play the exiled cards": those of the exiling
    /// step, where another step came between and "those" would be what that one moved (Black Cat).
    /// </summary>
    static Sequence ExiledBefore(Sequence sequence, Ability ability)
    {
        var steps = sequence.Steps.ToList();
        var at = steps.FindIndex(x => x is Optional { Effect: PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those, Filter.With: [Related { Relation: Relation.ExiledWith, To: Self }] } } });
        var from = steps.FindIndex(x => x is Exile { Objects: ObjectSelector { Binding: null, Quantifier: Quantifier.Count or Quantifier.Any } });
        if (at < 0 || from < 0 || from >= at - 1)
            return sequence;
        var used = NodeWalker.Nodes(ability).Select(x => x switch { ObjectSelector selector => selector.Binding, PlayerSelector player => player.Binding, _ => null }).ToHashSet();
        var name = Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !used.Contains(x));
        var exile = (Exile)steps[from];
        steps[from] = exile with { Objects = (ObjectSelector)exile.Objects with { Binding = name } };
        var asked = (Optional)steps[at];
        steps[at] = asked with { Effect = (PlayCard)asked.Effect with { Card = new Reference(name, "the exiled cards") } };
        return new Sequence(steps);
    }

    /// <summary>
    /// "Creatures with flying can't attack or block, and their activated abilities with {t} in their costs can't be activated": in a standing
    /// rule "their" is those creatures as they are at any time, said out, and not some that were bound once.
    /// </summary>
    static Sequence OfThoseNamed(Sequence said)
    {
        if (!said.Steps.Any(x => x is CantBeActivated))
            return said;
        var named = said.Steps.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().Where(x => x is { Binding: not null, Quantifier: Quantifier.All or Quantifier.Each }).DistinctBy(x => x.Binding).ToDictionary(x => x.Binding);
        return said with { Steps = said.Steps.Select(step => step is CantBeActivated
            ? (Effect)SelfReferenceRepair.Rewrite(step, node => node is Related { Relation: Relation.AbilityOf, To: Reference { Binding: { } of } } whose && named.TryGetValue(of, out var those)
                ? whose with { To = those with { Binding = null } } : node)
            : step).ToList() };
    }

    /// <summary>
    /// "Turn target creature face down. It's a 2/2 cyberman artifact creature", "put them onto the battlefield face down. They're 2/2 …": what
    /// they are face down, and not once they're turned face up.
    /// </summary>
    static Sequence WhileFaceDown(Sequence said, Ability ability)
    {
        // ("You may return it to the battlefield face down": Yedora. "They're …" of the top two cards of a library: Cybership.)
        var turned = said.Steps.Select(x => x is Optional may ? may.Effect : x).ToList()
            .FindIndex(x => x is TurnFace { Direction: "FaceDown" } || x is ChangeZone { To.Zone: "Battlefield", States: { } states } && states.Contains("FaceDown"));
        if (turned < 0 || turned + 1 >= said.Steps.Count || said.Steps[turned + 1] is not Animate { Duration: null } shown)
            return said;
        if ((shown.Objects as Reference ?? (shown.Objects is ObjectSelector { Quantifier: Quantifier.Those } ? new Reference(null, "they") : null)) is not { } them)
            return said;
        var steps = said.Steps.ToList();
        // "Put all creature cards milled this way onto the battlefield face down. They're …": those cards, by a name of their own.
        if (them.Binding is null && steps[turned] is ChangeZone { Objects: ObjectSelector { Binding: null } moved } move)
        {
            var used = NodeWalker.Nodes(ability).Select(x => x switch { ObjectSelector selector => selector.Binding, PlayerSelector player => player.Binding, _ => null }).ToHashSet();
            var name = Enumerable.Range(1, 99).Select(x => $"#{x}").First(x => !used.Contains(x));
            steps[turned] = move with { Objects = moved with { Binding = name } };
            them = them with { Binding = name };
        }
        steps[turned + 1] = shown with { Objects = them, Duration = new While(new ObjectIs(them with { Text = "it" }, [new Term("FaceDown", nameof(G.PermanentDesignation))], Tense: "Is")) };
        return said with { Steps = steps };
    }

    static Ability Unlabeled(Ability ability) => ability switch
    {
        FlavorAbility flavor => Unlabeled(flavor.Ability),
        LabeledAbility labeled => Unlabeled(labeled.Ability),
        _ => ability,
    };

    static Ability Permission(Ability before, Func<PlayCard, List<Effect>, List<Effect>> with)
    {
        if (before is not TriggeredAbility { Effect: Sequence { Steps.Count: > 0 } sequence } triggered)
            return null;
        var play = sequence.Steps[^1] switch { Optional { Effect: PlayCard one } => one, Lasting { Effect: Optional { Effect: PlayCard one } } => one, _ => null };
        return play is not null && with(play, [.. sequence.Steps]) is { } steps ? triggered with { Effect = new Sequence(steps) } : null;
    }

    /// <summary>"You may exile a nonland card from it. For as long as that card remains exiled, its owner may play it": nothing to play where none was exiled.</summary>
    static List<Effect> Costing(PlayCard play, PayMana more, List<Effect> steps) =>
        steps is [.., Optional { Effect: Exile exile } asked, Lasting { Effect: Optional, Duration: var lasts }]
            ? [.. steps[..^2], asked with { Effect = new Sequence([exile, play with { Duration = play.Duration ?? lasts, Extra = more }]) }]
            : null;

    /// <summary>"… has all activated abilities of …. You may spend mana as though it were mana of any color to activate those abilities."</summary>
    static List<Ability> ThoseAbilities(List<Ability> abilities)
    {
        if (abilities.SelectMany(NodeWalker.Nodes).OfType<GainAbilitiesOf>().ToList() is not [{ Objects: { } holder }])
            return abilities;
        Selector whose = holder switch
        {
            Self => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new Related(Relation.Is, new Self())])),
            ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } group => group with { Quantifier = Quantifier.All, Binding = null },
            _ => null,
        };
        // "… until end of turn. You may spend blue mana …": for as long.
        if (whose is not null && abilities.SelectMany(NodeWalker.Nodes).OfType<GainAbilitiesOf>().Single().Duration is { } lasts)
            abilities = abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node =>
                node is Optional { Effect: SpendManaAsThough { For: [{ What: OpaqueSelector { Text: "those abilities" } }] } spend } ? new Lasting(spend, lasts) : node)).ToList();
        return whose is null ? abilities : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is OpaqueSelector { Text: "those abilities" } ? whose : node)).ToList();
    }
}

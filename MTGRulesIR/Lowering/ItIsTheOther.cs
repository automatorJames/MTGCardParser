using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When this creature enters, create a 0/0 green and blue Fractal creature token. Put X +1/+1 counters on it" (Manifestation
/// Sage), "look at the top card of your library. If it's a land card, you may put it onto the battlefield" (Skyclave Invader),
/// "return target artifact card … It gains haste. Sacrifice it at the beginning of the next end step" (Kami of Industry): "it"
/// had been read as the card itself. Where nothing after the trigger or the cost names the card or says "this …", what a
/// later step says of "it" is about what an earlier step made, found, moved or aimed at. Where the card is named too ("target
/// creature … with power less than {this}'s power …, and it gains haste", Yasova Dragonclaw), only what the text says in so many
/// words of "it" and never of the card is, and only until a step acts on the card itself.
/// </summary>
public static class ItIsTheOther
{
    static readonly Regex _aside = new(@"\([^()]*\)|""[^""]*""|“[^”]*”");
    static readonly Regex _own = new(@"\{this\}|~|\bthis (creature|card|spell|permanent|artifact|enchantment|land|vehicle|equipment|aura|token|saga|siege|class|planeswalker|battle|spacecraft|mount|case|room)\b|\b(himself|herself|itself)\b", RegexOptions.IgnoreCase);
    static readonly HashSet<string> _small = ["the", "of", "and", "a", "an", "in", "to", "for", "from", "with", "on", "at", "by"];

    public static List<Ability> Restore(List<Ability> abilities, string text, string name)
    {
        if (string.IsNullOrEmpty(text) || !abilities.Any(HasLaterStep))
            return abilities;
        var said = _aside.Replace(text, "");
        // What comes before the first comma of a trigger, or the colon of a cost, is what sets it off.
        // (And "if this artifact has five or more charge counters on it" after a trigger, Lightning Coils: what it asks first.)
        var opening = Regex.Match(said, @"^[^.]*?\b(when|whenever|at the beginning)\b[^,]*,(\s*if\b[^,.]*,)?|^[^.:]*:", RegexOptions.IgnoreCase);
        var rest = said[opening.Length..];
        var named = _own.IsMatch(rest) || NamesCard(rest, name);
        var forAsLong = Regex.IsMatch(rest, @"\bfor as long as [^,.]*, gain control of that \w+, it\b", RegexOptions.IgnoreCase);
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is not Sequence sequence ? node
            : Sorted(forAsLong ? AllAsLong(sequence) : sequence, named ? step => SaysIt(step, rest) : null))).ToList();
    }

    /// <summary>"For as long as this creature remains on the battlefield, gain control of that permanent, it loses all abilities, and it can't attack or block" (Opportunistic Dragon): all of it, not only the control.</summary>
    static Sequence AllAsLong(Sequence sequence) =>
        sequence.Steps is [Lasting { Effect: GainControl, Duration: { } lasts } first, ..] && sequence.Steps.Skip(1).All(x => x is Pump { Duration: null } or LoseAllAbilities or CombatRestriction { Duration: null })
            ? new Sequence([first, .. sequence.Steps.Skip(1).Select(x => new Lasting(x, lasts))]) : sequence;

    /// <summary>Whether the text says a step's verb of "it", and nowhere of the card by name or as "this …".</summary>
    static bool SaysIt(IrNode step, string text)
    {
        const string card = @"(\{this\}|~|this \w+)";
        bool Subject(string verb) => Regex.IsMatch(text, $@"\bit ({verb})\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"{card} ({verb})\b", RegexOptions.IgnoreCase);
        bool Object(string verb) => Regex.IsMatch(text, $@"\b{verb} it\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"\b{verb} {card}", RegexOptions.IgnoreCase);
        return step switch
        {
            Pump { Remove: false } => Subject("gets|gains|has"),
            Pump or LoseAllAbilities => Subject("loses"),
            CombatRestriction => Subject("can't"),
            Sacrifice => Object("sacrifice"),
            Exile => Object("exile"),
            IsKind => Subject("is an?") || Regex.IsMatch(text, @"\bit's an?\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"{card} is an?\b", RegexOptions.IgnoreCase),
            // ("Put it onto the battlefield", "return it to your hand"; "copy them".)
            ChangeZone => Object("put") && !Regex.IsMatch(text, $@"\breturn {card}", RegexOptions.IgnoreCase) || Object("return") && !Regex.IsMatch(text, $@"\bput {card}", RegexOptions.IgnoreCase),
            CopySpell => Object("copy") || Regex.IsMatch(text, @"\bcopy them\b", RegexOptions.IgnoreCase),
            PlayCard => Object("cast") || Object("play"),
            CharacteristicOf { Characteristic: "ManaValue" } => Regex.IsMatch(text, @"\bits mana value\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"{card}'s mana value\b", RegexOptions.IgnoreCase),
            PlayerSelector { Kind: PlayerKind.ControllerOf } => Regex.IsMatch(text, @"\bits controller\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"{card}'s controller\b", RegexOptions.IgnoreCase),
            _ => false,
        };
    }

    /// <summary>Whether a step does something to the card itself, so that "it" is the card again ("untap this creature and it gets +1/+1", Harsh Deceiver).</summary>
    static bool ActsOnTheCard(Effect step, Func<IrNode, bool> saysIt) =>
        NodeWalker.Nodes(step).Any(x => !saysIt(x) && x is ChangeZone { Objects: Self } or PutCounters { Objects: Self } or RemoveCounters { Objects: Self } or Sacrifice { Objects: Self } or Pump { Objects: Self } or Exile { Objects: Self }
            or Tap { Objects: Self } or Untap { Objects: Self } or BecomesAspect { Objects: Self } or Animate { Objects: Self } or Attach { Attachment: Self });

    static bool HasLaterStep(Ability ability) =>
        NodeWalker.Nodes(ability).OfType<Sequence>().Any(x => x.Steps.Skip(1).Any(step => NodeWalker.Nodes(step).Any(node => node is Self or Did { Effect: BecomesAspect { Objects: Reference { Binding: null, Text: "it" }, Verb: "Is" } } or Reference { Binding: null, Text: "that permanent" or "those lands" })));

    static bool NamesCard(string text, string name) =>
        name is not null && Regex.Matches(name, @"[\w']+").Select(x => x.Value).Where(x => x.Length > 2 && !_small.Contains(x.ToLowerInvariant()))
            .Any(word => Regex.IsMatch(text, $@"\b{Regex.Escape(word)}\b", RegexOptions.IgnoreCase));

    /// <param name="saysIt">Which steps the text gives to "it"; null where it names nothing else and all of them are.</param>
    static Sequence Sorted(Sequence sequence, Func<IrNode, bool> saysIt)
    {
        Selector other = null;
        List<Effect> steps = null;
        var picked = false;
        for (var i = 0; i < sequence.Steps.Count; i++)
        {
            var step = sequence.Steps[i];
            // A step with an ability in it (a token's, a granted one) keeps it: its "this" is whoever has the ability.
            var itself = saysIt is not null && ActsOnTheCard(step, saysIt);
            if (other is not null && !itself && !NodeWalker.Nodes(step).OfType<Ability>().Any())
            {
                var about = other;
                var chosen = picked;
                var told = (Effect)SelfReferenceRepair.Rewrite(step, node => chosen && about is Reference { Binding: { } } one ? OfTheChosen(node, one) is var tied && !ReferenceEquals(tied, node) ? tied
                    : saysIt is null || saysIt(node) ? OfTheOther(node, about) : node : saysIt is null || saysIt(node) ? OfTheOther(node, about) : node);
                if (!ReferenceEquals(told, step))
                    (steps ??= [.. sequence.Steps])[i] = told;
            }
            // "If it's a creature card, this creature gets +X/+Y" (Bioplasm): what is asked about is the other all the same.
            else if (other is not null && itself && saysIt is not null && step is Conditional { If: IsKind { Object: Self } of } asked && saysIt(of))
                (steps ??= [.. sequence.Steps])[i] = asked with { If = of with { Object = other } };
            if (Other(step) is { } brought)
                (other, picked) = (brought, NodeWalker.Nodes(step).Any(x => x is ChooseEffect));
            else if (itself)
                other = null;
        }
        return steps is null ? sequence : new Sequence(steps);
    }

    /// <summary>The other object a step brings in: a token made, a card found or moved, a target; null when it brings in none.</summary>
    static Selector Other(Effect step)
    {
        foreach (var node in NodeWalker.Nodes(step))
            switch (node)
            {
                case CreateTokens:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter());
                case Reveal { What: ObjectSelector } or LookAt { What: ObjectSelector } or SearchLibrary or RevealUntil:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))]));
                // "Choose target human or artifact an opponent controls. … that permanent" (Opportunistic Dragon).
                case ChooseEffect { From: [ObjectSelector { Quantifier: Quantifier.Target } aimed] }:
                    return Named(aimed);
                case ChooseCards:
                    return new ObjectSelector(Quantifier.Those, new ObjectFilter());
                case Exile { Objects: ObjectSelector exiled }:
                    return Named(exiled);
                case ChangeZone { Objects: ObjectSelector moved }:
                    return Named(moved);
                case GainControl { Objects: ObjectSelector { Quantifier: Quantifier.Target } taken }:
                    return Named(taken);
                case PutCounters { Objects: ObjectSelector { Quantifier: Quantifier.Target } counted }:
                    return Named(counted);
                case Pump { Objects: ObjectSelector { Quantifier: Quantifier.Target } pumped }:
                    return Named(pumped);
            }
        return null;
    }

    static Selector Named(ObjectSelector selector) =>
        selector is { Quantifier: Quantifier.Target, Binding: { } binding } ? new Reference(binding, "it") : new ObjectSelector(Quantifier.Those, new ObjectFilter());

    /// <summary>
    /// "That permanent" and "those lands" after "choose target …", which hadn't been tied to anything, and the holder in "each of those
    /// lands is an 8/8 … for as long as it has an awakening counter on it" (Liege of the Tangle).
    /// </summary>
    static IrNode OfTheChosen(IrNode node, Reference chosen) =>
        node switch
        {
            Reference { Binding: null, Text: "that permanent" or "those lands" } said => said with { Binding = chosen.Binding },
            TokenCopy { Of: Reference { Binding: null, Text: "it" } } copy => copy with { Of = chosen },
            Animate { Objects: Reference { Binding: { } tied }, Duration: While { Condition: HasCountersCondition { Holder: Self } has } } animate when tied == chosen.Binding =>
                animate with { Duration = new While(has with { Holder = chosen }) },
            _ => node,
        };

    static IrNode OfTheOther(IrNode node, Selector other) =>
        node switch
        {
            ChangeZone { Objects: Self } move => move with { Objects = other },
            Exile { Objects: Self } exile => exile with { Objects = other },
            CopySpell { Spell: Self } copy => copy with { Spell = other },
            PlayCard { Card: Self } play => play with { Card = other },
            PutCounters { Objects: Self } put => put with { Objects = other },
            Sacrifice { Objects: Self } sacrifice => sacrifice with { Objects = other },
            LoseAllAbilities { Objects: Self } lose => lose with { Objects = other },
            CombatRestriction { Objects: Self } barred => barred with { Objects = other },
            EntersBattlefield { Objects: Self, NextTime: false } enters => enters with { Objects = other },
            // "Put a loyalty counter on it if it's a planeswalker" (Teyo, Lightshield Expert).
            Did { Effect: BecomesAspect { Objects: Reference { Binding: null, Text: "it" }, Verb: "Is" } being } asked => asked with { Effect = being with { Objects = other } },
            Pump { Objects: Self } pump => pump with { Objects = other },
            BecomesAspect { Objects: Self } becomes => becomes with { Objects = other },
            CanAsThough { Objects: Self } can => can with { Objects = other },
            AssignsDamageByToughness { Objects: Self } assigns => assigns with { Objects = other },
            IsKind { Object: Self } kind => kind with { Object = other },
            ObjectIs { Object: Self } state => state with { Object = other },
            HasKeywordsCondition { Object: Self } has => has with { Object = other },
            CharacteristicOf { Of: Self } of => of with { Of = other },
            PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Self } whose => whose with { Of = other },
            _ => node,
        };
}

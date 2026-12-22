using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Its controller reveals cards from the top of their library until they reveal a creature card, puts that card onto the
/// battlefield" (Divergent Transformations), "the owner of target permanent … reveals the top card of their library. If it's a
/// permanent card, they put it onto the battlefield" (Chaos Warp), "target player gains 2 life, then searches their library for a
/// basic land card, puts it onto the battlefield tapped, then shuffles" (Restorative Technique): a later verb that lowered with
/// nobody doing it was done by the spell's controller, who got the card. It's done by the player the step before it names.
/// </summary>
public static class TheyPut
{
    static readonly Regex _theirs = new(@"(\bthey (may )?put|\bputs) (it|that card|them|those cards)\b[^.]*?\bonto the battlefield\b(?! under)", RegexOptions.IgnoreCase);
    static readonly Regex _yours = new(@"\b(you|you may|then|and|^) put (it|that card|them|those cards)\b[^.]*?\bonto the battlefield\b", RegexOptions.IgnoreCase);
    static readonly Regex _shuffles = new(@"\bshuffles\b", RegexOptions.IgnoreCase);
    static readonly Regex _shuffle = new(@"\bshuffle\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !_theirs.IsMatch(text) || _yours.IsMatch(text))
            return abilities;
        var shuffles = _shuffles.IsMatch(text) && !_shuffle.IsMatch(text);
        Selector subject = null;
        return abilities.Select(ability =>
        {
            if (ability is SpellAbility { Effect: { } spell } said)
                return Told(spell, shuffles, ref subject) is var told && ReferenceEquals(told, spell) ? ability : said with { Effect = told };
            subject = null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                TriggeredAbility { Effect: { } effect } triggered => Alone(effect, shuffles) is var told && ReferenceEquals(told, effect) ? node : triggered with { Effect = told },
                ActivatedAbility { Effect: { } effect } activated => Alone(effect, shuffles) is var told && ReferenceEquals(told, effect) ? node : activated with { Effect = told },
                ChapterAbility { Effect: { } effect } chapter => Alone(effect, shuffles) is var told && ReferenceEquals(told, effect) ? node : chapter with { Effect = told },
                LoyaltyAbility { Effect: { } effect } loyalty => Alone(effect, shuffles) is var told && ReferenceEquals(told, effect) ? node : loyalty with { Effect = told },
                _ => node,
            });
        }).ToList();
    }

    static Effect Alone(Effect effect, bool shuffles)
    {
        Selector subject = null;
        return Told(effect, shuffles, ref subject);
    }

    static Effect Told(Effect effect, bool shuffles, ref Selector subject)
    {
        switch (effect)
        {
            case Sequence sequence:
            {
                List<Effect> steps = null;
                for (var i = 0; i < sequence.Steps.Count; i++)
                    if (Told(sequence.Steps[i], shuffles, ref subject) is var step && !ReferenceEquals(step, sequence.Steps[i]))
                        (steps ??= [.. sequence.Steps])[i] = step;
                return steps is null ? sequence : new Sequence(steps);
            }
            case Conditional { Then: { } then } conditional:
            {
                var held = Told(then, shuffles, ref subject);
                var not = conditional.Else is null ? null : Told(conditional.Else, shuffles, ref subject);
                return ReferenceEquals(held, then) && ReferenceEquals(not, conditional.Else) ? effect : conditional with { Then = held, Else = not };
            }
            case Otherwise { Effect: { } inner } otherwise:
                return Told(inner, shuffles, ref subject) is var other && ReferenceEquals(other, inner) ? effect : otherwise with { Effect = other };
            case ForEachOf { Effect: { } inner } each:
                return Told(inner, shuffles, ref subject) is var once && ReferenceEquals(once, inner) ? effect : each with { Effect = once };
            case Optional { Effect: { } inner } optional:
            {
                var may = Told(inner, shuffles, ref subject);
                var chooser = subject is not null && They(optional.Chooser) ? subject : optional.Chooser;
                return ReferenceEquals(may, inner) && ReferenceEquals(chooser, optional.Chooser) ? effect : optional with { Effect = may, Chooser = chooser };
            }
            case ChangeZone { UnderControlOf: null, To.Zone: "Battlefield" } when subject is not null:
                return new PlayerDoes(subject, effect);
            case Shuffle { Player: PlayerSelector { Kind: PlayerKind.You } } shuffle when shuffles && subject is not null:
                return shuffle with { Player = subject };
            case PlayCard play when subject is not null && They(play.Player):
                return play with { Player = subject };
        }
        switch (effect)
        {
            case PlayerDoes x: subject = Again(x.Player, subject); break;
            case Reveal x: subject = Again(x.Player, subject); break;
            case RevealUntil x: subject = Again(x.Player, subject); break;
            case SearchLibrary x: subject = Again(x.Searcher, subject); break;
            case GainLife x: subject = Again(x.Player, subject); break;
            case LoseLife x: subject = Again(x.Player, subject); break;
            case Mill x: subject = Again(x.Player, subject); break;
        }
        return effect;
    }

    static bool They(Selector player) => player is Reference { Binding: null, Text: "they" };

    /// <summary>The player a step names, as a later step names them again: a target by its binding, not as a second target. "That
    /// player" and "they" are whoever was named before; you, or several players at once, are no one's "they" here.</summary>
    static Selector Again(Selector player, Selector before) => player switch
    {
        PlayerSelector { Kind: PlayerKind.ThatPlayer } or Reference { Binding: null } => before,
        PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } named } } whose => whose with { Of = new Reference(named, "it"), Binding = null },
        PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Reference } whose => whose with { Binding = null },
        PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: { } bound } => new Reference(bound, "that player", "player"),
        Reference bound => bound,
        _ => null,
    };
}

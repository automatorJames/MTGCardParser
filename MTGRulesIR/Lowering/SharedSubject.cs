using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "That player reveals the chosen card, puts it on the bottom of their library, then draws a card" (Vendilion Clique),
/// "target opponent loses 2 life, gets a poison counter, then mills six cards" (Decimator Web): the later verbs of one
/// subject lowered with no subject of their own fell to "you", so the Clique's controller drew. Where a step of a sequence
/// acts on "you" and the line says that verb only in its third-person form ("draws", never "draw"), it's the subject of the
/// step before it that names a player.
/// </summary>
public static class SharedSubject
{
    static readonly (Type Kind, string Third, string Bare)[] _verbs =
    [
        (typeof(Draw), "draws", "draw"), (typeof(Discard), "discards", "discard"), (typeof(Mill), "mills", "mill"),
        (typeof(LoseLife), "loses", "lose"), (typeof(GainLife), "gains", "gain"),
    ];

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        var said = _verbs.Where(v => Regex.IsMatch(text, $@"\b{v.Third}\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(text, $@"\b{v.Bare}\b", RegexOptions.IgnoreCase))
            .Select(v => v.Kind).ToHashSet();
        if (said.Count == 0)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Repair(sequence, said) : node)).ToList();
    }

    static IrNode Repair(Sequence sequence, HashSet<Type> said)
    {
        Selector subject = null;
        var steps = sequence.Steps.ToList();
        var changed = false;
        for (var i = 0; i < steps.Count; i++)
        {
            var player = PlayerOf(steps[i]);
            // "That player shuffles, then draws a card for each card exiled from their hand this way" (Unmoored Ego): a verb
            // done once per something is still the subject's.
            var acting = steps[i] is ForEachOf { Effect: var each } ? each : steps[i];
            if (PlayerOf(acting) is PlayerSelector { Kind: PlayerKind.You } && subject is not null && said.Contains(acting.GetType()))
            {
                steps[i] = steps[i] is ForEachOf eachOf ? eachOf with { Effect = WithPlayer(acting, subject) } : WithPlayer(acting, subject);
                changed = true;
                continue;
            }
            if (player is not null and not PlayerSelector { Kind: PlayerKind.You })
                subject = player switch
                {
                    // A target named again is a reference to it, not a second target.
                    PlayerSelector { Binding: { } bound } => new Reference(bound, "that player", "player"),
                    _ => player,
                };
        }
        return changed ? sequence with { Steps = steps } : sequence;
    }

    static Selector PlayerOf(Effect effect) => effect switch
    {
        Draw x => x.Player,
        Discard x => x.Player,
        Mill x => x.Player,
        LoseLife x => x.Player,
        GainLife x => x.Player,
        Reveal x => x.Player,
        Sacrifice x => x.Player,
        Shuffle x => x.Player,
        _ => null,
    };

    static Effect WithPlayer(Effect effect, Selector player) => effect switch
    {
        Draw x => x with { Player = player },
        Discard x => x with { Player = player },
        Mill x => x with { Player = player },
        LoseLife x => x with { Player = player },
        GainLife x => x with { Player = player },
        _ => effect,
    };
}

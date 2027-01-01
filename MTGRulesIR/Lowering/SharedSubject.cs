using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "That player reveals the chosen card, puts it on the bottom of their library, then draws a card" (Vendilion Clique),
/// "target opponent loses 2 life, gets a poison counter, then mills six cards" (Decimator Web): the later verbs of one
/// subject lowered with no subject of their own fell to "you", so the Clique's controller drew. Where a step of a sequence
/// acts on "you" and the line says that verb only in its third-person form ("draws", never "draw"), it's the subject of the
/// step before it that names a player. ("Mill" and "sacrifice" in the reminder text say nothing of who does it: Demogorgon's Clutches.)
/// </summary>
public static class SharedSubject
{
    static readonly (Type Kind, string Third, string Bare)[] _verbs =
    [
        (typeof(Draw), "draws", "draw"), (typeof(Discard), "discards", "discard"), (typeof(Mill), "mills", "mill"),
        (typeof(LoseLife), "loses", "lose"), (typeof(GainLife), "gains", "gain"),
        // "Loses 1 life, discards a card, then sacrifices a permanent of their choice" (Undercity Plague).
        (typeof(Sacrifice), "sacrifices", "sacrifice"),
    ];

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text))
            return abilities;
        abilities = ThatPlayerInvestigates(abilities, text);
        var words = Regex.Replace(text, @"\([^)]*\)", "");
        var said = _verbs.Where(v => Regex.IsMatch(words, $@"\b{v.Third}\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(words, $@"\b{v.Bare}\b", RegexOptions.IgnoreCase))
            .Select(v => v.Kind).ToHashSet();
        if (said.Count == 0)
            return abilities;
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Repair(sequence, said) : node)).ToList();
    }

    /// <summary>
    /// "Exile target creature and all other creatures its controller controls with the same name as that creature. That player
    /// investigates for each nontoken creature exiled this way" (Declaration in Stone): an investigate with no player of its own
    /// fell to the caster. It's the target's controller's, as "its controller investigates" lowers (Fateful Absence).
    /// </summary>
    static List<Ability> ThatPlayerInvestigates(List<Ability> abilities, string text)
    {
        if (!Regex.IsMatch(text, @"\bthat player investigates\b", RegexOptions.IgnoreCase))
            return abilities;
        var target = abilities.SelectMany(NodeWalker.Nodes).OfType<ObjectSelector>().FirstOrDefault(x => x is { Quantifier: Quantifier.Target, Binding: not null });
        if (target is null || abilities.SelectMany(NodeWalker.Nodes).Any(x => x is PlayerDoes { Effect: KeywordAction or ForEachOf { Effect: KeywordAction } }))
            return abilities;
        var controller = new PlayerSelector(PlayerKind.ControllerOf, new Reference(target.Binding, "its", "creature"));
        return abilities.Select(ability => ability is SpellAbility { Effect: var effect } spell
            && effect is KeywordAction { Actions: [{ Keyword: "Investigate" }] } or ForEachOf { Effect: KeywordAction { Actions: [{ Keyword: "Investigate" }] } }
            ? spell with { Effect = new PlayerDoes(controller, effect) } : ability).ToList();
    }

    static IrNode Repair(Sequence sequence, HashSet<Type> said)
    {
        Selector subject = null;
        var steps = sequence.Steps.ToList();
        var changed = false;
        for (var i = 0; i < steps.Count; i++)
        {
            // "That player shuffles, then draws a card for each card exiled from their hand this way" (Unmoored Ego): a verb
            // done once per something is still the subject's.
            var acting = steps[i] is ForEachOf { Effect: var each } ? each : steps[i];
            // ("Each opponent sacrifices a creature … for each death vote and discards a card for each taxes vote", Capital Punishment.)
            var player = PlayerOf(acting);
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
        Sacrifice x => x with { Player = player },
        _ => effect,
    };
}

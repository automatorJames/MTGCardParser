using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "For each creature, its controller sacrifices it unless they pay X life" (Killing Wave), "unless any player pays {2}" (Rhystic
/// Tutor), "unless target opponent pays 3 life" (Athreos): who is asked to pay, as the text says it. The record didn't say, and
/// whoever was asked was a guess: the controller of a target, else always the opponent. (An action done as the price, "unless they
/// sacrifice a creature", is SelfReferenceRepair.UnlessTheyPay's; a spell countered or life lost is its own answer.)
/// "Whenever this creature attacks, it deals 3 damage to you unless you pay {2}" (Hasran Ogress): its controller, whom nothing else names.
/// </summary>
public static class WhoPays
{
    static readonly Regex _aside = new(@"\([^()]*\)");
    static readonly Regex _who = new(@"\bunless (?<who>(any|an|target|that|the) (player|opponent)|they|its controller|that [\w ]+?'s controller|you)\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("unless ", StringComparison.OrdinalIgnoreCase))
            return abilities;
        var said = _who.Matches(_aside.Replace(text, "")).Select(x => x.Groups["who"].Value.ToLowerInvariant()).ToList();
        var asked = abilities.SelectMany(NodeWalker.Nodes).Count(x => x is UnlessPaid);
        if (said.Count == 0 || asked == 0 || said.Distinct().Count() > 1 && said.Count != asked)
            return abilities;
        var next = 0;
        return abilities.Select(ability =>
        {
            var theirs = (ability as TriggeredAbility)?.Trigger is PhaseEvent { At.Whose: PlayerSelector { Binding: { } bound } } ? new Reference(bound, "that player") : null;
            return (Ability)SelfReferenceRepair.Rewrite(ability, node => node is UnlessPaid unless ? Asked(unless, said[Math.Min(next++, said.Count - 1)], theirs, abilities) : node);
        }).ToList();
    }

    static UnlessPaid Asked(UnlessPaid unless, string who, Selector theirs, List<Ability> abilities)
    {
        if (unless.Payment.Player is not null || unless.Effect is CombatRestriction or Lasting { Effect: CombatRestriction })
            return unless;
        if (who is "target player" or "target opponent")
        {
            var binding = Unused(abilities);
            // "Unless target player pays {3}, that player loses 5 life and you gain 5 life" (Rhystic Syphon).
            return new UnlessPaid((Effect)SelfReferenceRepair.Rewrite(unless.Effect, x => x is Reference { Binding: null, Text: "that player" or "they" } named ? named with { Binding = binding } : x),
                unless.Payment with { Player = new PlayerSelector(who == "target player" ? PlayerKind.TargetPlayer : PlayerKind.TargetOpponent, Binding: binding) });
        }
        Selector payer = who switch
        {
            "any player" => new PlayerSelector(PlayerKind.AnyPlayer),
            "an opponent" or "any opponent" => new PlayerSelector(PlayerKind.AnyOpponent),
            "you" => NamesYou(unless) ? null : new PlayerSelector(PlayerKind.You),
            _ when unless.Effect is CounterSpell or LoseLife or Discard => null,
            "they" or "that player" or "the player" => Against(unless.Effect) ?? theirs,
            _ when who.EndsWith("controller", StringComparison.Ordinal) => ActedOn(unless.Effect) is { } one ? new PlayerSelector(PlayerKind.ControllerOf, one) : null,
            _ => null,
        };
        if (payer is null)
            return unless;
        // "Unless the player puts a -1/-1 counter on a creature they control" (Thelon's Chant): a price is told of the one paying it.
        var cost = (Cost)SelfReferenceRepair.Rewrite(unless.Payment.Cost, x => x is Reference { Binding: null, Text: "they" or "that player" or "the player" } ? new PlayerSelector(PlayerKind.You) : x);
        return unless with { Payment = unless.Payment with { Player = payer, Cost = cost } };
    }

    /// <summary>Whether the record says by itself that you are asked: the loss is yours alone to bear, or the price is something you do or something of yours.</summary>
    static bool NamesYou(UnlessPaid unless) =>
        unless.Effect is Sacrifice { Player: PlayerSelector { Kind: PlayerKind.You } } or Discard { Player: PlayerSelector { Kind: PlayerKind.You } } or LoseLife { Player: PlayerSelector { Kind: PlayerKind.You } }
        || unless.Payment.Cost is ActionCost { Action: var action }
            && (action.GetType().GetProperty("Player")?.GetValue(action) is PlayerSelector { Kind: PlayerKind.You }
                || NodeWalker.Nodes(action).OfType<ObjectFilter>().Any(x => x.Controller is { Player: PlayerSelector { Kind: PlayerKind.You }, Negated: false }));

    /// <summary>The player the effect is done to, or whose thing it takes, as a name for them; null where it names no one.</summary>
    static Selector Against(Effect effect) => effect switch
    {
        Sacrifice sacrifice => Named(sacrifice.Player),
        PlayerDoes does => Named(does.Player),
        DealDamage { Portions: [{ To: PlayerSelector or Reference { Text: "that player" or "they" or "them" } } hit] } => Named(hit.To),
        // "Return it to its owner's hand unless that player pays {3}" (Cut the Tethers).
        ChangeZone { To.Owner: PlayerSelector { Kind: PlayerKind.OwnerOf } owner } => owner,
        _ => null,
    };

    static Selector Named(Selector player) => player switch
    {
        PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: { } bound } => new Reference(bound, "that player"),
        PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf or PlayerKind.ThatPlayer } or Reference => player,
        _ => null,
    };

    static Selector ActedOn(Effect effect) =>
        (effect switch { Destroy x => x.Objects, Tap x => x.Objects, ChangeZone x => x.Objects, Exile x => x.Objects, PreventDamage x => x.Source, _ => null }) switch
        {
            ObjectSelector { Quantifier: Quantifier.Target, Binding: { } bound } => new Reference(bound, "its"),
            Reference named => named,
            // "Exile this card and target creature unless that creature's controller pays {2}" (Carrionette).
            Union { Members: [Self, ObjectSelector { Quantifier: Quantifier.Target, Binding: { } bound }] } => new Reference(bound, "that creature"),
            _ => null,
        };

    static string Unused(List<Ability> abilities)
    {
        var used = abilities.SelectMany(NodeWalker.Nodes).Select(x => x switch { ObjectSelector o => o.Binding, PlayerSelector p => p.Binding, Reference r => r.Binding, _ => null })
            .Select(x => x is ['#', .. var number] && int.TryParse(number, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        return $"#{used + 1}";
    }
}

using MTGEngine.Core;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Views;

/// <summary>
/// A target choice put in the card's own terms: what may be chosen and what for ("Choose a creature you control to
/// enchant", "Choose a nonland permanent an opponent controls to exile"), in place of the engine's "Choose a target";
/// and whether the card's words leave the lone legal choice no real choice at all.
/// </summary>
public static class TargetWording
{
    /// <summary>The engine's plain prompt for a target, which <see cref="Text"/> words out where it can.</summary>
    public const string Plain = "Choose a target";

    public static string Text(GameState state, ChooseTargets targets) =>
        Apart(targets) is { } apart ? $"{Asked(state, targets)}, no two with the same {apart}" : Asked(state, targets);

    /// <summary>What no two of the picks may share, in words ("power", "mana value"); null where any may go together.</summary>
    public static string Apart(ChooseTargets targets) => targets.Unlike?.With?.OfType<Distinct>().FirstOrDefault()?.Characteristic switch
    {
        null => null,
        "EachCardType" => "card type",
        var other => string.Concat(other.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString())),
    };

    /// <summary>Why these can't be picked together, null when they can: the engine would keep the first of two alike without a word, or as many as make a band.</summary>
    public static string Refused(GameState state, ChooseTargets targets, IReadOnlyList<TargetRef> picked)
    {
        if (targets.Prompt.StartsWith(Game.BandPrompt, StringComparison.Ordinal) && picked is { Count: > 0 })
            return Game.NoBand(state, [.. picked.Where(targets.Candidates.Contains).Select(x => x.Object.Value)]);
        if (Apart(targets) is not { } apart || picked is not { Count: > 1 })
            return null;
        var kept = Filters.DistinctBy(picked, targets.Unlike, state, x => x.Object is { } id ? state.Object(id) : null).ToList();
        return picked.FirstOrDefault(x => !kept.Contains(x)) is { Object: { } alike } ? $"{state.Object(alike)?.Card.Name ?? "a card"} has the same {apart} as another you picked" : null;
    }

    static string Asked(GameState state, ChooseTargets targets)
    {
        if (targets.Prompt != Plain || targets.Slot is not Selector slot)
            return targets.Prompt;
        var what = Noun(slot);
        if (what is null)
            return targets.Prompt;
        var count = targets.Max > 1 ? targets.Min == targets.Max ? $"{targets.Max} targets: " : $"up to {targets.Max} targets: " : "";
        var purpose = Purpose(state, targets.Source, slot);
        return $"Choose {count}{what}{(purpose is null ? "" : " to " + purpose)}";
    }

    /// <summary>Even a single legal discard from the opponent's hand (Cracked Skull) must let the player see the hand.</summary>
    public static bool AutoPick(GameState state, ChooseTargets targets) =>
        targets.Candidates.Count > 0 && targets.Min >= targets.Candidates.Count && (!targets.Cancelable || Obvious(targets) || AnswersTheirs(state, targets) || OnlyOpponent(targets))
        && !targets.Candidates.Any(c => c.Object is { } id && state.Object(id) is { Zone: MTGEngine.Core.Zone.Hand } card && card.Owner != targets.Player);

    /// <summary>"Target opponent" (Kindlespark Duo): there is only ever one.</summary>
    static bool OnlyOpponent(ChooseTargets targets) => targets is { Candidates: [{ Player: { } player }], Min: >= 1 } && player != targets.Player;

    /// <summary>
    /// Whether the one legal target is the opponent's one spell or ability on the stack: a counterspell cast in answer to it can mean no other. The player's
    /// own is still asked about, for it may not be what they meant.
    /// </summary>
    static bool AnswersTheirs(GameState state, ChooseTargets targets) =>
        targets is { Candidates: [var one], Min: >= 1 }
        && (one.Ability is { } ability ? state.Stack.FirstOrDefault(x => x.Id == ability)?.Controller
            : one.Object is { } id && state.Object(id) is { Zone: MTGEngine.Core.Zone.Stack } spell ? spell.Controller : (PlayerId?)null) is { } whose
        && whose != targets.Player;

    /// <summary>
    /// Whether the one legal target is the one the player meant: there's exactly one, it must be chosen, and the card
    /// says whose it is ("enchant creature you control", "target permanent an opponent controls"), so no other was ever
    /// in question. A plain "target creature" with only the player's own to choose is still asked: casting removal on
    /// it may not be what they meant.
    /// </summary>
    public static bool Obvious(ChooseTargets targets) =>
        targets.Candidates.Count == 1 && targets.Min >= 1 && targets.Slot is ObjectSelector { Filter.Controller: { Negated: false } };

    /// <summary>"a creature you control", "an artifact, creature, or enchantment an opponent controls", "a player".</summary>
    public static string Noun(Selector selector)
    {
        var bare = Bare(selector);
        if (bare is null)
            return null;
        // "Any target" takes no article ("choose any target", not "an any").
        if (bare.StartsWith("any ", StringComparison.Ordinal))
            return bare;
        return bare.StartsWith("other ", StringComparison.Ordinal) ? "another " + bare[6..] : Article(bare) + " " + bare;
    }

    static string Bare(Selector selector) => selector switch
    {
        ObjectSelector { Filter: var filter } objects => Object(filter, objects.Other),
        PlayerSelector { Kind: PlayerKind.TargetOpponent } => "opponent",
        PlayerSelector { Kind: PlayerKind.TargetPlayer } => "player",
        Union { Members: { Count: > 1 } members } when members.Select(Bare).ToList() is var parts && parts.All(x => x is not null) => List(parts, "or"),
        _ => null,
    };

    static string Object(ObjectFilter filter, bool other)
    {
        // "Target enchantment, tapped artifact, or tapped creature" (Nahiri, the Harbinger): each kind it may be, worded as it
        // is ("an enchantment tapped permanent" read the three as one).
        if (filter is not null && Filters.Alternatives(filter) is { Count: > 1 } alternatives)
            return (other ? "other " : "") + List(alternatives.Select(x => Object(x, false)).ToList(), "or");
        var words = new List<string>();
        if (other)
            words.Add("other");
        foreach (var q in filter?.Qualifiers ?? [])
            words.Add((q.Negated ? "non" : "") + Lower(q.Quality));
        // "Any target": the kind "any" (a creature, player, planeswalker or battle).
        // (A card type held as a qualifier, "enchantment" among "enchantment, tapped artifact, or tapped creature", is the noun.)
        var typed = filter?.Kinds is not { Count: > 0 } && filter?.Zone is null && filter?.Qualifiers?.Any(q => q is { Vocabulary: "CardType", Negated: false }) == true;
        var kinds = filter?.Kinds is { Count: > 0 } named ? List(named.Select(k => k is { Value: "Any", Vocabulary: "ObjectKind" } ? "any target" : Lower(k.Value)).ToList(), "or") : typed ? "" : filter?.Zone is null ? "permanent" : "card";
        // ("A card in your graveyard", not "a card card": Wildest Dreams.)
        words.Add(filter?.Zone is { Zone: not "Battlefield" } && filter.Kinds is { Count: > 0 } && !kinds.EndsWith("card") ? kinds + " card" : kinds);
        if (filter?.Zone is { Zone: not "Battlefield" } zone)
            words.Add($"in {(zone.Owner is PlayerSelector { Kind: PlayerKind.You } ? "your" : "a")} {Lower(zone.Zone)}");
        if (filter?.Controller is { } controlled)
            words.Add(Whose(controlled));
        return string.Join(" ", words.Where(x => x.Length > 0));
    }

    static string Whose(Controlled controlled)
    {
        var you = controlled.Player is PlayerSelector { Kind: PlayerKind.You };
        var opponent = controlled.Player is PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent or PlayerKind.YourOpponents or PlayerKind.TargetOpponent };
        if (!you && !opponent)
            return "";
        var own = controlled.Relation == "Own";
        return (you, controlled.Negated, own) switch
        {
            (true, false, false) => "you control",
            (true, true, false) => "you don't control",
            (true, false, true) => "you own",
            (true, true, true) => "you don't own",
            (false, false, false) => "an opponent controls",
            (false, false, true) => "an opponent owns",
            _ => "",
        };
    }

    /// <summary>What the choice is for, from the effect the target is chosen for on the source's card: "enchant", "exile", "destroy".</summary>
    static string Purpose(GameState state, ObjectId? source, Selector slot)
    {
        if (source is not { } id || (state.Object(id) ?? state.LastKnownOf(id))?.Card is not { } card)
            return null;
        if (card.IsAura && card.Abilities.OfType<EnchantAbility>().FirstOrDefault() is { Target: ObjectSelector enchants }
            && slot.Equals(enchants with { Quantifier = Quantifier.Target }))
            return "enchant";
        foreach (var ability in card.Abilities)
        {
            // The innermost effect the target is chosen in names what's done to it.
            var effect = NodeWalker.Nodes(ability).OfType<Effect>().Where(e => NodeWalker.Nodes(e).Skip(1).Any(n => ReferenceEquals(n, slot) || n.Equals(slot))).LastOrDefault();
            if (effect is not null)
                return Verb(effect);
        }
        return null;
    }

    static string Verb(Effect effect) => effect switch
    {
        Exile => "exile",
        Destroy => "destroy",
        DealDamage => "deal damage to",
        Tap => "tap",
        Untap => "untap",
        Fight => "fight",
        GainControl => "gain control of",
        PutCounters => "put counters on",
        ChangeZone { To.Zone: "Hand" } => "return to hand",
        ChangeZone { To.Zone: "Library" } => "put into a library",
        ChangeZone { To.Zone: "Battlefield" } => "put onto the battlefield",
        _ => null,
    };

    /// <summary>A word as it reads in a sentence; a run-together kind in words ("ActivatedOrTriggeredAbility": Stifle asked for "an activatedOrTriggeredAbility").</summary>
    static string Lower(string word) => word.Length == 0 ? word
        : string.Concat(word.Select((c, i) => i > 0 && char.IsUpper(c) && char.IsLower(word[i - 1]) ? " " + char.ToLowerInvariant(c) : i == 0 ? char.ToLowerInvariant(c).ToString() : c.ToString()));

    static string Article(string phrase) => "aeiou".Contains(char.ToLowerInvariant(phrase[0])) ? "an" : "a";

    static string List(IReadOnlyList<string> parts, string conjunction) => parts.Count switch
    {
        1 => parts[0],
        2 => $"{parts[0]} {conjunction} {parts[1]}",
        _ => string.Join(", ", parts.Take(parts.Count - 1)) + $", {conjunction} {parts[^1]}",
    };
}

using MTGEngine.Core;

namespace MTGDuel.Server.Views;

/// <summary>Why a creature can't block an attacker, in words, for the player who tries it all the same.</summary>
public static class BlockWording
{
    /// <summary>
    /// For each of the defending player's creatures and each attacker, why the block isn't among those offered. A creature that can block
    /// nothing at all has one line of its own, with no attacker.
    /// </summary>
    public static List<BlockRefusal> Refusals(GameState state, ChooseBlockers blockers)
    {
        var legal = blockers.LegalBlocks.ToHashSet();
        if (state is null || legal.Count == 0 || state.Object(legal.First().Blocker)?.Controller is not { } defender)
            return [];
        var attackers = state.Battlefield.Where(x => x.Attacking).ToList();
        List<BlockRefusal> refusals = [];
        foreach (var blocker in state.Battlefield.Where(x => x.Controller == defender))
        {
            var traits = Characteristics.Of(state, blocker);
            if (!traits.IsCreature)
                continue;
            if (Unable(blocker, traits) is { } unable)
                refusals.Add(new BlockRefusal(blocker.Id.Value, null, unable));
            else
                refusals.AddRange(attackers.Where(x => !legal.Contains((blocker.Id, x.Id))).Select(x => new BlockRefusal(blocker.Id.Value, x.Id.Value, Why(state, blocker, traits, x, legal))));
        }
        return refusals;
    }

    static string Name(GameObject x) => x.FaceDown ? "The face-down creature" : x.Card.Name;

    static string Unable(GameObject blocker, Characteristics traits) =>
        blocker.Tapped && !traits.Cant("BlockTapped") ? $"{Name(blocker)} is tapped, so it can't block."
        : traits.Cant("Block") ? $"{Name(blocker)} can't block."
        : null;

    static string Why(GameState state, GameObject blocker, Characteristics able, GameObject attacker, HashSet<(ObjectId Blocker, ObjectId Attacker)> legal)
    {
        var (it, them) = (Name(blocker), Name(attacker));
        var traits = Characteristics.Of(state, attacker);
        bool Has(string keyword) => traits.HasKeyword(keyword);
        if (traits.Cant("BeBlocked") || Has("Unblockable") || Has("CantBeBlocked"))
            return $"{them} can't be blocked.";
        if (Has("Flying") && !able.HasKeyword("Flying") && !able.HasKeyword("Reach"))
            return $"{them} flies. Only a creature with flying or reach can block it.";
        if (Has("Shadow") != able.HasKeyword("Shadow"))
            return Has("Shadow") ? $"{them} has shadow. Only a creature with shadow can block it." : $"{it} has shadow, and can block only creatures with shadow.";
        if (Has("Horsemanship") && !able.HasKeyword("Horsemanship"))
            return $"{them} has horsemanship. Only a creature with horsemanship can block it.";
        if (Has("Fear") && !able.Colors.Contains(Color.Black) && !able.Types.Contains("Artifact"))
            return $"{them} has fear. Only an artifact creature or a black one can block it.";
        if (Has("Intimidate") && !able.Types.Contains("Artifact") && !able.Colors.Overlaps(traits.Colors))
            return $"{them} has intimidate. Only an artifact creature or one that shares a color with it can block it.";
        if (Has("Skulk") && able.Power > traits.Power)
            return $"{them} has skulk. A creature with greater power can't block it.";
        if (Keywords.ProtectedFrom(state, attacker, traits, blocker))
            return $"{them} has protection from what {it} is.";
        foreach (var keyword in traits.Keywords)
            if (Keywords.Landwalk(keyword) is { } land && state.Battlefield.Any(x => x.Controller == blocker.Controller && Characteristics.Of(state, x).Subtypes.Contains(land)))
                return $"{them} has {keyword.ToLowerInvariant()}. It can't be blocked while you control {(land is "Island" ? "an" : "a")} {land}.";
        // What an effect says of it: Raging River's two banks, "can't be blocked except by Walls".
        foreach (var rule in traits.Rules.Where(x => x.Cant == "BeBlocked").Concat(able.Rules.Where(x => x.Cant is "Block" or "BlockOnly")))
            if ((state.Object(rule.Source) ?? state.LastKnownOf(rule.Source)) is { } source)
                return source.Id == attacker.Id ? $"{it} can't block {them}: read what {them} says about being blocked."
                    : source.Id == blocker.Id ? $"{it} can't block {them}: read what {it} says about blocking."
                    : $"{it} can't block {them}, because of {Name(source)}.";
        if (Has("Menace"))
            return $"{them} has menace. It takes two creatures to block it, and you don't have two that can.";
        return $"{it} can't block {them}.";
    }
}

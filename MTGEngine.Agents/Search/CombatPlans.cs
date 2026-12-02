using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A handful of sensible ways to attack or block, for a search to try. Copies of the game can't be made during combat,
/// but the player choosing an action just before attackers (or blockers) are declared can try "pass, then attack (or
/// block) like this" as separate candidates, and keep the plan that does best for when the declaration comes.
/// Which creatures could attack or block is judged roughly here (tapped, summoning sick, defender, flying against
/// flying or reach); a plan is cut down to what's legal when it's used.
/// </summary>
public static class CombatPlans
{
    const int MaxPlans = 8;

    /// <summary>Attack plans for <paramref name="me"/>: none, all, those safe from the blockers, the evasive ones, and every subset of up to three attackers.</summary>
    public static List<ImmutableHashSet<ObjectId>> Attacks(GameState state, PlayerId me)
    {
        var attackers = state.Battlefield
            .Where(x => x.Controller == me && !x.Tapped)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => x.Traits.IsCreature && !x.Traits.HasKeyword("Defender") && !x.Traits.Cant("Attack") && (!x.Object.EnteredThisTurn || x.Traits.HasKeyword("Haste")))
            .ToList();
        if (attackers.Count == 0)
            return [];
        var blockers = state.Battlefield
            .Where(x => x.Controller != me && !x.Tapped)
            .Select(x => Characteristics.Of(state, x))
            .Where(x => x.IsCreature && !x.Cant("Block"))
            .ToList();
        var biggest = blockers.Count == 0 ? -1 : blockers.Max(x => x.Power);
        bool Evasive(Characteristics a) =>
            Unblockable(a) || a.HasKeyword("Flying") && blockers.All(b => !b.HasKeyword("Flying") && !b.HasKeyword("Reach"));

        List<IEnumerable<ObjectId>> plans =
        [
            [],
            attackers.Select(x => x.Object.Id),
            attackers.Where(x => Evasive(x.Traits) || x.Traits.Toughness > biggest).Select(x => x.Object.Id),
            attackers.Where(x => Evasive(x.Traits)).Select(x => x.Object.Id),
        ];
        if (attackers.Count <= 3)
            for (var mask = 1; mask < 1 << attackers.Count; mask++)
                plans.Add(attackers.Where((_, i) => (mask & (1 << i)) != 0).Select(x => x.Object.Id));
        return Distinct(plans.Select(x => x.ToImmutableHashSet()));
    }

    /// <summary>
    /// Block plans for <paramref name="me"/> against the creatures attacking now: none; blocks that survive or trade up;
    /// a block that kills each attacker it can; and, when the attack would otherwise be lethal, chump blocks on the
    /// biggest attackers with the least valuable creatures.
    /// </summary>
    public static List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> Blocks(GameState state, PlayerId me)
    {
        var attackers = state.Battlefield.Where(x => x.Attacking && x.Controller != me)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature)
            .OrderByDescending(x => x.Traits.Power).ToList();
        var blockers = state.Battlefield.Where(x => x.Controller == me && !x.Tapped)
            .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature && !x.Traits.Cant("Block"))
            .Select(x => (x.Object, x.Traits, Value: EvaluationTerms.CreatureValue(x.Object, x.Traits))).ToList();
        if (attackers.Count == 0 || blockers.Count == 0)
            return [];
        static bool CanBlock(Characteristics blocker, Characteristics attacker) =>
            !Unblockable(attacker) && (!attacker.HasKeyword("Flying") || blocker.HasKeyword("Flying") || blocker.HasKeyword("Reach"));
        static bool Kills(Characteristics by, Characteristics victim) => by.HasKeyword("Deathtouch") && by.Power > 0 || by.Power >= victim.Toughness;

        List<(ObjectId, ObjectId)> Assign(Func<(GameObject Object, Characteristics Traits), (GameObject Object, Characteristics Traits, double Value), bool> fits, bool cheapestFirst = true)
        {
            var used = new HashSet<ObjectId>();
            List<(ObjectId, ObjectId)> blocks = [];
            foreach (var attacker in attackers)
            {
                var pick = blockers.Where(b => !used.Contains(b.Object.Id) && CanBlock(b.Traits, attacker.Traits) && fits(attacker, b))
                    .OrderBy(b => cheapestFirst ? b.Value : -b.Value).Select(b => b.Object.Id).Cast<ObjectId?>().FirstOrDefault();
                if (pick is { } blocker)
                {
                    used.Add(blocker);
                    blocks.Add((blocker, attacker.Object.Id));
                }
            }
            return blocks;
        }

        var attackerValue = attackers.ToDictionary(x => x.Object.Id, x => EvaluationTerms.CreatureValue(x.Object, x.Traits));
        List<List<(ObjectId, ObjectId)>> plans =
        [
            [],
            // Survives the block, or kills an attacker worth at least as much.
            Assign((a, b) => !Kills(a.Traits, b.Traits) || Kills(b.Traits, a.Traits) && b.Value <= attackerValue[a.Object.Id]),
            // Kills the attacker, whatever happens to the blocker.
            Assign((a, b) => Kills(b.Traits, a.Traits)),
        ];
        var incoming = attackers.Sum(x => Math.Max(0, x.Traits.Power) * (x.Traits.HasKeyword("DoubleStrike") ? 2 : 1));
        if (incoming >= state.Player(me).Life)
            plans.Add(Assign((_, _) => true));
        return Distinct(plans.Select(x => x.ToImmutableList()));
    }

    static bool Unblockable(Characteristics creature) =>
        creature.HasKeyword("Unblockable") || creature.HasKeyword("CantBeBlocked") || creature.HasKeyword("Shadow") || creature.Cant("BeBlocked");

    static List<ImmutableHashSet<ObjectId>> Distinct(IEnumerable<ImmutableHashSet<ObjectId>> plans)
    {
        List<ImmutableHashSet<ObjectId>> distinct = [];
        foreach (var plan in plans)
            if (!distinct.Any(x => x.SetEquals(plan)) && distinct.Count < MaxPlans)
                distinct.Add(plan);
        return distinct;
    }

    static List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> Distinct(IEnumerable<ImmutableList<(ObjectId, ObjectId)>> plans)
    {
        List<ImmutableList<(ObjectId, ObjectId)>> distinct = [];
        foreach (var plan in plans)
            if (!distinct.Any(x => x.ToHashSet().SetEquals(plan)) && distinct.Count < MaxPlans)
                distinct.Add(plan);
        return distinct;
    }
}

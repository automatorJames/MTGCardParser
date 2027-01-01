using System.Collections.Immutable;

namespace MTGEngine.Core;

/// <summary>
/// Banding and "bands with other …" (702.22): attackers form a band if their controller likes, a band is blocked as a group (<see cref="DeclareBlockers"/>),
/// and the combat damage of a creature that blocks such creatures, or is blocked by them, is divided by their controller rather than its own.
/// </summary>
public sealed partial class Game
{
    /// <summary>The keyword "bands with other legendary creatures" (Mountain Stronghold).</summary>
    public const string BandsWithOtherLegendary = "BandsWithOtherLegendaryCreatures";

    /// <summary>The keyword "bands with other creatures named [name]", the name's words run together after it (Master of the Hunt).</summary>
    public const string BandsWithOtherNamed = "BandsWithOtherNamed";

    /// <summary>
    /// The attackers that can attack as one band do if their controller says so: all with banding and up to one without it (the strongest, whose
    /// damage the band then shields), or the legendary ones, or those so named. All of a band attack the same player or permanent.
    /// </summary>
    void FormBand(ImmutableList<ObjectId> attackers, PlayerId player)
    {
        if (attackers.Count < 2 || BandOf(attackers) is not { Count: >= 2 } members)
            return;
        var names = members.Select(id => State.Object(id).Card.Name).ToList();
        if (Decide(new YesNo(player, $"Have {string.Join(", ", names.Take(names.Count - 1))} and {names[^1]} attack as one band?")).Yes)
            Emit(new BandFormed(members));
    }

    ImmutableList<ObjectId> BandOf(ImmutableList<ObjectId> attackers)
    {
        foreach (var beside in attackers.Select(State.Object).Where(x => x is not null).GroupBy(x => AttackTargetOf(State, x)).Where(x => x.Count() > 1))
        {
            var seen = beside.Select(x => (x.Id, Traits: Characteristics.Of(State, x))).ToList();
            var banding = seen.Where(x => x.Traits.HasKeyword("Banding")).ToList();
            if (banding.Count > 0)
                return [.. banding.Concat(seen.Except(banding).OrderByDescending(x => x.Traits.Power).Take(1)).Select(x => x.Id)];
            if (BandsWithOthers(seen.Select(x => (x.Id, x.Traits))) is { Count: > 0 } others)
                return others;
        }
        return null;
    }

    /// <summary>"Bands with other legendary creatures", "… creatures named Wolves of the Hunt": of these creatures, one that has it and the others it bands with; none without both.</summary>
    ImmutableList<ObjectId> BandsWithOthers(IEnumerable<(ObjectId Id, Characteristics Traits)> creatures)
    {
        var all = creatures.ToList();
        if (all.Where(x => x.Traits.Supertypes.Contains("Legendary")).ToList() is { Count: >= 2 } legends && legends.Any(x => x.Traits.HasKeyword(BandsWithOtherLegendary)))
            return [.. legends.Select(x => x.Id)];
        foreach (var named in all.SelectMany(x => x.Traits.Keywords).Where(x => x.StartsWith(BandsWithOtherNamed, StringComparison.Ordinal)).Distinct())
            if (all.Where(x => BandsWithOtherNamed + CardDefinition.Normalize(State.Object(x.Id).Card.Name) == named).ToList() is { Count: >= 2 } namesakes && namesakes.Any(x => x.Traits.HasKeyword(named)))
                return [.. namesakes.Select(x => x.Id)];
        return [];
    }

    /// <summary>Whether these creatures, fighting one creature together, have its combat damage divided by their own controller (702.22j-k).</summary>
    bool DividedByTheBanded(IReadOnlyList<GameObject> fighting) =>
        fighting.Select(x => (x.Id, Characteristics.Of(State, x))).ToList() is var seen
        && (seen.Any(x => x.Item2.HasKeyword("Banding")) || BandsWithOthers(seen).Count > 0);

    /// <summary>
    /// The combat damage of a creature in a fight with these, as their controller divides it among them: all of it, whatever is lethal to whom. What an
    /// agent with no opinion answers saves the most: all to one it doesn't kill, else to each less than kills it and the rest to the least of them.
    /// </summary>
    List<(ObjectId, TargetRef, int)> DividedAmongTheBanded(GameObject from, IReadOnlyList<GameObject> among, int damage)
    {
        if (among.Count == 1)
            return [(from.Id, TargetRef.Of(among[0].Id), damage)];
        var deathtouch = Characteristics.Of(State, from).HasKeyword("Deathtouch");
        var seen = among.Select(x => Characteristics.Of(State, x)).ToList();
        var lethal = among.Select((x, i) => Math.Max(1, Math.Min(LethalThreshold(seen[i]) - x.Damage, deathtouch ? 1 : int.MaxValue))).ToList();
        var bears = lethal.Select((x, i) => seen[i].HasKeyword("Indestructible") ? damage : x - 1).ToList();
        var plan = new int[among.Count];
        if (bears.FindIndex(x => x >= damage) is >= 0 and var sturdy)
            plan[sturdy] = damage;
        else
        {
            var left = damage;
            for (var i = 0; i < plan.Length; i++)
                left -= plan[i] = Math.Min(left, bears[i]);
            plan[Enumerable.Range(0, plan.Length).MinBy(i => Math.Max(0, seen[i].Power) + Math.Max(0, seen[i].Toughness))] += left;
        }
        var asked = new DivideDamage(among[0].Controller, $"Divide {from.Card.Name}'s {damage} damage among {(from.Attacking ? "the creatures blocking it" : "the creatures it blocks")}",
            from.Id, damage, [.. among.Select((x, i) => new DamageShare(x.Id, lethal[i], plan[i]))]);
        return [.. asked.Divided(Decide(asked)).Select((x, i) => (from.Id, TargetRef.Of(among[i].Id), x)).Where(x => x.Item3 > 0)];
    }
}

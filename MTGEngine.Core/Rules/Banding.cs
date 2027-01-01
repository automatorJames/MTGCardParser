using System.Collections.Immutable;

namespace MTGEngine.Core;

/// <summary>
/// Banding and "bands with other …" (702.22): attackers form the bands their controller likes, a band is blocked as a group (<see cref="DeclareBlockers"/>),
/// and the combat damage of a creature that blocks such creatures, or is blocked by them, is divided by their controller rather than its own.
/// </summary>
public sealed partial class Game
{
    /// <summary>The keyword "bands with other legendary creatures" (Mountain Stronghold).</summary>
    public const string BandsWithOtherLegendary = "BandsWithOtherLegendaryCreatures";

    /// <summary>The keyword "bands with other creatures named [name]", the name's words run together after it (Master of the Hunt).</summary>
    public const string BandsWithOtherNamed = "BandsWithOtherNamed";

    /// <summary>How the question for the members of a band begins.</summary>
    public const string BandPrompt = "Pick creatures to attack as one band, or none: ";

    /// <summary>
    /// The bands the attackers' controller makes of them (702.22c), one asked for after another while what is left can make one: any number with banding
    /// and up to one without it, or some of a kind with "bands with other" of it among them. All of a band attack the same player or permanent.
    /// </summary>
    void FormBands(ImmutableList<ObjectId> attackers, PlayerId player)
    {
        foreach (var beside in attackers.Where(x => State.Object(x) is not null).GroupBy(x => AttackTargetOf(State, State.Object(x))).ToList())
        {
            var left = beside.ToImmutableList();
            var among = beside.Key?.Object is { } attacked && State.Object(attacked) is { } defended ? $" (attacking {defended.Card.Name})" : "";
            while (Bandable(State, left) is ({ Count: >= 2 } able, var which))
            {
                var suggested = BestBand(State, able).Select(TargetRef.Of).ToImmutableList();
                var asked = new ChooseTargets(player, $"{BandPrompt}{which}{among}", [.. able.Select(TargetRef.Of)], 0, able.Count) { Suggested = suggested };
                var picked = (Decide(asked).Targets ?? []).Where(asked.Candidates.Contains).Select(x => x.Object.Value).Distinct().ToImmutableList();
                // (Of picks that make no band, the best one there is among them.)
                if ((NoBand(State, picked) is null ? picked : BestBand(State, picked)) is not { Count: >= 2 } members)
                    break;
                Emit(new BandFormed(members));
                left = left.RemoveAll(members.Contains);
            }
        }
    }

    /// <summary>Of attackers beside each other, those that can be in a band, and the words for who may be in one together; none where no band can be made.</summary>
    static (ImmutableList<ObjectId> Able, string Which) Bandable(GameState state, ImmutableList<ObjectId> attackers)
    {
        var seen = attackers.Select(x => (Id: x, Traits: Characteristics.Of(state, state.Object(x)))).ToList();
        var others = BandsWithOthers(state, seen).ToList();
        List<string> which = [.. others.Select(x => x.Which)];
        if (seen.Count < 2 || !seen.Any(x => x.Traits.HasKeyword("Banding")))
            return ([.. attackers.Where(x => others.Any(y => y.Members.Contains(x)))], string.Join("; or ", which));
        return (attackers, string.Join("; or ", which.Prepend("any number of creatures with banding and up to one without")));
    }

    /// <summary>Why these can't be a band, in words; null where they can.</summary>
    public static string NoBand(GameState state, IReadOnlyList<ObjectId> members)
    {
        if (members.Count < 2)
            return "a band is two creatures or more";
        var seen = members.Select(x => (Id: x, Traits: Characteristics.Of(state, state.Object(x)))).ToList();
        var without = seen.Count(x => !x.Traits.HasKeyword("Banding"));
        if (without <= 1 || BandsWithOthers(state, seen).Any(x => x.Members.Count == members.Count))
            return null;
        return without == members.Count ? "these don't band with each other" : "no more than one without banding";
    }

    /// <summary>What an agent with no opinion makes of these: all with banding and the strongest without it, whose damage the band then shields; else all of one kind that band with each other.</summary>
    static ImmutableList<ObjectId> BestBand(GameState state, IReadOnlyList<ObjectId> creatures)
    {
        var seen = creatures.Select(x => (Id: x, Traits: Characteristics.Of(state, state.Object(x)))).ToList();
        var banding = seen.Where(x => x.Traits.HasKeyword("Banding")).ToList();
        return banding.Count > 0 ? [.. banding.Concat(seen.Except(banding).OrderByDescending(x => x.Traits.Power).Take(1)).Select(x => x.Id)]
            : BandsWithOthers(state, seen).FirstOrDefault().Members ?? [];
    }

    /// <summary>"Bands with other legendary creatures", "… creatures named Wolves of the Hunt": of these creatures, each kind of which one has it, with all the others it bands with.</summary>
    static IEnumerable<(ImmutableList<ObjectId> Members, string Which)> BandsWithOthers(GameState state, IReadOnlyList<(ObjectId Id, Characteristics Traits)> creatures)
    {
        if (creatures.Where(x => x.Traits.Supertypes.Contains("Legendary")).ToList() is { Count: >= 2 } legends && legends.Any(x => x.Traits.HasKeyword(BandsWithOtherLegendary)))
            yield return ([.. legends.Select(x => x.Id)], "legendary creatures, one that bands with other legendary creatures among them");
        foreach (var named in creatures.SelectMany(x => x.Traits.Keywords).Where(x => x.StartsWith(BandsWithOtherNamed, StringComparison.Ordinal)).Distinct())
            if (creatures.Where(x => BandsWithOtherNamed + CardDefinition.Normalize(state.Object(x.Id).Card.Name) == named).ToList() is { Count: >= 2 } namesakes && namesakes.Any(x => x.Traits.HasKeyword(named)))
                yield return ([.. namesakes.Select(x => x.Id)], $"creatures named {state.Object(namesakes[0].Id).Card.Name}, one that bands with the others among them");
    }

    /// <summary>Whether these creatures, fighting one creature together, have its combat damage divided by their own controller (702.22j-k).</summary>
    bool DividedByTheBanded(IReadOnlyList<GameObject> fighting) =>
        fighting.Select(x => (x.Id, Characteristics.Of(State, x))).ToList() is var seen
        && (seen.Any(x => x.Item2.HasKeyword("Banding")) || BandsWithOthers(State, seen).Any());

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

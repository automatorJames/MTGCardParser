namespace MTGEngine.Core;

/// <summary>
/// The legend rule: a player who controls two or more legendary permanents with the same name chooses one of them, and
/// the rest are put into their owners' graveyards. A state-based action, so nothing is destroyed or sacrificed.
/// </summary>
public sealed partial class Game
{
    /// <summary>
    /// The world rule (704.5m): with two or more world permanents on the battlefield, all but the one that has been a world
    /// permanent for the shortest time go to their owners' graveyards — all of them, where that's a tie.
    /// </summary>
    bool WorldRule()
    {
        var worlds = State.Battlefield.Where(x => !x.PhasedOut && Characteristics.Of(State, x).Supertypes?.Contains("World") == true).ToList();
        if (worlds.Count < 2)
            return false;
        var newest = worlds.Max(x => x.Timestamp);
        var kept = worlds.Count(x => x.Timestamp == newest) == 1 ? worlds.Single(x => x.Timestamp == newest).Id : (ObjectId?)null;
        foreach (var world in worlds.Where(x => x.Id != kept))
            MoveToZone(world.Id, Zone.Graveyard);
        return true;
    }

    /// <summary>"The 'legend rule' doesn't apply to permanents you control this turn" (Hall of Echoes): held on the player.</summary>
    public const string NoLegendRule = "NoLegendRule";

    /// <summary>Applies the legend rule for each player; whether anything left the battlefield.</summary>
    bool LegendRule()
    {
        var exempt = LegendRuleExempt();
        var changed = false;
        foreach (var player in State.PlayersInGame.Where(p => !Barred(p, NoLegendRule)).ToList())
        {
            var namesakes = State.Battlefield
                .Where(x => x.Controller == player && !x.FaceDown && !x.PhasedOut && !exempt.Contains(x.Id) && Characteristics.Of(State, x).Supertypes?.Contains("Legendary") == true)
                // (By the name it has now: "named legitimate businessperson". A name it has besides its own is a nonlegendary card's.)
                .Select(x => Characteristics.AsCopied(State, x))
                .Where(x => Filters.NamesOf(x).Count > 0)
                .GroupBy(x => Filters.NamesOf(x)[0], StringComparer.OrdinalIgnoreCase)
                .Where(x => x.Count() > 1)
                .Select(x => x.Select(o => TargetRef.Of(o.Id)).ToImmutableList())
                .ToList();
            foreach (var group in namesakes)
            {
                var kept = Decide(new ChooseTargets(player, "Legend rule: keep one", group, 1, 1)).FirstOffered(group, group[0]);
                foreach (var other in group.Where(x => x != kept))
                    MoveToZone(other.Object.Value, Zone.Graveyard);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>
    /// "If you control another role on it, put that one into the graveyard": of the roles one player controls on one
    /// permanent, all but the newest are put into their owners' graveyards. A state-based action; whether anything went.
    /// </summary>
    bool RoleRule()
    {
        var older = State.Battlefield
            .Where(x => x.AttachedTo is not null && !x.FaceDown && x.Card.Subtypes.Contains("Role"))
            .GroupBy(x => (x.AttachedTo, x.Controller))
            .SelectMany(x => x.OrderByDescending(role => role.Id.Value).Skip(1))
            .Select(x => x.Id)
            .ToList();
        foreach (var role in older)
            MoveToZone(role, Zone.Graveyard);
        return older.Count > 0;
    }

    /// <summary>The permanents a standing "the legend rule doesn't apply" covers.</summary>
    HashSet<ObjectId> LegendRuleExempt()
    {
        HashSet<ObjectId> exempt = [];
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            foreach (var step in effect is Sequence sequence ? sequence.Steps : [effect])
            {
                if (step is not LegendRuleOff off)
                    continue;
                var covered = off.Objects is null
                    ? State.Battlefield.Select(x => x.Id).ToList()
                    : Resolver.Objects(off.Objects, EffectContext.Snapshot(State, source.Controller, source.Id)).ToList();
                // "If there are exactly two permanents named this on the battlefield, the legend rule doesn't apply to them."
                if (off.Exactly is { } exactly && covered.Count != exactly)
                    continue;
                exempt.UnionWith(covered);
            }
        return exempt;
    }
}

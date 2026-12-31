namespace MTGEngine.Core;

/// <summary>
/// Mana its player doesn't lose as steps and phases end, until the end of a turn or (<paramref name="Combat"/>) of the combat: "until end of
/// turn, you don't lose this mana". What else is in the pool empties as ever.
/// </summary>
public sealed record KeptMana(ManaPool Pool, ImmutableList<RestrictedMana> Restricted, int UntilTurn, bool Combat = false);

public sealed partial class Game
{
    /// <summary>"Until end of turn, you don't lose this mana as steps and phases end": the mana the spell or ability resolving has made <paramref name="player"/>.</summary>
    internal void KeepManaMade(PlayerId player, bool combat)
    {
        var made = ManaPool.Empty;
        List<RestrictedMana> restricted = [];
        for (var i = _log.Count - 1; i >= 0 && _log[i] is not (ResolutionBegan or StepBegan or TurnBegan); i--)
            if (_log[i] is ManaAdded added && added.Player == player)
                made = added.Color is { } color ? made.Add(color, added.Amount) : made.AddColorless(added.Amount);
            else if (_log[i] is ManaRestricted { Mana: { } mana } held && held.Player == player)
                restricted.Add(mana);
        // (Mana that may be spent only on some things came into the pool first.)
        foreach (var mana in restricted)
            made = mana.Color is { } color ? made.Add(color, -mana.Amount) : made.AddColorless(-mana.Amount);
        Emit(new ManaKept(player, State.Turn, combat, made, restricted.ToImmutableList()));
    }

    /// <summary>The part of a player's mana that lasts beyond the step now ending.</summary>
    (ManaPool Pool, ImmutableList<RestrictedMana> Restricted) LastingMana(PlayerState player)
    {
        var kept = player.KeptManaList.Where(x => x.UntilTurn == State.Turn && !(x.Combat && State.Step >= Step.EndCombat)).ToList();
        if (kept.Count == 0)
            return (ManaPool.Empty, []);
        var pool = ManaPool.Empty.AddColorless(Math.Min(player.Pool.Colorless, kept.Sum(x => x.Pool.Colorless)));
        foreach (var color in Colors.All)
            if (Math.Min(player.Pool.Of(color), kept.Sum(x => x.Pool.Of(color))) is > 0 and var lasts)
                pool = pool.Add(color, lasts);
        return (pool, player.RestrictedList.Where(x => kept.Any(k => k.Restricted.Any(r => r.Source == x.Source && r.Color == x.Color && r.Restriction.Equals(x.Restriction)))).ToImmutableList());
    }

    /// <summary>
    /// What a player has kept once their pool is <paramref name="pool"/>: no more than is there. What isn't kept is spent first, and what
    /// lasts only the combat before what lasts the turn, as the player would.
    /// </summary>
    internal static ImmutableList<KeptMana> StillKept(ImmutableList<KeptMana> kept, ManaPool pool)
    {
        if (kept is not { Count: > 0 })
            return null;
        List<KeptMana> still = [];
        foreach (var one in kept.OrderBy(x => x.Combat))
        {
            var there = ManaPool.Empty.AddColorless(Math.Min(one.Pool.Colorless, pool.Colorless - still.Sum(x => x.Pool.Colorless)));
            foreach (var color in Colors.All)
                if (Math.Min(one.Pool.Of(color), pool.Of(color) - still.Sum(x => x.Pool.Of(color))) is > 0 and var left)
                    there = there.Add(color, left);
            if (!there.IsEmpty || one.Restricted.Count > 0)
                still.Add(one with { Pool = there });
        }
        return still.Count > 0 ? still.ToImmutableList() : null;
    }
}

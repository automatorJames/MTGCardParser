namespace MTGWorld.Server;

/// <summary>
/// Whoever stands at a place of their own (a guard, a town's attacker, the first cub) is beaten once and for all. The page remembers
/// that, but a page closed on "You won" remembers it from before: so it is told here who has been beaten already, and nobody is paid for twice.
/// </summary>
/// <remarks>Those another module knows by a key are its own affair, and what lives in a dungeon is there again each time one goes down.</remarks>
public sealed class OnceModule(WorldStore store) : IWorldModule
{
    public string Key => "once";

    static IReadOnlyList<string> Beaten(Work w, int player, string place = null) => w.Query<string>("""
        select distinct json_value(d.Detail, '$.place') from WorldDeed d
        where d.PlayerId = @player and d.Kind = 'duel' and json_value(d.Detail, '$.won') = 'true' and json_value(d.Detail, '$.key') is null and json_value(d.Detail, '$.place') is not null
            and (@place is null or json_value(d.Detail, '$.place') = @place) and json_value(d.Detail, '$.kind') <> @guardian
            and not exists (select 1 from WorldDungeon x where x.PlayerId = @player and json_value(d.Detail, '$.place') like x.[Key] + '/%')
        """, new { player, place, guardian = Balance.Guardian });

    public object View(int player) => store.Together(w => Beaten(w, player)) is { Count: > 0 } all ? all : null;

    /// <summary>Refuses a second duel with one who has been beaten, and otherwise knows nobody.</summary>
    public Challenge Meet(int player, Challenge with) =>
        with.Place is { Length: > 0 } place && store.Together(w => Beaten(w, player, place)).Count > 0 ? throw new RefusedException("You have beaten that one already. It has nothing left to stake.") : null;
}

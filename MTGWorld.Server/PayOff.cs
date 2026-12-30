using System.Text.Json;

namespace MTGWorld.Server;

/// <summary>What it costs to walk away from a duel before it has begun, and how often the player has done so within the last day of the game's: the price goes by that.</summary>
public sealed record PayOffView(int Price, int Times);

/// <summary>
/// A duel met on the road can be bought off instead of played: the match is done away with, nobody's card changes hands, and it is a deed
/// "payoff". The first of a day costs a little less than winning that duel would have paid, and each after it half of that more, so
/// that two bought off have cost more than two won bring in. Only what one can't help meeting can be bought off: no guardian, no
/// dungeon's creature, nor anyone a module knows by a key (bounties, the Duelists' Hall), whom one goes looking for; and the little ones of
/// the first minutes needn't be.
/// </summary>
public static class PayOff
{
    /// <summary>By strength, from 1 to 5.</summary>
    static readonly int[] First = [16, 24, 36, 50, 72];

    /// <summary>A day of the game's, by the server's clock.</summary>
    static readonly TimeSpan Day = TimeSpan.FromMinutes(Stores.Day);

    /// <summary>The price against someone so strong, for whoever has paid so often already that day.</summary>
    public static int Price(int strength, int times) => First[Math.Clamp(strength, 1, 5) - 1] * (2 + times) / 2;

    sealed record Row(string Rival, string Detail, DateTime At);

    /// <summary>What it costs to be let off a duel, or null if that can't be done. It goes by when the duel was asked for, so that it is what the player was told.</summary>
    public static PayOffView For(Work w, int player, int ante)
    {
        if (w.Single<Row>("select Rival, Detail, At from WorldAnte where AnteId = @ante and PlayerId = @player and Won is null and MatchId is not null", new { player, ante }) is not { Detail: not null } row
            || JsonSerializer.Deserialize<Staked>(row.Detail, WorldStore.Json) is not { Key: null, Kind: null or Balance.Road } staked
            || Young.Of(row.Rival) is not null || staked.Place is { } place && (place.StartsWith("dungeon/") || place.StartsWith("castle/")))
            return null;
        var times = w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'payoff' and At > @from", new { player, from = row.At - Day });
        return new(Math.Max(1, Price(PayModule.Strength(w, player, row.Rival, null, staked.Strength), times) * (100 - Gear.On(w, player).PayOff) / 100), times);
    }

    /// <summary>Pays for it, once. The match it was to be played on is no longer for anything.</summary>
    public static void Settle(Work w, int player, int ante)
    {
        var price = For(w, player, ante)?.Price ?? throw new RefusedException("There is no paying your way out of this one.");
        var row = w.Single<Row>("update WorldAnte set MatchId = null output inserted.Rival, inserted.Detail, inserted.At where AnteId = @ante and PlayerId = @player and Won is null and MatchId is not null", new { player, ante })
            ?? throw new RefusedException("That duel is over already.");
        var staked = JsonSerializer.Deserialize<Staked>(row.Detail, WorldStore.Json);
        w.Coins(player, -price);
        w.Note(player, "payoff", null, null, 0, -price);
        w.Deed(player, "payoff", row.Rival, price, new { ante, foe = staked.Foe, strength = staked.Strength, place = staked.Place });
    }
}

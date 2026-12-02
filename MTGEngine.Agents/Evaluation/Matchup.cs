using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// Who's the beatdown (Mike Flores, 1999): in a matchup the faster deck should race and the slower one should trade and
/// outlast. A deck's speed here is its curve, the average mana value of the nonland cards its player owns, and a player's
/// role is how much lower their curve is than the opponents': +1 the beatdown, −1 the control, 0 a mirror.
/// </summary>
public static class Matchup
{
    /// <summary>The curve difference that makes a role whole: half a mana.</summary>
    public const double Spread = 0.5;

    /// <summary>The average mana value of the nonland cards the player owns (tokens left out), wherever they are.</summary>
    public static double Curve(GameState state, PlayerId player)
    {
        var total = 0;
        var count = 0;
        foreach (var obj in state.Objects.Values)
            if (obj.Owner == player && !obj.Card.IsLand && !obj.IsToken)
            {
                total += obj.Card.ManaCost.ManaValue;
                count++;
            }
        return count == 0 ? 0 : total / (double)count;
    }

    /// <summary>The player's role, from −1 (the slower deck: control) through 0 (a mirror) to +1 (the faster: beatdown).</summary>
    public static double Role(GameState state, PlayerId player)
    {
        var opponents = state.OpponentsOf(player).ToList();
        if (opponents.Count == 0)
            return 0;
        var theirs = opponents.Average(x => Curve(state, x));
        return Math.Clamp((theirs - Curve(state, player)) / Spread, -1, 1);
    }
}

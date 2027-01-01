using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>"Unless they pay {1} before that step" (Nafs Asp, Quenchable Fire): paid at the last priority before it, the mana free for other things until then; at once where it would kill.</summary>
public static class PaysBeforehand
{
    /// <summary>The payment to make now, if one of <paramref name="action"/>'s options is such.</summary>
    public static int? Due(GameState state, ChooseAction action) =>
        action.Options.FindIndex(x => x is PayBeforehand pay && (Game.LastChanceToPay(state, pay) || Kills(state, action.Player, pay))) is >= 0 and var due ? due : null;

    static bool Kills(GameState state, PlayerId me, PayBeforehand pay) =>
        Game.PaidOff(state, pay) is { Struck.IsPlayer: true, Otherwise: var otherwise } && otherwise switch
        {
            LoseLife { Amount: Fixed lost } => lost.Value >= state.Player(me).Life,
            DealDamage { Portions: [{ Amount: Fixed dealt }] } => dealt.Value >= state.Player(me).Life,
            PutCounters { Counters: { Kind: "poison", Count: Fixed more } } => state.Player(me).Poison + more.Value >= 10,
            _ => false,
        };
}

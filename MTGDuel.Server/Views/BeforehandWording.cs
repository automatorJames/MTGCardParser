using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Views;

/// <summary>"Unless they pay {1} before that step", as the button that pays it: what it costs, for which card, and what comes when otherwise.</summary>
public static class BeforehandWording
{
    /// <summary>"Pay {1} for Nafs Asp (else you lose 1 life at your next draw step)".</summary>
    public static string Text(GameState state, PayBeforehand pay)
    {
        var name = pay.Source is { } source ? (state.Object(source) ?? state.LastKnownOf(source))?.Card.Name : null;
        var offer = name is null ? $"Pay {pay.Cost}" : $"Pay {pay.Cost} for {name}";
        if (Game.PaidOff(state, pay) is not { Otherwise: var effect, Step: var step, Whose: var whose, Struck: var struck })
            return offer;
        var otherwise = effect switch
        {
            LoseLife { Amount: Fixed lost } => $"you lose {lost.Value} life",
            DealDamage { Portions: [{ Amount: Fixed dealt }] } => $"{dealt.Value} damage to {(struck?.Object is { } hit ? state.Object(hit)?.Card.Name ?? "it" : "you")}",
            PutCounters { Counters: { Count: Fixed { Value: var more }, Kind: var kind } } => more == 1 ? $"you get a {kind} counter" : $"you get {more} {kind} counters",
            _ => null,
        };
        // (Whoever pays has priority as this is asked.)
        return otherwise is null ? offer : $"{offer} (else {otherwise} at {(whose == state.Priority ? "your" : "your opponent's")} next {StepNames.InWords(step).ToLowerInvariant()})";
    }
}

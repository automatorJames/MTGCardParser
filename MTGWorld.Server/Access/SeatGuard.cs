using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Logs;

namespace MTGWorld.Server;

/// <summary>
/// The duel hub is the duel server's, where everybody may do everything, down to having the debug assistant started, which runs as this computer's
/// owner. Here one has only what the game's own page asks for, and only of a match of one's own.
/// </summary>
public sealed class SeatGuard(WorldStore store, Accounts accounts) : IHubFilter
{
    static readonly HashSet<string> Offered =
    [
        nameof(DuelHub.JoinSeat), nameof(DuelHub.LeaveSeat), nameof(DuelHub.Answer), nameof(DuelHub.SetStops), nameof(DuelHub.SetPassMode), nameof(DuelHub.RequestStop), nameof(DuelHub.Concede),
        nameof(DuelHub.SetRevealAll), nameof(DuelHub.Undo), nameof(DuelHub.Redo), nameof(DuelHub.Reorder), nameof(DuelHub.Autoplay), nameof(DuelHub.SetAutoplayPause), nameof(DuelHub.EndAs),
        nameof(DuelHub.SubmitDeck), nameof(DuelHub.LeaveMatch), nameof(DuelHub.SaveAndLeave), nameof(DuelHub.ReportBug), nameof(DuelHub.NextCards),
    ];

    static readonly object Theirs = new();

    public async ValueTask<object> InvokeMethodAsync(HubInvocationContext call, Func<HubInvocationContext, ValueTask<object>> next)
    {
        if (!Offered.Contains(call.HubMethodName))
            throw new HubException("That isn\u2019t offered here.");
        var who = Visitor.Of(call.Context.User);
        // The connection was let in once, and may outlast the account.
        if (!accounts.Still(who))
        {
            call.Context.Abort();
            throw new HubException("You can\u2019t play here any more.");
        }
        if (call.HubMethodArguments.FirstOrDefault() is not string match || !Has(call.Context, who, match))
            throw new HubException("There is no such match.");
        // Whoever reads the reports is to know which are the owner's own words.
        if (call.HubMethodArguments is [_, _, BugReportInput report] && !who.IsOwner)
            call = new HubInvocationContext(call.Context, call.ServiceProvider, call.Hub, call.HubMethod, [call.HubMethodArguments[0], call.HubMethodArguments[1], report with { Description = Signed(who, report.Description) }]);
        if (call.HubMethodName == nameof(DuelHub.JoinSeat))
            store.Sit(match);
        return await next(call);
    }

    /// <summary>A report from outside, marked as such.</summary>
    public static string Signed(Visitor who, string text) => who.IsOwner ? text : $"[From a visitor, {who.Name}]\n{text}";

    /// <summary>Asked once for each connection: a match that is over may be nobody's any more by the time they get up from it.</summary>
    bool Has(HubCallerContext connection, Visitor who, string match)
    {
        if (!connection.Items.TryGetValue(Theirs, out var there))
            connection.Items[Theirs] = there = new HashSet<string>();
        var known = (HashSet<string>)there;
        if (known.Contains(match))
            return true;
        if (store.Whose(match) is not { } player || !store.Owns(who, player))
            return false;
        known.Add(match);
        return true;
    }
}

using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>Pay {2} to ignore <paramref name="Source"/>'s "players can't search libraries" until end of turn: a special action, any time its player has priority.</summary>
public sealed record IgnoreSearchTax(ObjectId Source) : LegalAction { public override string ToString() => $"pay {{2}} to ignore {Source} until end of turn"; }

/// <summary>
/// "Players can't search libraries. Any player may pay {2} for that player to ignore this effect until end of turn" (Leonin Arbiter): each Arbiter
/// wants its own payment, good for the turn. Who hasn't paid by then is asked as a search comes, so that nobody has to think of it before.
/// </summary>
public sealed partial class Game
{
    static readonly ManaCost _searchTax = ManaCost.Parse("{2}");

    static string SearchTaxPaidBy(PlayerId player) => $"IgnoreSearchTax:{player.Value}";

    /// <summary>The permanents whose "players can't search libraries" <paramref name="player"/> hasn't paid for this turn.</summary>
    List<GameObject> SearchTaxes(PlayerId player) =>
        [.. Characteristics.ActiveStatics(State)
            .Where(x => x.Effect is PlayerCant { Duration: null, Action: "SearchLibrariesUnlessPaidTwo" } cant
                && Resolver.Players(State, cant.Player ?? new PlayerSelector(PlayerKind.EachPlayer), x.Source.Controller, x.Source.Id).Contains(player)
                && State.Object(x.Source.Id)?.Chosen(SearchTaxPaidBy(player)) != State.Turn.ToString())
            .Select(x => x.Source)];

    IEnumerable<LegalAction> SearchTaxActions(PlayerId player) =>
        SearchTaxes(player) is { Count: > 0 } taxes && ManaPayment.CanPay(State, player, _searchTax) ? taxes.Select(x => new IgnoreSearchTax(x.Id)) : [];

    bool PaySearchTax(ObjectId source, PlayerId player)
    {
        if (!Pay(player, _searchTax))
            return false;
        Emit(new ChoiceRecorded(source, SearchTaxPaidBy(player), State.Turn.ToString()));
        return true;
    }

    /// <summary>Whether <paramref name="searcher"/> may search a library now, offering to pay {2} for each Leonin Arbiter-style effect not yet ignored this turn.</summary>
    public bool CanSearchLibrary(PlayerId searcher) =>
        !Barred(searcher, "SearchLibraries")
        && SearchTaxes(searcher).All(source => ManaPayment.CanPay(State, searcher, _searchTax)
            && Decide(new YesNo(searcher, $"Pay {{2}} to ignore {source.Card.Name} until end of turn?")).Yes && PaySearchTax(source.Id, searcher));
}

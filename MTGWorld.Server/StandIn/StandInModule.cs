using System.Text.Json;
using MTGDuel.Server.Cards;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// What could come into the deck for the card that was lost in a duel: <see cref="Card"/> is one of the player's own, in the printing <see cref="Set"/>, or a basic land,
/// and null with nothing to put in, since the deck has been changed meanwhile. <see cref="Done"/> says that nothing has to be done for it: the deck lists as many as
/// the player has, or the swap has been made. <see cref="Why"/> says in plain words why that card, or why none.
/// </summary>
public sealed record StandInView(string Lost, string Card, string Set, bool Foil, string Likeness, string Why, bool Done);

/// <summary>Puts one of the player's cards in the place of the one a duel has cost them.</summary>
public sealed class StandInModule(WorldStore store, WorldGame game, Market market, CardPool pool) : IWorldModule
{
    public string Key => "standin";

    public void Map(RouteGroupBuilder world)
    {
        world.MapGet("/players/{id:int}/duels/{duel:int}/standin", (int id, int duel) => For(id, duel));
        world.MapPost("/players/{id:int}/duels/{duel:int}/standin", (int id, int duel, SwapIn body) => Swap(id, duel, body.Card));
    }

    public sealed record SwapIn(string Card);
    sealed record Lost(string Yours, string Detail);

    public StandInView For(int player, int duel) => store.Together(w => Look(w, player, duel).View);

    (StandInView View, WorldDeck Deck, Staked Staked) Look(Work w, int player, int duel)
    {
        if (w.Single<Lost>("select Yours, Detail from WorldAnte with (updlock) where AnteId = @duel and PlayerId = @player and Won = 0", new { player, duel }) is not { Detail: { } detail } ante || Starters.IsFree(ante.Yours))
            throw new RefusedException("You lost no card in that duel.");
        var staked = JsonSerializer.Deserialize<Staked>(detail, WorldStore.Json);
        var deck = store.Decks(player).FirstOrDefault(x => x.DeckId == staked.DeckId);
        StandInView None(string why) => new(ante.Yours, null, null, false, null, why, false);
        if (staked.StandIn is { } before)
            return (new(ante.Yours, before, null, false, null, "It is in your deck now.", true), deck, staked);
        if (deck is null)
            return (None("The deck you played with is gone."), null, staked);
        if (deck.Main.All(x => x.Name != ante.Yours) || pool.Card(ante.Yours) is not { } card)
            return (None($"{ante.Yours} isn\u2019t in your deck any more."), deck, staked);
        var color = w.Scalar<int>("select convert(int, Color) from WorldPlayer where PlayerId = @player", new { player });
        var copies = w.Copies(player);
        var x = StandIns.For(card, deck.Main, deck.Sideboard, copies, pool.Card, market.Worth, color);
        var enough = x.Likeness == Likeness.Same && copies.Count(c => c.Name == card.Name && !c.Stored && c.Playable) >= deck.Main.Concat(deck.Sideboard).Where(e => e.Name == card.Name).Sum(e => e.Count);
        return (new(ante.Yours, x.Card, x.Copy?.Set, x.Copy?.Foil ?? false, x.Likeness.ToString(), x.Why, enough), deck, staked);
    }

    /// <summary>Makes the swap that was proposed, and says how the player is now. Asked for twice it is made once, and one that doesn't hold any more is refused.</summary>
    public PlayerView Swap(int player, int duel, string card)
    {
        store.Together(w =>
        {
            var (view, deck, staked) = Look(w, player, duel);
            if (view.Card is null)
                throw new RefusedException(view.Why);
            if (view.Card != card)
                throw new RefusedException(staked.StandIn is { } before ? $"{before} has come into the deck for it already." : $"{card} can\u2019t come into the deck any more. {view.Card} can.");
            if (view.Done)
                return false;
            // Of the same card there is one beside the deck: it comes in from there, and the main deck stays as it is.
            var same = card == view.Lost;
            var main = same ? deck.Main : Instead(deck.Main, view.Lost, card);
            store.Stays(w, player, deck.DeckId, main);
            WorldStore.Write(w, player, deck.DeckId, deck.Name, deck.Notes, main, same ? Without(deck.Sideboard, card) : deck.Sideboard);
            w.Execute("update WorldAnte set Detail = @detail where AnteId = @duel", new { duel, detail = JsonSerializer.Serialize(staked with { StandIn = card }, WorldStore.Json) });
            return true;
        });
        return game.Now(player);
    }

    static List<DeckEntry> Without(IReadOnlyList<DeckEntry> of, string card)
    {
        var (left, one) = (new List<DeckEntry>(), true);
        foreach (var x in of)
        {
            var less = one && x.Name == card;
            if (less)
                one = false;
            if (!less || x.Count > 1)
                left.Add(less ? x with { Count = x.Count - 1 } : x);
        }
        return left;
    }

    /// <summary>One of a card out and the other in: beside those of it that are there, or where the lost one stood.</summary>
    static List<DeckEntry> Instead(IReadOnlyList<DeckEntry> main, string lost, string card)
    {
        var at = Math.Max(0, main.Select(x => x.Name).ToList().IndexOf(lost));
        var now = Without(main, lost);
        if (now.FindIndex(x => x.Name == card) is >= 0 and var there)
            now[there] = now[there] with { Count = now[there].Count + 1 };
        else
            now.Insert(Math.Min(at, now.Count), new(card, 1));
        return now;
    }
}

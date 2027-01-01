using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>Someone met who will play: what they are called, whose deck they have, how strong they are (1 to 5) and the life of their body (10 to 40), from which comes what they duel with.</summary>
/// <param name="Kind">How it is played (<see cref="Balance.Sides"/>): on the road, with a guardian, by night.</param>
/// <param name="More">Life they have beyond what is usual for the kind.</param>
/// <param name="Ahead">What they openly begin with beyond what is usual for the kind.</param>
/// <param name="House">Rules of the house, by the names of the cards that say them.</param>
/// <param name="Place">Where it was.</param>
/// <param name="Key">By what a module knows them (<see cref="IWorldModule.Meet"/>), to be written down with how it went.</param>
public sealed record Challenge(string Rival, string Foe, int Strength, int Life, string Kind = Balance.Road, int More = 0, SeatAhead Ahead = null, IReadOnlyList<string> House = null, string Place = null, string Key = null)
{
    /// <summary>The card of theirs that is staked, where chance has no say in it; and the copy the player stakes. Only a module says so (<see cref="IWorldModule.Meet"/>), never the page.</summary>
    [JsonIgnore] public string Stake { get; init; }
    /// <summary>The set that card is from, where it isn't as usual.</summary>
    [JsonIgnore] public string StakeSet { get; init; }
    [JsonIgnore] public Copy Risk { get; init; }
    /// <summary>The life the player sits down with, if they bring what they had left. It is a module that says so (<see cref="IWorldModule.Meet"/>), and not the page.</summary>
    [JsonIgnore] public int? Carried { get; init; }
    /// <summary>Whom it is with, if it is no creature of the land's: someone with a deck of their own, who is called just what the challenge calls them.</summary>
    [JsonIgnore] public Rival Own { get; init; }
}

/// <summary>
/// A duel for a card out of each deck. The screen joins <see cref="Match"/> on the duel hub, as seat 0. <see cref="Lands"/>
/// is how many of <see cref="Land"/> the player's deck had to be made up with, and <see cref="Worn"/> the cards that stayed out of it
/// because they are too ragged to play without sleeves. <see cref="Copy"/> is the player's own copy that is staked. <see cref="You"/> and
/// <see cref="Them"/> are what each side begins with, and <see cref="House"/> the rules of the house, by the names of their cards. <see cref="Key"/> is by what a module knows them,
/// and <see cref="TheirSet"/> which set their card is from.
/// <see cref="Learned"/> says that theirs is a creature's second deck, with cards of later sets than its own (<see cref="MTGWorld.Server.Learned"/>), and
/// <see cref="Fun"/> that it is for no ante: what stands there as the stakes are two free lands, which nobody can win or lose.
/// <see cref="PayOff"/> is what the player can pay instead of playing, where that can be done.
/// <see cref="Rolls"/> is how often the player can still have either stake drawn anew, by what they wear, and <see cref="Gear"/> what of that is of use here, by key.
/// <see cref="Waiting"/> is whom it is with, for as long as the player hasn't sat down to it: until then the ante is on the screen, and the deck can be changed.
/// <see cref="Older"/> says that it isn't the duel that was asked for, but one with somebody else that the player was still in the middle of.
/// </summary>
public sealed record DuelView(int Id, string Match, string Foe, string DeckName, string Yours, string Theirs, SideView You, SideView Them, IReadOnlyList<string> House, int Lands = 0, string Land = null, IReadOnlyList<string> Worn = null, int? Copy = null, string Key = null, string TheirSet = null, bool Learned = false, bool Fun = false, bool Older = false, PayOffView PayOff = null, RollsView Rolls = null, IReadOnlyList<string> Gear = null, WaitingView Waiting = null);

/// <summary>Someone who waits for the player to sit down: whose deck they play, or the bounty they are of ("bounty/12"), how strong they are and with how much life they begin.</summary>
public sealed record WaitingView(string Deck, int Strength, int Life);

/// <summary>How often each stake can be drawn anew before the duel.</summary>
public sealed record RollsView(int Yours, int Theirs);
/// <summary>What is staked now that a card was drawn anew, as <see cref="DuelView"/> has it.</summary>
public sealed record RolledView(string Yours, string Theirs, int? Copy, string TheirSet, RollsView Rolls);
/// <summary>Which stake is to be drawn anew: the other's, or one's own.</summary>
public sealed record Roll(bool Theirs);

/// <summary>How a duel went, or null if neither won, the card that changed hands (none for a basic land), and what the player has now.</summary>
public sealed record OutcomeView(bool? Won, string Card, PlayerView Player);

/// <summary>
/// The duels of the overworld, played on the duel server's own matches and hub within this server, for a card out of each
/// deck. What a duel is for is written down with its match, and settled here as the match ends, whatever the player's
/// screen does. A duel walked away from is kept until the player is back.
/// </summary>
public sealed class Duels
{
    readonly WorldGame _game;
    readonly WorldStore _store;
    readonly MatchRegistry _matches;
    readonly Lock _beginning = new();

    /// <summary>The decks of this world, by which a bot guesses what it is up against: it isn't told.</summary>
    public const string Format = "world";

    public Duels(WorldGame game, WorldStore store, MatchRegistry matches)
    {
        (_game, _store, _matches) = (game, store, matches);
        _matches.Ended += Settle;
    }

    /// <summary>Everyone's decks, for the catalog to have among its own.</summary>
    public static IEnumerable<(string Name, IReadOnlyList<DeckEntry> Main)> Decks =>
        [.. Rivals.All.Select(x => (x.Name, x.Deck)), .. Starters.Names.Select((x, i) => (x, Starters.Deck(i)))];

    /// <summary>
    /// How well a mob plays. The weakest go by rule of thumb; from the third on they think ahead, each stronger one
    /// further into what might happen. Someone is waiting for them, so that none thinks longer than a second and a half in all in a
    /// turn, or little longer: only a crowded table comes to that (tools/world/scales --think). Nor do they play close choices out while the player
    /// thinks, as the duel service's bot does: they are to be as strong as they are said to be, and several people may be playing at once.
    /// </summary>
    public static BotSpec Player(int strength) => strength <= 2
        ? new BotSpec("heuristic")
        : new BotSpec("search", new() { ["rollouts"] = strength switch { 3 => "16", 4 => "32", _ => "64" }, ["seconds"] = "1.5", ["closedeals"] = "0" });

    /// <summary>With how many towns the player has a link, each of which gives them a life on the road.</summary>
    int Links(int player) => MTGWorld.Server.Links.Count(_store, player);

    static readonly HashSet<string> Named = ["Ali from Cairo", "Uncle Istvan", "Nicol Bolas", "Dakkon Blackblade", "Jedit Ojanen", "Sol'kanar the Swamp King",
        "Baron Sengir", "Autumn Willow", "Phelddagrif", "Teferi's Imp", "Gallowbraid", "Maraxus of Keld", "Crovax the Cursed", "Volrath the Fallen", "Tsabo Tavoc", "Draco",
        "Lieutenant Kirtar", "Balthor the Defiled", "Wonder", "Anger", "Genesis", "Visara the Dreadful", "Phage the Untouchable", "Bladewing the Risen", "Glissa Sunseeker", "Memnarch", "Raksha Golden Cub", "Meloku the Clouded Mirror", "Heartless Hidetsugu", "Iwamori of the Open Fist", "Borborygmos", "Rakdos the Defiler", "Grand Arbiter Augustin IV", "Isperia the Inscrutable", "Arcum Dagsson", "Norin the Wary", "Mangara of Corondor", "Mirri the Cursed", "Ashling the Pilgrim", "Vendilion Clique", "Maralen of the Mornsong", "Reaper King", "Mayael the Anima", "Progenitus", "Malfegor", "Thraximundar", "Urabrask the Hidden", "Geist of Saint Traft", "Olivia Voldaren", "Griselbrand", "Prime Speaker Zegana", "Zurgo Helmsmasher", "Dragonlord Ojutai", "Dragonlord Atarka", "Dragonlord Silumgar", "The Gitrog Monster", "Hazoret the Fervent", "The Scarab God", "The Locust God", "The Scorpion God", "Captain Lannery Storm", "Lyra Dawnbringer", "God-Eternal Oketra", "God-Eternal Kefnet", "God-Eternal Bontu", "Questing Beast", "Lurrus of the Dream-Den", "Galazeth Prismari", "Tiamat", "Drizzt Do'Urden", "The Tarrasque", "Bruenor Battlehammer", "Old Stickfingers", "Satoru Umezawa", "Kodama of the West Tree", "Thalia and The Gitrog Monster", "Zimone and Dina", "Ghalta and Mavren", "The Goose Mother", "Agatha of the Vile Cauldron", "The Mycotyrant", "Amalia Benavides Aguirre", "The Wandering Rescuer", "The Speed Demon", "Liliana the Faultless", "Gideon the Oathless"];

    /// <summary>What one calls a mob to its face: "The Sengir Vampire", so as to tell it from the cards of that name in its deck, and Akroma, Angel of Wrath simply "Akroma".</summary>
    public static string Called(string foe) => foe.IndexOf(", ", StringComparison.Ordinal) is > 0 and var at ? foe[..at] : Named.Contains(foe) ? foe : $"The {foe}";

    /// <summary>The same in the middle of a sentence: "won from the Sengir Vampire".</summary>
    static string InWords(string foe) => foe.StartsWith("The ") ? $"the {foe[4..]}" : foe;

    /// <summary>Sits the player down with whoever caught them. One who is in a duel already goes on with that.</summary>
    /// <param name="own">Whom it is with, if it is no creature of the land's: someone with a deck of their own, who is called just what the challenge calls them.</param>
    public DuelView Begin(int player, Challenge with, Rival own = null)
    {
        lock (_beginning)
        {
            own ??= with.Own;
            var released = _store.Released(player);
            // Guards, ambushers and couriers have theirs from here too.
            if (own is null && Waylayers.Of(with.Rival) is { } met)
                (own, with) = (met.At(released), with with { Foe = met.Called });
            var rival = own ?? Rivals.At(with.Rival, released) ?? throw new RefusedException("No one of that name plays.");
            if (Current(player) is { } already)
                return already with { Older = !_store.IsWith(already.Id, rival.Name, with.Place) };
            var foe = own is not null ? with.Foe : Called(with.Foe?.Trim() is { Length: > 0 } called ? called[..Math.Min(called.Length, 60)] : rival.Name);
            if (_game.Carried(player) is not { } deck)
                throw new RefusedException($"You carry no deck, so you can\u2019t duel {foe}. Open Decks at the top of the screen and pick one.");
            var fun = with.Kind == Balance.Fun;
            var (yours, theirs) = fun ? (Starters.Basics[0], Starters.Basics[0]) : _game.Stakes(deck.Main, rival);
            // Of several copies in the deck it is any of them.
            var staked = !fun && deck.Copies.Where(x => x.Name == yours).ToList() is { Count: > 0 } those ? those[Random.Shared.Next(those.Count)].Id : (int?)null;
            theirs = with.Stake ?? theirs;
            if (with.Risk is { } risk)
                (yours, staked) = (risk.Name, risk.Id);
            var set = with.StakeSet ?? _store.Printings.Of(theirs, _store.Released(player), _store.Printings.SetOf(rival.Name));
            var (you, them) = Balance.Sides(with, Links(player), _store.RoadLands(player));
            IReadOnlyList<Gear> worn = Gear.Works(with.Kind, with.Place) ? _store.Together(w => Gear.Worn(w, player)) : [];
            (you, them) = Gear.Dress(worn, you, them, with.Carried is not null);
            var house = with.House ?? [];
            var learned = own is null && Learned.Has(with.Rival, released);
            Match match;
            try
            {
                match = _matches.Create(new MatchSetup([
                    new SeatSetup("You", true, null, null, Text(deck.Main, deck.Sideboard), you.Life, you.Ahead()),
                    new SeatSetup(foe, false, Player(with.Strength), own is null && !learned ? $"{Format}/{rival.Name}" : null, own is null && !learned ? null : Text(rival.Deck, []), them.Life, them.Ahead()),
                ], House: house.Count > 0 ? house : null, Among: Format, PartOf: Aids.Game, Fewest: WorldGame.Least));
            }
            catch (HubException ex)
            {
                throw new RefusedException(ex.Message);
            }
            try
            {
                var ante = _store.Stake(player, rival.Name, yours, theirs, match.Id, new Staked([.. deck.Copies.Select(x => x.Id)], staked, deck.DeckId, deck.Name, InWords(foe), with.Strength, WorldStore.Place(with.Place), Kind: with.Kind, Key: with.Key, Set: set, Firm: fun || with.Stake is not null || with.Risk is not null));
                return new DuelView(ante, match.Id, foe, rival.DeckName, yours, theirs, you, them, house, deck.Short, deck.Short > 0 ? deck.Land : null, deck.Worn, staked, with.Key, set, learned, fun, PayOff: _store.Together(w => PayOff.For(w, player, ante)), Rolls: _store.Together(w => Rolls(w, player, ante)), Gear: worn.Count > 0 ? [.. worn.Select(x => x.Key)] : null, Waiting: new(Who(with.Key, rival.Name), with.Strength, them.Life));
            }
            catch
            {
                _matches.Discard(match.Id);
                throw;
            }
        }
    }

    static string Text(IEnumerable<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        static string Lines(IEnumerable<DeckEntry> x) => string.Join("\n", x.Select(c => $"{c.Count} {c.Name}"));
        return side.Count == 0 ? Lines(main) : $"{Lines(main)}\nSideboard\n{Lines(side)}";
    }

    /// <summary>By what the page tells whom it is with: a bounty by its number, and anyone else by whose deck they play.</summary>
    static string Who(string key, string rival) => key?.StartsWith(BountyModule.Prefix) == true ? key : Guardians.Named(rival)?.Key ?? rival;

    /// <summary>Whether the player has sat down to a duel. (One from before that was written down has begun if anything has happened in it.)</summary>
    bool Begun(Staked staked, Match match) => staked is not { Sat: false } || _matches.Presence.Here(match.Id) || match.CurrentTurn > 1;

    /// <summary>
    /// The deck was changed before the player has sat down, with the ante on the screen: the match is made anew with the deck as it is now, and everything else is as it
    /// was, whom it is with, both stakes and what each side begins with. Says how the duel is now, and does nothing where the deck is the same.
    /// </summary>
    public DuelView Refit(int player, int id)
    {
        lock (_beginning)
        {
            if (_store.Ante(player, id) is not { Won: null, MatchId: { } table } || Find(table) is not { } match)
                throw new RefusedException("That duel is over already.");
            if (Begun(_store.Together(w => StakedOn(w, player, id)), match))
                throw new RefusedException("The duel has begun, so you play it with the deck you have.");
            // (It is fitted on the way.)
            return Current(player);
        }
    }

    /// <summary>What is played with now that the deck may have been changed: the duel as it is written down, its match, and the deck, or null if it can't be played with as it is.</summary>
    (WorldAnte Ante, Match Match, Staked Staked, CarriedDeck Deck) Fitted(WorldAnte ante, Match match, Staked staked)
    {
        if (_game.Carried(ante.PlayerId) is not { } deck)
            return (ante, match, staked, null);
        var seat = match.Setup.Seats[0];
        if (Text(deck.Main, deck.Sideboard) is var text && text == seat.DeckText)
            return (ante, match, staked, deck);
        // The store sees to it that the card staked stays in the deck; were it gone all the same, they play with what they had.
        if (staked.Copy is not null && match.Status().Seats[0].Main.Any(x => x.Name == ante.Yours) && deck.Main.All(x => x.Name != ante.Yours))
            return (ante, match, staked, null);
        // With fewer of a card in the deck than before, the one staked is still among them.
        var copies = deck.Copies.Select(x => x.Id).ToList();
        if (staked.Copy is { } own && !copies.Contains(own) && deck.Copies.LastOrDefault(x => x.Name == ante.Yours) is { } other)
            copies[copies.IndexOf(other.Id)] = own;
        Match now;
        try
        {
            now = _matches.Create(match.Setup with { Seats = [seat with { DeckText = text }, .. match.Setup.Seats.Skip(1)], Seed = null });
        }
        catch (HubException)
        {
            return (ante, match, staked, null);
        }
        staked = staked with { Copies = copies, DeckId = deck.DeckId, DeckName = deck.Name };
        if (_store.Together(w => w.Execute("update WorldAnte set MatchId = @now, Detail = @detail where AnteId = @AnteId and MatchId = @MatchId and Won is null", new { now = now.Id, detail = JsonSerializer.Serialize(staked, WorldStore.Json), ante.AnteId, ante.MatchId })) == 0)
        {
            _matches.Discard(now.Id);
            throw new RefusedException("That duel is over already.");
        }
        // It is for nothing by now, so that its end has nothing to settle.
        _matches.Discard(match.Id);
        return (ante with { MatchId = now.Id }, now, staked, deck);
    }

    /// <summary>The duel the player is in the middle of, taken up again if it had been put by; or null. One they haven't sat down to yet is with the deck as it is now.</summary>
    public DuelView Current(int player)
    {
        lock (_beginning)
        {
            var now = Playing(player);
            if (now is null || _store.Ante(player, now.Id)?.MatchId is not { } table || _store.Together(w => StakedOn(w, player, now.Id)) is not { } staked)
                return now;
            now = now with { Copy = staked.Copy, Key = staked.Key, TheirSet = staked.Set };
            if (Find(table) is not { } match || Begun(staked, match))
                return now;
            var (ante, fitted, with, deck) = Fitted(_store.Ante(player, now.Id), match, staked);
            var road = with.Kind is null or Balance.Road && !Dungeons.Inside(with.Place);
            IReadOnlyList<Gear> worn = Gear.Works(with.Kind, with.Place) ? _store.Together(w => Gear.Worn(w, player)) : [];
            return now with
            {
                Match = fitted.Id, Lands = deck?.Short ?? 0, Land = deck?.Short > 0 ? deck.Land : null, Worn = deck?.Worn, Waiting = new(Who(with.Key, ante.Rival), with.Strength, now.Them.Life),
                Learned = road && Learned.Has(ante.Rival, _store.Released(player)), Gear = worn.Count > 0 ? [.. worn.Select(x => x.Key)] : null,
            };
        }
    }

    DuelView Playing(int player)
    {
        if (_store.Playing(player) is not { } ante)
            return null;
        if (Find(ante.MatchId) is { } match)
        {
            var (setup, usual) = (match.Setup, match.Setup.StartingLife);
            return new DuelView(ante.AnteId, match.Id, match.Seats[1].Name, Rivals.At(ante.Rival, _store.Released(player))?.DeckName ?? Waylayers.Of(ante.Rival)?.DeckName ?? (ante.Rival == FirstModule.Cousin.Name ? FirstModule.Cousin.DeckName : null) ?? (Guardians.Named(ante.Rival) is { } guardian ? Guardians.At(guardian, _store.Released(player)).DeckName : Bosses.Named(ante.Rival)?.At(_store.Released(player)).DeckName), ante.Yours, ante.Theirs, SideView.Of(setup.Seats[0], usual), SideView.Of(setup.Seats[1], usual), setup.House ?? [], Fun: _store.IsFun(ante.AnteId), PayOff: _store.Together(w => PayOff.For(w, player, ante.AnteId)), Rolls: _store.Together(w => Rolls(w, player, ante.AnteId)));
        }
        // Lost with the server it was played on: nobody won it.
        _store.Void(ante.AnteId);
        return null;
    }

    Match Find(string id)
    {
        try
        {
            return _matches.Get(id);
        }
        catch (HubException)
        {
            try
            {
                return _matches.Continue(id) ? _matches.Get(id) : null;
            }
            catch (HubException)
            {
                return null;
            }
        }
    }

    /// <summary>The player gets up from the table. If the duel wasn't over, it is now, and they have lost it.</summary>
    public OutcomeView Leave(int player, int id)
    {
        var ante = _store.Ante(player, id) ?? throw new RefusedException("There is no such duel.");
        // The match may have been settled from its own thread by now or not: either way this is the last anyone sees of the table.
        if (_matches.All.FirstOrDefault(x => x.Id == ante.MatchId)?.Status() is { Phase: "over" } left)
            _store.Over(_matches, left);
        if (ante is { Won: null, MatchId: { } match })
        {
            if (Find(match)?.Status() is not { } status)
                _store.Void(id);
            else if (status.Phase is "over" or "error")
                Settle(ante, status);
            else
                _store.Settle(player, id, false, Turns(status));
        }
        if (ante.MatchId is not null)
            _matches.Discard(ante.MatchId);
        ante = _store.Ante(player, id);
        var card = ante.Won switch { true => ante.Theirs, false => ante.Yours, _ => null };
        return new OutcomeView(ante.Won, card is null || Starters.IsFree(card) ? null : card, _game.Open(player));
    }

    /// <summary>The player pays to be let off a duel they haven't sat down to yet: both keep their cards, and there is nothing left to play.</summary>
    public PlayerView BuyOff(int player, int id)
    {
        lock (_beginning)
        {
            var match = _store.Ante(player, id)?.MatchId;
            if (match is not null && Find(match) is { } table && Begun(_store.Together(w => StakedOn(w, player, id)), table))
                throw new RefusedException("The duel has begun, so it is too late to pay your way out of it.");
            _store.Together(w => PayOff.Settle(w, player, id));
            if (match is not null)
                _matches.Discard(match);
        }
        return _game.Now(player);
    }

    static Staked StakedOn(Work w, int player, int ante) =>
        w.Single<string>("select Detail from WorldAnte with (updlock) where AnteId = @ante and PlayerId = @player and Won is null and MatchId is not null", new { player, ante }) is { } json ? JsonSerializer.Deserialize<Staked>(json, WorldStore.Json) : null;

    /// <summary>How often a stake can still be drawn anew, or null for never.</summary>
    static RollsView Rolls(Work w, int player, int ante)
    {
        if (StakedOn(w, player, ante) is not { Firm: false } staked || !Gear.Works(staked.Kind, staked.Place))
            return null;
        var does = Gear.On(w, player);
        var (yours, theirs) = (Math.Max(0, does.RollYours - staked.RolledYours), Math.Max(0, does.RollTheirs - staked.RolledTheirs));
        return yours + theirs > 0 ? new(yours, theirs) : null;
    }

    /// <summary>Before the player has sat down, and with something on that lets them: another card of the same deck is staked instead.</summary>
    public RolledView Reroll(int player, int id, Roll which)
    {
        lock (_beginning)
        {
            var ante = _store.Ante(player, id);
            if (ante is not { Won: null, MatchId: { } table } || Find(table) is not { } match)
                throw new RefusedException("That duel is over already.");
            if (Begun(_store.Together(w => StakedOn(w, player, id)), match))
                throw new RefusedException("The duel has begun, so the ante stays as it is.");
            _store.Together(w =>
            {
                if (Rolls(w, player, id) is not { } left || (which.Theirs ? left.Theirs : left.Yours) == 0)
                    throw new RefusedException("You can\u2019t draw that one again.");
                var staked = StakedOn(w, player, id);
                if (which.Theirs)
                {
                    var theirs = _game.Another(match.Status().Seats[1].Main, ante.Theirs);
                    var set = _store.Printings.Of(theirs, w.Released(player), _store.Printings.SetOf(ante.Rival));
                    ante = ante with { Theirs = theirs };
                    staked = staked with { Set = set, RolledTheirs = staked.RolledTheirs + 1 };
                }
                else
                {
                    var those = w.Copies(player).Where(x => staked.Copies.Contains(x.Id)).ToList();
                    var yours = _game.Another(match.Status().Seats[0].Main, ante.Yours);
                    var copies = those.Where(x => x.Name == yours).ToList();
                    ante = ante with { Yours = yours };
                    staked = staked with { Copy = copies.Count > 0 ? copies[Random.Shared.Next(copies.Count)].Id : null, RolledYours = staked.RolledYours + 1 };
                }
                w.Execute("update WorldAnte set Yours = @Yours, Theirs = @Theirs, Detail = @detail where AnteId = @AnteId", new { ante.Yours, ante.Theirs, ante.AnteId, detail = JsonSerializer.Serialize(staked, WorldStore.Json) });
            });
            var staked = _store.Together(w => StakedOn(w, player, id));
            return new(ante.Yours, ante.Theirs, staked.Copy, staked.Set, _store.Together(w => Rolls(w, player, id)));
        }
    }

    static int? Turns(MatchStatus status) => status.Games is [.., { } last] ? last.Turns : null;

    void Settle(MatchStatus status)
    {
        try
        {
            if (_store.Ante(status.Id) is { Won: null } ante)
                Settle(ante, status);
        }
        catch (Exception ex)
        {
            // The match's own thread mustn't fall over this; leaving the table settles it again.
            Console.WriteLine($"The ante of match {status.Id} isn't settled: {ex.Message}");
        }
    }

    void Settle(WorldAnte ante, MatchStatus status)
    {
        if (status.Phase == "over" && status.Score[0] != status.Score[1])
            _store.Settle(ante.PlayerId, ante.AnteId, status.Score[0] > status.Score[1], Turns(status));
        else if (status.Phase == "over")
            _store.Draw(ante.PlayerId, ante.AnteId, Turns(status));
        else
            _store.Void(ante.AnteId);
    }

    /// <summary>The server has started: the duels being played when it stopped go on. Those put by whose player has been forgotten since are thrown out. Returns how many go on.</summary>
    public int Restore()
    {
        var resumed = _matches.Restore();
        foreach (var record in _matches.Saved().Where(x => _store.Ante(x.Id) is null && !_store.Claimed(x.Id)).ToList())
            _matches.DeleteSaved(record.Id);
        return resumed;
    }

    /// <summary>Puts by the duels nobody has been at for a while, for their players to come back to. Asked every minute.</summary>
    public void Tidy(DateTime now)
    {
        foreach (var match in _matches.All.Where(x => _matches.Presence.Abandoned(x.Id, false, x.ActiveUtc, now)).ToList())
            PutBy(match);
    }

    /// <summary>The server is stopping: what someone is at is resumed when it starts again; what nobody is at is put by.</summary>
    public void Stop()
    {
        try
        {
            foreach (var match in _matches.All.Where(x => !_matches.Presence.Here(x.Id)).ToList())
                PutBy(match);
        }
        finally
        {
            _matches.FlushAll();
        }
    }

    void PutBy(Match match)
    {
        try
        {
            var ante = _store.Ante(match.Id);
            // One that is over is settled already, unless that failed as it ended.
            if (ante is { Won: null } && match.Status() is { Phase: "over" or "error" } status)
                Settle(ante, status);
            // One that is over needs no keeping, nor one whose player has been forgotten.
            if ((ante is not { Won: null } && !_store.Claimed(match.Id)) || !_matches.SaveForLater(match.Id))
                _matches.Discard(match.Id);
        }
        catch (HubException)
        {
            // Gone meanwhile.
        }
        catch (Exception ex)
        {
            // The clock's thread mustn't fall over this, nor a server that stops. Whosever it is it is kept, and one that is over is looked at again.
            Console.WriteLine($"Whose match {match.Id} is can't be told: {ex.Message}");
            try
            {
                _matches.SaveForLater(match.Id);
            }
            catch (Exception worse) when (worse is HubException or IOException)
            {
                Console.WriteLine($"Match {match.Id} isn't kept: {worse.Message}");
            }
        }
    }
}

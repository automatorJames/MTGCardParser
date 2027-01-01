using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

// Everything a screen of packs or of a draft gets and sends, and where. All under /api/world/players/{id}; what can't be done
// is answered with 409 and { error } in words for the player, as elsewhere. Rarity: 0 common, 1 uncommon, 2 rare.
//
//   GET  packs                         PacksView    what the shops ask for a pack of each set that is out, and the packs not opened yet
//   POST packs/buy      BuyPack        PacksView    one more to open
//   POST packs/{pack}/open             OpenedView   torn open: the cards are the player's now
//   POST packs/loose    BuyPack        OpenedView   a few loose cards out of one that somebody tore open before: bought and theirs at once
//   GET  draft/offers                  OfferView[]  the sets that can be drafted, the newest first
//   GET  draft                         DraftView    the draft they are in, or have last been in and not left; 204 without one
//   POST draft          SignUp         DraftView    pays the fee and sits down
//   POST draft/pick     PickBody       DraftView
//   POST draft/aside    AsideBody      DraftView    which of the cards picked are laid aside
//   GET  draft/suggest                 DraftDeck    a deck of their pool as one of the seven would build it; ?main=true: of what isn't laid aside
//   POST draft/deck     DraftDeck      DraftView    hands in the deck, which starts the tournament; also between matches, to change it
//   POST draft/match                   DraftView    begins the next match, or goes on with it: the duel screen joins Match, as seat 0
//   POST draft/match/leave             DraftView    gets up from the table: a match that isn't over is lost
//   POST draft/keep     KeepBody       DraftView    of a draft with lent cards: those of the pool the player takes home, once their place is settled
//   POST draft/leave                   nothing      goes home, or shuts the door behind one that is over; ask for the draft again, as one with lent cards may still have some to choose
//
// And these, which are no game's but the visitor's (RecordsModule):
//   POST /api/world/practice               { id }         the player they draft as from the menu, for whom all of the above holds: every set is out and nothing costs anything
//   GET  /api/world/drafts                 DraftRecord[]  every draft of theirs, in any game or none, the latest first
//   GET  /api/world/drafts/{draft}         DraftDetail    one of them, with its pool and deck
//   GET  /api/world/drafts/games/{game}?reveal=           a game of one as the replay viewer has it, frame by frame; reveal: with both hands open
//
// There are two ways to draft. One buys the packs, and everything picked is the player's. In the other the shop lends the cards:
// it costs little, and in the end the player keeps three of their own choice. Each of those is free up to what their place is
// good for (Prize.Free); of a dearer one they pay the rest.
//
// While others are still playing (OthersPlaying) ask again every few seconds.

/// <summary>The part of the player's game that is about these: packs to open, and the draft they are in or haven't shut the door on, if any; whether a match of it is waiting, and whether there are cards of it still to be chosen.</summary>
public sealed record DraftsPart(int Sealed, string Phase, string Set, string Town, bool Match, bool Choosing);

/// <summary>A set's pack in a shop, and what so many loose cards of it cost.</summary>
public sealed record PackOffer(string Set, string Name, string Released, int Price, int Cards, int LoosePrice, int LooseCards);

/// <summary>Packs of a set the player has and hasn't opened; <see cref="Id"/> is the next of them to open.</summary>
public sealed record SealedView(int Id, string Set, string Name, int Count);

public sealed record PacksView(int Coins, IReadOnlyList<PackOffer> Shelf, IReadOnlyList<SealedView> Sealed);
public sealed record BuyPack(string Set, int Price);

/// <summary>A pack's cards in the order they are turned over, the best last; <see cref="New"/> are the names of those the player had none of.</summary>
public sealed record OpenedView(string Set, string Name, IReadOnlyList<PackCard> Cards, int Worth, IReadOnlyList<string> New, PacksView Packs);

/// <summary>A draft one can sit down to. <see cref="Packs"/> says which set the packs of each round are of, <see cref="AtOnce"/> how many of them everyone opens together and <see cref="Cards"/> how many cards one picks in all; <see cref="Lent"/> is the same draft with cards the shop lends.</summary>
public sealed record OfferView(string Set, string Name, int Fee, IReadOnlyList<string> Packs, int AtOnce, int Cards, IReadOnlyList<SplitOffer> Splits, LentOffer Lent, int Year);

/// <summary>One of the ways the packs are shared out (<see cref="Prize.Splits"/>), and what each place gets by it.</summary>
public sealed record SplitOffer(string Name, IReadOnlyList<Prize> Prizes);

/// <summary><see cref="Keep"/> is how many cards one takes home.</summary>
public sealed record LentOffer(int Fee, int Keep, IReadOnlyList<Prize> Prizes);

/// <summary><see cref="Games"/> to a match: 1, or 3 for the best of three. <see cref="Split"/>: how the prizes are shared out, if the packs are bought.</summary>
public sealed record SignUp(string Town, string Set, int Games, bool Lent = false, string Split = null);

/// <summary>Every card laid aside, by their places in the pool.</summary>
public sealed record AsideBody(IReadOnlyList<int> Cards);

/// <summary>A pick, and which: <see cref="Round"/> and <see cref="Pick"/> as the view had them, so that a double click takes one card.</summary>
public sealed record PickBody(int Round, int Pick, string Name);

/// <summary>The cards to keep, by their places in the pool.</summary>
public sealed record KeepBody(IReadOnlyList<int> Cards);

/// <summary>What there is to choose from: so many, what a card may be worth to be free, and what each card of the pool is worth, in its order.</summary>
public sealed record KeepView(int Count, int Free, IReadOnlyList<int> Worth);

public sealed record DraftDeck(IReadOnlyList<DeckEntry> Main);

/// <summary>
/// A draft looked back on. <see cref="Game"/> is what the game was called it was in, null of one begun from the menu (<see cref="Menu"/>) or in a game without a name.
/// <see cref="Over"/> without a <see cref="Place"/>: they left before the tournament. <see cref="Colors"/> are those of the deck.
/// </summary>
public sealed record DraftRecord(int Id, string Set, string Name, int Number, bool Menu, string Game, string Town, DateTime Began, DateTime Changed, string Phase, bool Over, int? Place, int BestOf, bool Lent, string Colors, IReadOnlyList<MatchRecord> Matches);

/// <summary>A match of the player's: <see cref="Won"/> is null while it is open. <see cref="Games"/> are those that were written down, which those from before there were records weren't.</summary>
public sealed record MatchRecord(int Round, string For, string Foe, string Colors, bool? Won, int GamesWon, int GamesLost, string How, IReadOnlyList<GameRecord> Games);
public sealed record GameRecord(int Id, int Game, bool? Won, string Reason, int Turns, DateTime At, bool Replay);
public sealed record DraftDetail(DraftRecord Draft, IReadOnlyList<PackCard> Pool, IReadOnlyList<DeckEntry> Deck, IReadOnlyList<StandingView> Standings);

/// <summary>Someone at the table; seat 0 is the player. Seats 1 to 7 sit round to the left. <see cref="Mood"/>, 0 to 3, is how they liked what they were passed last.</summary>
public sealed record DrafterView(int Seat, string Name, bool You, string Habit, int Picks, int Mood);

/// <summary>Two playing each other in a round: seats, names, games won, and the winner's seat once there is one. <see cref="For"/> says what is at stake.</summary>
public sealed record PairingView(int A, int B, string NameA, string NameB, int WinsA, int WinsB, int? Winner, string How, string For);

public sealed record RoundView(int Number, IReadOnlyList<PairingView> Tables);

/// <summary>A line of the standings: matches won and lost, and the places that are still open to them, the same twice once it is settled.</summary>
public sealed record StandingView(int Seat, string Name, bool You, int Won, int Lost, int Best, int Worst);

/// <summary>
/// A draft as it stands. <see cref="Phase"/>: "picking", "building", "playing", "over".
/// Picking: <see cref="Round"/> (from 1), <see cref="Pick"/> (from 1), <see cref="Left"/> is which way the packs go, <see cref="Pack"/> what is in hand.
/// Playing: <see cref="Foe"/> is whom the player meets in this round, <see cref="Match"/> the match they are in the middle of, if any, and
/// <see cref="CanPlay"/> whether draft/match will do something. When the player's own table is done and others aren't, <see cref="OthersPlaying"/>.
/// <see cref="Lent"/>: the cards are the shop's. Then <see cref="Keep"/> is there from when the player's place is settled until they have chosen.
/// </summary>
public sealed record DraftView(int Id, string Phase, string Town, string Set, string Name, int Games, IReadOnlyList<string> Packs, int AtOnce,
    int Round, int Pick, bool Left, IReadOnlyList<PackCard> Pack, IReadOnlyList<PackCard> Pool, IReadOnlyList<DrafterView> Table,
    IReadOnlyList<DeckEntry> Deck, IReadOnlyList<RoundView> Rounds, IReadOnlyList<StandingView> Standings,
    string Foe, string Match, bool CanPlay, bool OthersPlaying, int? Place, Prize Prize, int Coins, bool Lent, KeepView Keep, IReadOnlyList<int> Aside, bool Practice);

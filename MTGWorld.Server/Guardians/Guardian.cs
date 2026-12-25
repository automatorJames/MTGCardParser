namespace MTGWorld.Server;

/// <summary>
/// What a guardian openly begins with that the player doesn't: basic lands of their own library in play, more cards in
/// hand, more life than 20, permanents in play that aren't from their deck (<see cref="Play"/>, by name), and a rule of
/// the house: a permanent that both sides play under (<see cref="House"/>).
/// </summary>
public sealed record Ahead(int Lands = 0, int Cards = 0, int Life = 0, string[] Play = null, string House = null);

/// <summary>A guardian's deck at one stage of the game, forty cards written "4 Name; 3 Name", and what they begin with.</summary>
public sealed record GuardianStage(string DeckName, string Deck, Ahead Ahead);

/// <summary>
/// Someone who holds a pass or a keep, by the key the client knows them by (src/world/guardians). <see cref="Early"/>
/// has only cards out by Legends, <see cref="Middle"/> by Alliances and <see cref="Late"/> by Exodus.
/// </summary>
public sealed record Guardian(string Key, string Name, GuardianStage Early, GuardianStage Middle, GuardianStage Late);

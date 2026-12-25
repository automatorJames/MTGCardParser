namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Alliances.</summary>
static class AlliancesRivals
{
    public static readonly Rival[] All =
    [
        // Everything it does is a present for somebody: cards, life, a free forest to walk through.
        new("Phelddagrif", "Compliments of the Hippo", "4 Phelddagrif; 3 Birds of Paradise; 2 Fyndhorn Elves; 3 Erhnam Djinn; 1 Juniper Order Advocate; 1 Ivory Gargoyle; 1 Kaysa; 1 Arcades Sabboth; 2 Swords to Plowshares; 2 Arcane Denial; 2 Howling Mine; 1 Nature's Blessing; 3 Savannah; 2 Tropical Island; 2 Tundra; 1 City of Brass; 1 Thawing Glaciers; 5 Forest; 2 Plains; 1 Island"),
        new("Storm Crow", "The Crow Brings the Weather", "4 Storm Crow; 2 Flying Men; 2 Giant Albatross; 2 Aesthir Glider; 2 Silver Erne; 1 Thunder Wall; 1 Wind Spirit; 2 Storm Elemental; 1 Sibilant Spirit; 2 Unstable Mutation; 2 Psionic Blast; 2 Force of Will; 1 Control Magic; 15 Island; 1 Soldevi Excavations"),
        // Two must die before he will come: serfs, worms and shadows, none of whom mind much.
        new("Lord of Tresserhorn", "Two Servants, Please", "3 Lord of Tresserhorn; 3 Sengir Autocrat; 2 Insidious Bookworms; 2 Nether Shadow; 2 Lim-Dûl's High Guard; 2 Lim-Dûl's Paladin; 2 Balduvian Dead; 1 Keeper of Tresserhorn; 2 Feast or Famine; 1 Contagion; 2 Lightning Bolt; 3 Badlands; 3 Underground Sea; 1 Volcanic Island; 1 City of Brass; 8 Swamp; 1 Mountain; 1 Island"),
        // What the Horde throws away at random may well be Guerrilla Tactics.
        new("Balduvian Horde", "All Shouting at Once", "4 Balduvian Horde; 4 Balduvian Barbarians; 2 Balduvian War-Makers; 2 Varchild's War-Riders; 2 Storm Shaman; 1 Márton Stromgald; 1 Keldon Warlord; 1 Eron the Relentless; 2 Lightning Bolt; 2 Incinerate; 2 Guerrilla Tactics; 1 Pyrokinesis; 15 Mountain; 1 Balduvian Trading Post"),
        // It eats a Forest every turn, and there is nothing it won't trample for a snowy one.
        new("Gargantuan Gorilla", "It Wanted That Tree", "3 Gargantuan Gorilla; 4 Gorilla Chieftain; 2 Gorilla Berserkers; 2 Elvish Ranger; 1 Deadly Insect; 3 Barbary Apes; 3 Fyndhorn Elves; 1 Yavimaya Ancients; 2 Bounty of the Hunt; 2 Nature's Lore; 16 Snow-Covered Forest; 1 Heart of Yavimaya"),
    ];
}

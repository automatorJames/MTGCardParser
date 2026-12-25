namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Mercadian Masques.</summary>
static class MasquesRivals
{
    public static readonly Rival[] All =
    [
        // Nothing can hurt him, so with Pariah he takes his people's wounds, and with Worship nobody dies while he stands.
        new("Cho-Manno, Revolutionary", "Water off His Back", "3 Cho-Manno, Revolutionary; 3 Ramosian Sergeant; 2 Ramosian Lieutenant; 1 Ramosian Captain; 2 Steadfast Guard; 2 Fresh Volunteers; 2 Nightwind Glider; 1 Thermal Glider; 1 Rappelling Scouts; 1 Ramosian Sky Marshal; 1 Jhovall Queen; 1 Pariah; 1 Worship; 2 Last Breath; 16 Plains; 1 High Market"),
        // She draws from whoever stands in her way, and the pirates of Rishada see to it that few can.
        new("Chambered Nautilus", "Shell with a View", "4 Chambered Nautilus; 2 Saprazzan Heir; 2 Waterfront Bouncer; 2 Rishadan Cutpurse; 2 Rishadan Airship; 2 Drake Hatchling; 1 Rishadan Brigand; 2 Indentured Djinn; 1 Tidal Kraken; 1 Coastal Piracy; 1 Bribery; 2 Counterspell; 1 Gush; 15 Island; 2 Rishadan Port"),
        // Every hireling knows one better.
        new("Cateran Overlord", "The Guild Sends Another", "3 Cateran Overlord; 2 Cateran Slaver; 2 Cateran Enforcer; 2 Cateran Kidnappers; 1 Cateran Brute; 3 Cateran Persuader; 2 Silent Assassin; 2 Highway Robber; 1 Strongarm Thug; 2 Vendetta; 1 Snuff Out; 2 Dark Ritual; 16 Swamp; 1 High Market"),
        // Thrown from the Bombardment, sold by the Arms Dealer, discarded by the Mage: he is back by morning.
        new("Squee, Goblin Nabob", "Long Live Me, Again", "3 Squee, Goblin Nabob; 2 Goblin Bombardment; 2 Arms Dealer; 2 Kris Mage; 2 Kyren Sniper; 2 Kyren Glider; 1 Kyren Legate; 2 Goblin Matron; 1 Goblin King; 1 Goblin Marshal; 2 Battle Squadron; 1 Kyren Negotiations; 2 Thunderclap; 16 Mountain; 1 Mercadian Bazaar"),
        // The great hides of the Deepwood, and something for whoever shot first.
        new("Hunted Wumpus", "One Arrow So Far", "4 Hunted Wumpus; 3 Vine Trellis; 2 Erithizon; 2 Snorting Gahr; 1 Megatherium; 1 Pangosaur; 1 Deepwood Tantiv; 2 Silverglade Elemental; 2 Rushwood Elemental; 1 Monkey Cage; 2 Invigorate; 1 Rancor; 1 Desert Twister; 17 Forest"),
    ];
}

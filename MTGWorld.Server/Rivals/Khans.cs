namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Khans of Tarkir.</summary>
static class KhansRivals
{
    public static readonly Rival[] All =
    [
        // The Abzan hold behind a wall until the rhino comes: three from you, three for them, and then the next one.
        new("Siege Rhino", "Three From You, Three for Me", "4 Siege Rhino; 3 Archers' Parapet; 3 Sylvan Caryatid; 2 Anafenza, the Foremost; 2 Ivorytusk Fortress; 2 Abzan Guide; 1 Armament Corps; 1 Wingmate Roc; 2 Abzan Charm; 2 Utter End; 1 Duneblast; 4 Sandsteppe Citadel; 3 Blossoming Sands; 3 Jungle Hollow; 2 Scoured Barrens; 3 Forest; 1 Plains; 1 Swamp"),
        // The monks of the Jeskai and the insects that put up with them.
        new("Mantis Rider", "Hold On to the Antennae", "4 Mantis Rider; 3 Highspire Mantis; 3 Jeskai Student; 3 Jeskai Windscout; 2 Jeskai Elder; 2 Leaping Master; 1 Efreet Weaponmaster; 1 Narset, Enlightened Master; 2 Jeskai Charm; 2 Suspension Field; 4 Mystic Monastery; 3 Tranquil Cove; 3 Swiftwater Cliffs; 3 Wind-Scarred Crag; 2 Plains; 1 Island; 1 Mountain"),
        // Small monks who grow for a moment with every trick, and are gone again before it wears off.
        new("Monastery Swiftspear", "Already Behind You", "4 Monastery Swiftspear; 3 Bloodfire Expert; 3 Leaping Master; 2 Dragon-Style Twins; 2 Goblinslide; 2 Titan's Strength; 2 Hammerhand; 2 Hordeling Outburst; 2 Bring Low; 1 Arrow Storm; 1 Lightning Bolt; 16 Mountain"),
        // The Temur way: four power on the table, and everything else gets better for it. The Summit Prowlers are its cousins.
        new("Savage Knuckleblade", "A Knife for Each Mitten", "4 Savage Knuckleblade; 3 Heir of the Wilds; 3 Rattleclaw Mystic; 2 Alpine Grizzly; 2 Summit Prowler; 2 Bear's Companion; 2 Avalanche Tusker; 2 Surrak Dragonclaw; 2 Savage Punch; 1 Temur Charm; 4 Frontier Bivouac; 3 Rugged Highlands; 3 Thornwood Falls; 1 Swiftwater Cliffs; 4 Forest; 1 Mountain; 1 Island"),
        // Every orc of the Mardu and hardly a plan: nothing can kill him on his own turn, and he has not thought about yours.
        new("Zurgo Helmsmasher", "It Is Always My Turn", "3 Zurgo Helmsmasher; 2 Mardu Skullhunter; 2 Chief of the Edge; 3 Unyielding Krumar; 3 Bellowing Saddlebrute; 2 Mer-Ek Nightblade; 2 Mardu Warshrieker; 2 Krumar Bond-Kin; 2 Mardu Roughrider; 1 Ponyback Brigade; 1 Crackling Doom; 4 Nomad Outpost; 3 Scoured Barrens; 3 Bloodfell Caves; 2 Wind-Scarred Crag; 4 Swamp; 1 Mountain"),
    ];
}

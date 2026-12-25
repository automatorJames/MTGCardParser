namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Nemesis.</summary>
static class NemesisRivals
{
    public static readonly Rival[] All =
    [
        // Each rebel knows another, and she knows them all: the deck comes out of itself, one friend at a time.
        new("Lin Sivvi, Defiant Hero", "She Knows Somebody", "3 Lin Sivvi, Defiant Hero; 2 Ramosian Sergeant; 1 Ramosian Lieutenant; 1 Steadfast Guard; 4 Defiant Falcon; 3 Defiant Vanguard; 1 Lightbringer; 1 Lawbringer; 1 Ballista Squad; 1 Chieftain en-Dal; 1 Silkenfist Order; 1 Blinding Angel; 1 Parallax Wave; 1 Glorious Anthem; 1 Topple; 16 Plains; 1 Kor Haven"),
        // Whatever is big enough to stop it is too big to notice it.
        new("Sneaky Homunculus", "Between Your Ankles", "4 Sneaky Homunculus; 3 Cloudskate; 2 Wandering Eye; 2 Rootwater Thief; 1 Imaginary Pet; 1 Fleeting Image; 1 Walking Dream; 1 Dream Prowler; 1 Aura Thief; 1 Stronghold Zeppelin; 2 Curiosity; 2 Seal of Removal; 1 Dominate; 1 Psionic Entity; 16 Island; 1 Faerie Conclave"),
        // His old servant and his successor are both here, and any of them may be thrown away to make him larger.
        new("Volrath the Fallen", "Which of Me Said That?", "3 Volrath the Fallen; 1 Ascendant Evincar; 1 Commander Greven il-Vec; 2 Rathi Assassin; 1 Rathi Intimidator; 2 Phyrexian Prowler; 1 Bone Shredder; 1 Stronghold Assassin; 1 Body Snatcher; 2 Spineless Thug; 2 Dark Ritual; 2 Vicious Hunger; 2 Seal of Doom; 1 Diabolic Edict; 1 Worn Powerstone; 15 Swamp; 1 Volrath's Stronghold; 1 Rath's Edge"),
        // All the hydras there have been, behind a wall until they are awake.
        new("Ancient Hydra", "Whose Turn to Bite?", "4 Ancient Hydra; 2 Spitting Hydra; 2 Molten Hydra; 1 Rock Hydra; 1 Balduvian Hydra; 1 Two-Headed Dragon; 1 Laccolith Titan; 2 Laccolith Warrior; 1 Arc Mage; 2 Flowstone Wall; 2 Seal of Fire; 1 Arc Lightning; 1 Earthquake; 2 Fire Diamond; 17 Mountain"),
        // Nothing here means to stay long, and nothing needs to.
        new("Blastoderm", "Gone by Thursday", "4 Blastoderm; 2 Skyshroud Ridgeback; 2 Woodripper; 2 Skyshroud Cutter; 1 Skyshroud Behemoth; 1 Rhox; 2 Pouncing Jaguar; 2 Albino Troll; 1 Skyshroud Troll; 1 Stampede Driver; 2 Skyshroud Elf; 1 Saproling Burst; 1 Seal of Strength; 1 Skyshroud Claim; 16 Forest; 1 Treetop Village"),
    ];
}

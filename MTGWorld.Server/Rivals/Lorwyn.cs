namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Lorwyn.</summary>
static class LorwynRivals
{
    public static readonly Rival[] All =
    [
        // She tells the big ones to sit, the lookout sends for more of her, and the rest of the village runs past their ankles.
        new("Goldmeadow Harrier", "Sit Down, Big Fellow", "4 Goldmeadow Harrier; 3 Goldmeadow Lookout; 3 Goldmeadow Dodger; 2 Kithkin Healer; 3 Kinsbaile Skirmisher; 2 Kithkin Greatheart; 2 Cenn's Heir; 2 Springjack Knight; 1 Wizened Cenn; 1 Brigid, Hero of Kinsbaile; 17 Plains"),
        // A river full of things that do their good deed as they arrive, and may not stay.
        new("Mulldrifter", "Just Passing Over", "4 Mulldrifter; 3 Aethersnipe; 3 Man-o'-War; 3 Silvergill Adept; 2 Deeptread Merrow; 2 Streambed Aquitects; 1 Merrow Reejerey; 1 Air Elemental; 1 Guile; 2 Repulse; 1 Ponder; 17 Island"),
        // Everything here bites on the way in, and the graveyard is only where it waits to do so again.
        new("Shriekmaw", "Two Mouths to Feed", "4 Shriekmaw; 3 Ravenous Rats; 2 Skeletal Changeling; 2 Phyrexian Rager; 2 Gravedigger; 3 Warren Pilferers; 1 Nekrataal; 1 Mournwhelk; 1 Dread; 2 Nameless Inversion; 2 Makeshift Mannequin; 17 Swamp"),
        // Her steps want mana, and the third sets fire to the road: so there are Mountains, and Elementals to keep her company.
        new("Ashling the Pilgrim", "The Third Step Burns", "4 Ashling the Pilgrim; 3 Flamekin Harbinger; 2 Smokebraider; 3 Soulbright Flamekin; 2 Flamekin Brawler; 2 Inner-Flame Acolyte; 2 Ceaseless Searblades; 1 Incandescent Soulstoke; 1 Hostility; 2 Tarfire; 1 Lash Out; 17 Mountain"),
        // Broad backs hit hard beside him, so nearly everything he leads is thicker than it is strong, and most of it is a tree.
        new("Doran, the Siege Tower", "Judge Me by My Bark", "3 Doran, the Siege Tower; 4 Treefolk Harbinger; 2 Wall of Roots; 2 Battlewand Oak; 2 Black Poplar Shaman; 2 Bog-Strider Ash; 2 Cloudcrown Oak; 1 Dauntless Dourbark; 1 Oakgnarl Warrior; 1 Timber Protector; 2 Nameless Inversion; 1 Swords to Plowshares; 3 Llanowar Wastes; 3 Brushland; 1 Caves of Koilos; 7 Forest; 2 Swamp; 1 Plains"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Weatherlight.</summary>
static class WeatherlightRivals
{
    public static readonly Rival[] All =
    [
        // Killed, it is shuffled back in to be drawn again; till then nothing without wings comes near.
        new("Alabaster Dragon", "Admired from Below", "3 Alabaster Dragon; 3 Mistmoon Griffin; 1 Archangel; 1 Serra Angel; 2 Thunder Spirit; 2 Wall of Swords; 2 Longbow Archer; 1 Wild Aesthir; 1 Moat; 1 Serra Aviary; 2 Empyrial Armor; 2 Swords to Plowshares; 2 Marble Diamond; 16 Plains; 1 Kjeldoran Outpost"),
        // One bite, one card: the rest of the deck only holds the door for her.
        new("Ophidian", "Something in the Lace", "4 Ophidian; 3 Man-o'-War; 2 Phantom Warrior; 2 Suq'Ata Firewalker; 1 Rainbow Efreet; 1 Reveka, Wizard Savant; 2 Cloud Elemental; 2 Waterspout Djinn; 2 Control Magic; 2 Counterspell; 1 Force of Will; 1 Unsummon; 2 Quicksand; 15 Island"),
        new("Gallowbraid", "A Pound of Flesh a Day", "3 Gallowbraid; 2 Morinfen; 2 Nekrataal; 2 Shadow Rider; 2 Fallen Askari; 2 Hidden Horror; 1 Bone Dancer; 1 Abyssal Gatekeeper; 3 Dark Ritual; 2 Drain Life; 1 Spinning Darkness; 1 Dark Banishing; 1 Necromancy; 15 Swamp; 2 Ebon Stronghold"),
        // He is as great as all that stands idle around him: land, machines and men.
        new("Maraxus of Keld", "Everything He Owns", "3 Maraxus of Keld; 2 Keldon Warlord; 1 Thundermare; 2 Talruum Minotaur; 3 Viashino Sandstalker; 2 Bogardan Firefiend; 2 Phyrexian War Beast; 3 Phyrexian Walker; 2 Fire Diamond; 1 Lightning Bolt; 1 Incinerate; 1 Kaervek's Torch; 14 Mountain; 3 Mishra's Factory"),
        // Mana for squirrels, and Kaysa and Pendelhaven to make something of them.
        new("Liege of the Hollows", "A Squirrel for Every Acorn", "4 Liege of the Hollows; 2 Kaysa; 1 Autumn Willow; 1 Gaea's Liege; 3 Fyndhorn Elves; 2 Fyndhorn Elder; 3 River Boa; 2 Uktabi Orangutan; 2 Redwood Treefolk; 1 Natural Order; 1 Waiting in the Weeds; 1 Wild Growth; 16 Forest; 1 Pendelhaven"),
    ];
}

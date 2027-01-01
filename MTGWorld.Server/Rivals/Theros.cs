namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Theros.</summary>
static class TherosRivals
{
    public static readonly Rival[] All =
    [
        // No blade has ever gone through that fleece, as the swords around its den can tell; the rest of the cats have come to live where it's safe.
        new("Fleecemane Lion", "Swords Left at the Den", "4 Fleecemane Lion; 2 Savannah Lions; 2 Leonin Snarecaster; 2 Ajani's Pridemate; 2 Qasali Pridemage; 2 Voyaging Satyr; 2 Boon Satyr; 2 Call of the Conclave; 2 Nylea's Emissary; 2 Selesnya Charm; 1 Time to Feed; 1 Nessian Asp; 4 Temple Garden; 4 Sunpetal Grove; 4 Forest; 4 Plains"),
        // She is only there when enough of the sea believes in her, so first come the tritons, and then whatever lives under them.
        new("Thassa, God of the Sea", "The Tide Is in No Hurry", "3 Thassa, God of the Sea; 3 Triton Shorethief; 3 Omenspeaker; 3 Wavecrash Triton; 2 Vaporkin; 2 Nimbus Naiad; 2 Thassa's Emissary; 1 Master of Waves; 1 Bident of Thassa; 1 Shipbreaker Kraken; 2 Voyage's End; 17 Island"),
        // First the flash, then the count of the cards in your hand: that's how far off the storm is.
        new("Stormbreath Dragon", "Count the Seconds", "4 Stormbreath Dragon; 2 Firedrinker Satyr; 2 Arena Athlete; 2 Dragon Hatchling; 2 Two-Headed Cerberus; 2 Chandra's Phoenix; 2 Borderland Minotaur; 3 Ember Swallower; 1 Hammer of Purphoros; 1 Mizzium Mortars; 2 Lightning Strike; 17 Mountain"),
        // Everything here either makes mana or eats with it, and five mouths can have five different creatures at once.
        new("Polukranos, World Eater", "The World, and Then Dessert", "3 Polukranos, World Eater; 3 Elvish Mystic; 2 Voyaging Satyr; 2 Sylvan Caryatid; 2 Karametra's Acolyte; 2 Mistcutter Hydra; 2 Boon Satyr; 2 Nylea's Disciple; 2 Arbor Colossus; 2 Nessian Asp; 1 Nemesis of Mortals; 1 Time to Feed; 1 Nykthos, Shrine to Nyx; 15 Forest"),
        // The more black there is on the table, the more it costs you when he comes by; and Erebos lets him come by again.
        new("Gray Merchant of Asphodel", "Exact Change for the Underworld", "4 Gray Merchant of Asphodel; 3 Baleful Eidolon; 2 Vampire Nighthawk; 2 Geralf's Messenger; 2 Insatiable Harpy; 2 Disciple of Phenax; 1 Erebos, God of the Dead; 1 Whip of Erebos; 2 Hero's Downfall; 2 Pharika's Cure; 1 Read the Bones; 1 March of the Returned; 17 Swamp"),
    ];
}

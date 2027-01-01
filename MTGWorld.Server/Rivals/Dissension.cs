namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Dissension.</summary>
static class DissensionRivals
{
    public static readonly Rival[] All =
    [
        // Half of all but the demons burns on either side, so some of his company are demons, and the rest are paid for.
        new("Rakdos the Defiler", "Half of Everything Burns", "3 Rakdos the Defiler; 3 Rakdos Guildmage; 2 Rakdos Ickspitter; 2 Jagged Poppet; 2 Hellhole Rats; 1 Lyzolda, the Blood Witch; 2 Grinning Demon; 1 Seizan, Perverter of Truth; 2 Lightning Bolt; 2 Terror; 1 Wrecking Ball; 2 Rakdos Signet; 3 Rakdos Carnarium; 7 Swamp; 7 Mountain"),
        // His own court pays less, yours pays more, and his ministers see to it that nobody leaves their seat.
        new("Grand Arbiter Augustin IV", "The Court Will Not Rise", "4 Grand Arbiter Augustin IV; 3 Azorius First-Wing; 3 Azorius Guildmage; 2 Court Hussar; 2 Minister of Impediments; 2 Soulsworn Jury; 2 Sky Hussar; 1 Windreaver; 1 Paladin of Prahv; 2 Faith's Fetters; 1 Condemn; 3 Azorius Chancery; 1 Prahv, Spires of Order; 7 Plains; 6 Island"),
        // Nothing but creatures: every green one finds the next, and every blue one draws it.
        new("Momir Vig, Simic Visionary", "One Thing Grows Another", "3 Momir Vig, Simic Visionary; 2 Llanowar Elves; 3 Coiling Oracle; 2 Simic Initiate; 2 Aquastrand Spider; 2 Plaxcaster Frogling; 2 Assault Zeppelid; 2 Cytoplast Root-Kin; 2 Patagia Viper; 1 Experiment Kraj; 1 Simic Ragworm; 1 Simic Sky Swallower; 3 Simic Growth Chamber; 8 Forest; 6 Island"),
        // She names what you hold, and something else with wings comes at her call.
        new("Isperia the Inscrutable", "She Knows Your Hand", "3 Isperia the Inscrutable; 3 Azorius First-Wing; 2 Mistral Charger; 2 Pride of the Clouds; 2 Court Hussar; 1 Windreaver; 1 Sky Hussar; 1 Serra Angel; 1 Air Elemental; 1 Celestial Ancient; 1 Keiga, the Tide Star; 1 Peek; 2 Swords to Plowshares; 2 Azorius Signet; 3 Azorius Chancery; 7 Plains; 7 Island"),
        // It asks for two cards, and here they are: some burn as they are thrown, one always comes back, and an empty hand is what its friends like best.
        new("Avatar of Discord", "Two Cards, Thrown Away", "4 Avatar of Discord; 3 Gobhobbler Rats; 3 Rakdos Guildmage; 2 Drekavac; 2 Jagged Poppet; 2 Demon's Jester; 2 Rakdos Pit Dragon; 1 Squee, Goblin Nabob; 2 Fiery Temper; 2 Cackling Flames; 2 Rakdos Carnarium; 8 Swamp; 7 Mountain"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Guilds of Ravnica.</summary>
static class GuildsRivals
{
    public static readonly Rival[] All =
    [
        // Little spells by the handful: everything in the room is set off by them, and the third in a turn brings the bird back.
        new("Arclight Phoenix", "Third Spark's the Charm", "4 Arclight Phoenix; 3 Monastery Swiftspear; 3 Young Pyromancer; 2 Guttersnipe; 1 Electrostatic Field; 3 Lava Coil; 2 Fiery Impulse; 2 Galvanic Bombardment; 2 Expedite; 2 Tormenting Voice; 16 Mountain"),
        // It pays in life to choose what comes next, so its friends drink some back, and a chill or two likes it better in the graveyard.
        new("Doom Whisperer", "Lean Closer, I'll Tell You", "3 Doom Whisperer; 3 Blood Operative; 3 Whispering Snitch; 3 Barrier of Bones; 2 Vampire Nighthawk; 1 Mindwrack Demon; 1 Gray Merchant of Asphodel; 2 Creeping Chill; 2 Doom Blade; 2 Price of Fame; 1 Deadly Visit; 17 Swamp"),
        // The whole legion learns from whoever is strongest, and she is in front.
        new("Aurelia, Exemplar of Justice", "Watch Me, Then Do That", "3 Aurelia, Exemplar of Justice; 3 Boros Challenger; 2 Swiftblade Vindicator; 2 Sunhome Stalwart; 2 Healer's Hawk; 2 Legion Warboss; 2 Tajic, Legion's Edge; 1 Blade Instructor; 1 Truefire Captain; 1 Hammer Dropper; 1 Parhelion Patrol; 2 Justice Strike; 1 Lightning Helix; 4 Sacred Foundry; 2 Clifftop Retreat; 1 Inspiring Vantage; 5 Plains; 5 Mountain"),
        // Any reason to tap her will do: a drum, a saproling, a centaur to call. Each time one more soldier joins.
        new("Emmara, Soul of the Accord", "Everybody Lend a Hand", "4 Emmara, Soul of the Accord; 2 Selesnya Evangel; 2 Springleaf Drum; 2 Conclave Guildmage; 2 Vernadi Shieldmate; 1 Ledev Champion; 2 Sworn Companions; 2 Ledev Guardian; 2 Rosemane Centaur; 1 Venerated Loxodon; 1 Trostani Discordant; 1 Glare of Subdual; 1 Conclave Tribunal; 4 Temple Garden; 2 Sunpetal Grove; 1 Tranquil Expanse; 5 Forest; 5 Plains"),
        // Specters over the rooftops, and each that gets through goes home with something of yours.
        new("Thief of Sanity", "You Won't Miss What You Forget", "4 Thief of Sanity; 2 Nightveil Specter; 1 Hypnotic Specter; 1 Blizzard Specter; 1 Fell Specter; 2 Dimir Spybug; 2 Nightveil Sprite; 1 House Guildmage; 1 Burglar Rat; 1 Etrata, the Silencer; 2 Thought Erasure; 2 Doom Blade; 1 Price of Fame; 1 Artful Takedown; 1 Notion Rain; 4 Watery Grave; 2 Drowned Catacomb; 1 Dimir Guildgate; 5 Island; 5 Swamp"),
    ];
}

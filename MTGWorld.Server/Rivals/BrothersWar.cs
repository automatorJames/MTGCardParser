namespace MTGWorld.Server;

/// <summary>The decks of the creatures of The Brothers' War.</summary>
static class BrothersWarRivals
{
    public static readonly Rival[] All =
    [
        // Every machine he has is twice the machine with him at the bench, and if one works he builds another.
        new("Urza, Prince of Kroog", "Measure Twice, Build Two", "3 Urza, Prince of Kroog; 3 Yotian Frontliner; 2 Combat Courier; 2 Ornithopter; 2 Coastal Bulwark; 3 Scrapwork Cohort; 2 Reconstructed Thopter; 2 Steel Seraph; 2 Autonomous Assembler; 1 Platoon Dispenser; 1 Swords to Plowshares; 1 Prison Sentence; 5 Plains; 4 Island; 2 Glacial Fortress; 2 Tranquil Cove; 2 Razortide Bridge; 1 Adarkar Wastes"),
        // Nothing he digs up stays buried: the scrap comes back for one more charge, dragon engines with it.
        new("Mishra, Tamer of Mak Fawa", "The Scrap Comes Back", "3 Mishra, Tamer of Mak Fawa; 3 Scrapwork Mutt; 3 Ashnod's Harvester; 2 Razorlash Transmogrant; 2 Dragon Engine; 2 Junkyard Genius; 2 Scrapwork Rager; 3 Mishra's Juggernaut; 1 Su-Chi; 1 Penregon Strongbull; 1 Terminate; 1 Obliterating Bolt; 5 Swamp; 5 Mountain; 2 Bloodfell Caves; 2 Drossforge Bridge; 2 Dragonskull Summit"),
        // It comes small and early or whole and late, and either way it drinks; two more wurms follow in its tunnel.
        new("Phyrexian Fleshgorger", "Comes in Two Sizes", "3 Phyrexian Fleshgorger; 3 Goring Warplow; 3 Gnawing Vermin; 2 Gixian Infiltrator; 2 Gifted Aetherborn; 4 Phyrexian Rager; 1 Vampire Nighthawk; 1 Gixian Puppeteer; 1 Massacre Wurm; 2 Go for the Throat; 1 Infernal Grasp; 17 Swamp"),
        // The mine, the tower and the power plant, each with its worker, all toiling for the day the big one rolls out.
        new("Cityscape Leveler", "Planning Permission Granted", "4 Cityscape Leveler; 3 Mine Worker; 3 Tower Worker; 3 Power Plant Worker; 2 Stone Retrieval Unit; 2 Thran Spider; 2 Steel Wall; 1 Su-Chi; 1 Worn Powerstone; 1 Goblin Firebomb; 1 Scour from Existence; 4 Urza's Mine; 4 Urza's Tower; 4 Urza's Power Plant; 3 Mishra's Foundry; 2 Mishra's Factory"),
        // His faithful slip past every guard, and each that gets through whispers him a secret for a drop of life.
        new("Gix, Yawgmoth Praetor", "One Drop Per Secret", "3 Gix, Yawgmoth Praetor; 2 Changeling Outcast; 2 Vicious Conquistador; 3 Dauthi Horror; 2 Dauthi Slayer; 1 Dauthi Marauder; 2 Vampire Interloper; 2 Nezumi Cutthroat; 1 Priest of Gix; 1 Hypnotic Specter; 1 Gixian Skullflayer; 1 Gixian Puppeteer; 1 Gix's Caress; 1 Cut Down; 1 Go for the Throat; 16 Swamp"),
    ];
}

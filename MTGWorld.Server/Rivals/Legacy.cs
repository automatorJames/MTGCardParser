namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Urza's Legacy.</summary>
static class LegacyRivals
{
    public static readonly Rival[] All =
    [
        // Nothing of hers is touched while she watches, and Worship asks no more than one creature that nothing can touch.
        new("Mother of Runes", "Not While I'm Sitting Here", "4 Mother of Runes; 1 Disciple of Law; 2 Defender of Law; 2 Angelic Curator; 2 Pegasus Charger; 2 Radiant's Dragoons; 2 Radiant, Archangel; 1 Karmic Guide; 1 Opal Champion; 2 Radiant's Judgment; 1 Swords to Plowshares; 1 Glorious Anthem; 1 Rune of Protection: Red; 1 Worship; 15 Plains; 1 Forbidding Watchtower; 1 Drifting Meadow"),
        // Nobody can stop a beeble where there is an artifact to play with, so they bring one as a present.
        new("Bouncing Beebles", "They Get In Everywhere", "4 Bouncing Beebles; 3 Cloud of Faeries; 1 Weatherseed Faeries; 1 Thornwind Faeries; 1 Walking Sponge; 2 Raven Familiar; 2 Fleeting Image; 2 Vigilant Drake; 1 King Crab; 1 Palinchron; 2 Snap; 1 Boomerang; 1 Levitation; 1 Jinxed Idol; 16 Island; 1 Faerie Conclave"),
        // Everyone in it is of more use sick than well, the Autocrat's serfs first.
        new("Phyrexian Plaguelord", "Give Till It Hurts", "4 Phyrexian Plaguelord; 2 Phyrexian Defiler; 2 Phyrexian Debaser; 1 Phyrexian Denouncer; 2 Bone Shredder; 2 Sengir Autocrat; 1 Priest of Gix; 1 Phyrexian Ghoul; 1 Abyssal Horror; 1 Unearth; 1 Swat; 1 Diabolic Edict; 1 No Mercy; 1 Subversion; 2 Dark Ritual; 15 Swamp; 1 Phyrexian Tower; 1 Spawning Pool"),
        // What breaks comes back as something else.
        new("Goblin Welder", "It Was Like That Before", "4 Goblin Welder; 3 Thran War Machine; 2 Ticking Gnomes; 1 Jhoira's Toolbox; 2 Juggernaut; 1 Triskelion; 1 Tetravus; 1 Beast of Burden; 1 Avalanche Riders; 1 Ghitu Slinger; 2 Lightning Bolt; 1 Parch; 1 Memory Jar; 1 Grim Monolith; 1 Fire Diamond; 15 Mountain; 1 Ghitu Encampment; 1 Smoldering Crater"),
        // The hermit and four squirrels, and under a Coat of Arms every squirrel is a bear.
        new("Deranged Hermit", "There Are Five of Us in Here", "4 Deranged Hermit; 3 Llanowar Elves; 2 Priest of Titania; 1 Multani's Acolyte; 2 Yavimaya Granger; 2 Simian Grunts; 1 Lone Wolf; 1 Weatherseed Treefolk; 1 Gang of Elk; 1 Multani, Maro-Sorcerer; 2 Rancor; 1 Might of Oaks; 1 Coat of Arms; 1 Defense of the Heart; 15 Forest; 2 Treetop Village"),
    ];
}

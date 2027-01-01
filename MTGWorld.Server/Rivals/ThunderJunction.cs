namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Outlaws of Thunder Junction.</summary>
static class ThunderJunctionRivals
{
    public static readonly Rival[] All =
    [
        // Every trick is for the audience: cheap spells that make the bird hit harder, most of them drawing the next one.
        new("Slickshot Show-Off", "Hold My Hat", "4 Slickshot Show-Off; 4 Monastery Swiftspear; 2 Kiln Fiend; 1 Rodeo Pyromancers; 4 Crash Through; 3 Expedite; 2 Reckless Charge; 2 Lightning Bolt; 2 Scorching Shot; 16 Mountain"),
        // First something falls out of their hand, then he goes through the pile for what he likes.
        new("Tinybones, the Pickpocket", "Finders, Keepers", "4 Tinybones, the Pickpocket; 1 Tinybones Joins Up; 3 Forsaken Miner; 3 Nezumi Linkbreaker; 2 Treasure Dredger; 3 Hostile Investigator; 1 Vault Plunderer; 2 Mind Rot; 1 Duress; 2 Binding Negotiation; 1 Shoot the Sheriff; 1 Lavaspur Boots; 16 Swamp"),
        // A land is rain, and after rain everything in the garden has more spines.
        new("Bristly Bill, Spine Sower", "Water Twice a Week", "4 Bristly Bill, Spine Sower; 3 Hardbristle Bandit; 2 Bristlepack Sentry; 3 Outcaster Greenblade; 1 Scute Swarm; 1 Ornery Tumblewagg; 3 Bristlebud Farmer; 2 Railway Brawler; 1 Cactarantula; 1 Hardened Scales; 2 Throw from the Saddle; 4 Evolving Wilds; 2 Fabled Passage; 1 Arid Archway; 10 Forest"),
        // Each crime is paid for by the one before it, which he reads out again from the graveyard.
        new("Kaervek, the Punisher", "Repeat Offenses", "4 Kaervek, the Punisher; 3 Vadmir, New Blood; 3 Blood Hustler; 3 Raven of Fell Omens; 2 Rattleback Apothecary; 1 Servant of the Stinger; 2 Overzealous Muscle; 1 Rooftop Assassin; 2 Shoot the Sheriff; 2 Desert's Due; 17 Swamp"),
        // Timber first, then the two of them come over the hill.
        new("Bonny Pall, Clearcutter", "Me and Beau", "3 Bonny Pall, Clearcutter; 2 Sakura-Tribe Elder; 2 Rampant Growth; 2 Growth Spiral; 2 Map the Frontier; 2 Outcaster Greenblade; 2 Giant Beaver; 1 Lumberknot; 1 Goldenhide Ox; 2 Spinewoods Armadillo; 1 Tatyova, Benthic Druid; 2 Failed Fording; 1 Lush Oasis; 4 Thornwood Falls; 1 Lumbering Falls; 7 Forest; 5 Island"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Ravnica Allegiance.</summary>
static class AllegianceRivals
{
    public static readonly Rival[] All =
    [
        // Druids, engineers and a spiral of growth make far more mana than is healthy, and the krasis drinks all of it.
        new("Hydroid Krasis", "Part Jelly, Part Hydra, All Mouths", "3 Hydroid Krasis; 3 Growth Spiral; 3 Incubation Druid; 2 Gyre Engineer; 3 Growth-Chamber Guardian; 2 Aeromunculus; 2 Sharktocrab; 2 Zegana, Utopian Speaker; 1 Frilled Mystic; 1 Biogenic Ooze; 1 Trollbred Guardian; 4 Breeding Pool; 2 Simic Guildgate; 6 Forest; 5 Island"),
        // Everyone in her troupe hits harder while she watches, and whoever dies on stage takes somebody along.
        new("Judith, the Scourge Diva", "Die Beautifully, Darling", "3 Judith, the Scourge Diva; 4 Footlight Fiend; 2 Gutterbones; 3 Fireblade Artist; 2 Rix Maadi Reveler; 2 Priest of Forgotten Gods; 2 Hackrobat; 2 Goblin Gathering; 1 Rakdos Firewheeler; 1 Rakdos, the Showstopper; 2 Bedevil; 4 Blood Crypt; 2 Rakdos Guildgate; 5 Swamp; 5 Mountain"),
        // She has left the Senate, but not the law: honest soldiers and arrests, and nobody casts what they haven't the lands for.
        new("Lavinia, Azorius Renegade", "Outlawed by the Book", "3 Lavinia, Azorius Renegade; 2 Tithe Taker; 2 Hero of Precinct One; 2 Senate Guildmage; 3 Deputy of Detention; 2 Senate Courier; 2 Senate Griffin; 2 Azorius Knight-Arbiter; 2 Sphinx of New Prahv; 1 Azorius Skyguard; 2 Lawmage's Binding; 4 Hallowed Fountain; 2 Azorius Guildgate; 6 Plains; 5 Island"),
        // Every little trick in the graveyard makes it cheaper for the tadpole to become a monster.
        new("Pteramander", "It Was This Big in the Tank", "4 Pteramander; 4 Opt; 2 Faerie Duelist; 2 Sage's Row Savant; 2 Skitter Eel; 2 Windstorm Drake; 1 Chillbringer; 2 Quench; 1 Essence Capture; 2 Arrester's Admonition; 2 Code of Constraint; 16 Island"),
        // For each who dies a spirit rises, and when she falls there are two: the account always comes out even.
        new("Seraph of the Scales", "Weighed, and Paid in Spirits", "3 Seraph of the Scales; 3 Imperious Oligarch; 2 Orzhov Enforcer; 2 Tithe Taker; 1 Pitiless Pontiff; 2 Ministrant of Obligation; 2 Syndicate Messenger; 2 Basilica Bell-Haunt; 1 Teysa Karlov; 1 Grasping Thrull; 2 Mortify; 1 Final Payment; 1 Ethereal Absolution; 4 Godless Shrine; 2 Orzhov Guildgate; 6 Plains; 5 Swamp"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Dominaria United.</summary>
static class DominariaUnitedRivals
{
    public static readonly Rival[] All =
    [
        // Every card you draw costs you two and pays her two, so she has put out a mine that draws one for everybody.
        new("Sheoldred, the Apocalypse", "Please, Draw Another", "4 Sheoldred, the Apocalypse; 3 Phyrexian Rager; 2 Phyrexian Arena; 2 Howling Mine; 3 Evolved Sleeper; 2 Battlefly Swarm; 2 Defiler of Flesh; 1 Phyrexian Gargantua; 3 Cut Down; 1 Extinguish the Light; 16 Swamp; 1 Castle Locthwain"),
        // He has talked somebody famous from every corner of Dominaria into coming, and each makes all the others braver.
        new("Jodah, the Unifier", "Everyone I've Ever Met", "4 Jodah, the Unifier; 3 Llanowar Loamspeaker; 3 Paradise Druid; 2 Relic of Legends; 2 Shanna, Purifying Blade; 2 King Darien XLVIII; 1 Queen Allenal of Ruadach; 1 Meria, Scholar of Antiquity; 1 Ivy, Gleeful Spellthief; 1 Nemata, Primeval Warden; 1 Radha, Coalition Warlord; 1 Soul of Windgrace; 1 Nael, Avizoa Aeronaut; 4 Plaza of Heroes; 3 City of Brass; 3 Mana Confluence; 2 Radiant Grove; 5 Forest"),
        // It grows a head for every mana, so bring all the mana there is; its plainer cousins of Shiv fly along.
        new("Shivan Devastator", "One More Head", "4 Shivan Devastator; 3 Mind Stone; 2 Fire Diamond; 1 Worn Powerstone; 2 Shivan Dragon; 1 Shivan Hellkite; 2 Defiler of Instinct; 2 Flowstone Kavu; 1 Squee, Dubious Monarch; 1 The Elder Dragon War; 2 Fires of Victory; 2 Flowstone Infusion; 16 Mountain; 1 Haven of the Spirit Dragon"),
        // The more that has been said already, the stronger he is, so there is a great deal of talk, all of it cheap.
        new("Haughty Djinn", "Enough About You", "4 Haughty Djinn; 2 Tolarian Terror; 2 Academy Wall; 1 Micromancer; 3 Opt; 3 Consider; 2 Impulse; 2 Tolarian Geyser; 2 Impede Momentum; 2 Essence Scatter; 17 Island"),
        // Lands that get up and walk when asked nicely, and friends who ask them twice.
        new("Llanowar Loamspeaker", "A Word with the Hill", "4 Llanowar Loamspeaker; 2 Llanowar Elves; 2 Voyaging Satyr; 3 Floriferous Vinewall; 1 Vastwood Animist; 2 Magnigoth Sentry; 2 Barkweave Crusher; 2 Embodiment of Insight; 1 Wakeroot Elemental; 1 Elemental Uprising; 2 Sylvan Awakening; 16 Forest; 2 Treetop Village"),
    ];
}

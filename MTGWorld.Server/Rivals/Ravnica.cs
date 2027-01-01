namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Ravnica: City of Guilds.</summary>
static class RavnicaRivals
{
    public static readonly Rival[] All =
    [
        // He tells you everything and charges you for it, so nothing here costs more than three.
        new("Dark Confidant", "Two Life for a Whisper", "4 Dark Confidant; 3 Carnophage; 3 Ravenous Rats; 3 Nantuko Shade; 2 Hypnotic Specter; 2 Bottle Gnomes; 2 Bonesplitter; 2 Duress; 2 Last Gasp; 1 Hymn to Tourach; 16 Swamp"),
        // Three for two on the second turn, his pack behind him, and the conclave's wolf rider to lead it.
        new("Watchwolf", "Lamps Out, Eyes On", "4 Watchwolf; 1 Tolsimir Wolfblood; 2 Loxodon Hierarch; 3 Selesnya Guildmage; 2 Selesnya Evangel; 2 Timber Wolves; 2 Lone Wolf; 2 Veteran Armorer; 2 Scatter the Seeds; 2 Swords to Plowshares; 1 Glare of Subdual; 2 Temple Garden; 2 Selesnya Sanctuary; 7 Forest; 6 Plains"),
        // Whatever dies or is thrown away makes it larger, and it does not stay buried itself.
        new("Golgari Grave-Troll", "Bigger Every Funeral", "3 Golgari Grave-Troll; 2 Greater Mossdog; 2 Golgari Brownscale; 4 Sakura-Tribe Elder; 3 Wild Mongrel; 2 Werebear; 2 Basking Rootwalla; 2 Yavimaya Elder; 1 Genesis; 2 Moldervine Cloak; 17 Forest"),
        // His guild reads your library from the bottom up while the walls hold; then he comes and takes the rest.
        new("Szadek, Lord of Secrets", "The Guild That Isn't There", "3 Szadek, Lord of Secrets; 2 Dimir Guildmage; 2 Dimir Cutpurse; 1 Circu, Dimir Lobotomist; 2 Drift of Phantasms; 2 Vedalken Entrancer; 2 Moroii; 2 Glimpse the Unthinkable; 2 Dimir Signet; 2 Last Gasp; 2 Terror; 1 Ribbons of Night; 2 Watery Grave; 2 Dimir Aqueduct; 7 Island; 6 Swamp"),
        // The legion marches first, and holds the field until its angel comes down.
        new("Razia, Boros Archangel", "Dawn Comes Armed", "2 Razia, Boros Archangel; 2 Firemane Angel; 1 Agrus Kos, Wojek Veteran; 2 Boros Guildmage; 3 Boros Recruit; 2 Boros Swiftblade; 2 Thundersong Trumpeter; 2 Skyknight Legionnaire; 1 Lightning Helix; 1 Lightning Bolt; 2 Faith's Fetters; 2 Boros Signet; 2 Sacred Foundry; 2 Boros Garrison; 7 Mountain; 7 Plains"),
    ];
}

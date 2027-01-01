namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Conflux.</summary>
static class ConfluxRivals
{
    public static readonly Rival[] All =
    [
        // One walks out alone, and everyone who stays at home sends a blessing along.
        new("Noble Hierarch", "One Goes, All Bless", "4 Noble Hierarch; 2 Akrasan Squire; 2 Aven Squire; 2 Sigiled Paladin; 2 Court Archers; 1 Guardians of Akrasa; 1 Giltspire Avenger; 2 Rhox Charger; 2 Waveskimmer Aven; 2 Rafiq of the Many; 2 Battlegrace Angel; 1 Angelic Benediction; 1 Bant Charm; 3 Seaside Citadel; 1 Bant Panorama; 6 Forest; 5 Plains; 1 Island"),
        // Ten mana of every color, two of each: most of the deck looks for lands, and the rest hopes to live until they are there.
        new("Progenitus", "The Soul of Five Worlds", "2 Progenitus; 1 Conflux; 1 Maelstrom Archangel; 1 Fusion Elemental; 3 Matca Rioters; 2 Birds of Paradise; 3 Sakura-Tribe Elder; 2 Wall of Roots; 2 Farseek; 2 Kodama's Reach; 2 Coalition Relic; 1 Spore Burst; 1 Path to Exile; 3 Rupture Spire; 2 Ancient Ziggurat; 1 Terramorphic Expanse; 6 Forest; 2 Plains; 1 Island; 1 Swamp; 1 Mountain"),
        // She gives up one land to find another, and is the stronger for every one left behind; Terravore counts them too.
        new("Knight of the Reliquary", "Every Ruin Remembered", "4 Knight of the Reliquary; 3 Sakura-Tribe Elder; 2 Steward of Valeron; 2 Knight of the White Orchid; 2 Terravore; 2 Kitchen Finks; 1 Tilling Treefolk; 1 Loxodon Hierarch; 1 Rhox Charger; 1 Knight-Captain of Eos; 1 Battlegrace Angel; 2 Path to Exile; 1 Harrow; 2 Windswept Heath; 2 Terramorphic Expanse; 1 Krosan Verge; 1 Flagstones of Trokair; 1 Reliquary Tower; 5 Forest; 5 Plains"),
        // He throws his whole hand away as he lands, so it is full of things that like to be thrown: some burn on the way, and some climb back out.
        new("Malfegor", "All Hands Lost", "3 Malfegor; 2 Hellspark Elemental; 2 Dregscape Zombie; 2 Vithian Stinger; 2 Shambling Remains; 2 Grave Scrabbler; 2 Gathan Raiders; 1 Hell's Thunder; 1 Viscera Dragger; 1 Extractor Demon; 2 Terminate; 2 Fiery Temper; 1 Dark Withering; 2 Blood Crypt; 2 Grixis Panorama; 7 Swamp; 6 Mountain"),
        // A trinket goes back to her hand, and a leviathan of etherium comes out of it.
        new("Master Transmuter", "Trinket into Titan", "4 Master Transmuter; 3 Etherium Sculptor; 2 Steel Wall; 2 Frogmite; 2 Master of Etherium; 2 Esperzoa; 2 Myr Enforcer; 1 Solemn Simulacrum; 1 Triskelion; 1 Platinum Angel; 2 Inkwell Leviathan; 2 Thirst for Knowledge; 4 Seat of the Synod; 2 Darksteel Citadel; 10 Island"),
    ];
}

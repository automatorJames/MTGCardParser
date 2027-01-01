namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Ikoria: Lair of Behemoths.</summary>
static class IkoriaRivals
{
    public static readonly Rival[] All =
    [
        // Nothing in the den costs more than two but the den mother herself, and whatever is lost by day she calls back at night.
        new("Lurrus of the Dream-Den", "Nine Lives for Two Mana", "4 Lurrus of the Dream-Den; 3 Serrated Scorpion; 2 Garrison Cat; 3 Savai Sabertooth; 2 Felidar Cub; 2 Leonin of the Lost Pride; 2 Selfless Spirit; 2 Orzhov Enforcer; 2 Heartless Act; 2 Dire Tactics; 4 Scoured Barrens; 2 Temple of Silence; 5 Plains; 5 Swamp"),
        // Everybody here does something on the way in, so it takes them all up into the clouds and lets them come in again.
        new("Yorion, Sky Nomad", "Gone by Dusk, Home by Dawn", "3 Yorion, Sky Nomad; 2 Thraben Inspector; 2 Omen of the Sea; 2 Omen of the Sun; 2 Glass Casket; 3 Cloudkin Seer; 2 Reflector Mage; 2 Watertrap Weaver; 2 Fairgrounds Warden; 1 Skycat Sovereign; 1 Felidar Guardian; 1 Elite Guardmage; 4 Tranquil Cove; 2 Temple of Enlightenment; 6 Plains; 5 Island"),
        // Toys with a button that nobody would pay to press, until a fox comes by who takes two off the price.
        new("Zirda, the Dawnwaker", "Two Off Everything", "4 Zirda, the Dawnwaker; 3 Flourishing Fox; 2 Jousting Dummy; 2 Suspicious Bookcase; 2 Aegis Automaton; 2 Welder Automaton; 2 War Screecher; 2 Legion Guildmage; 1 Cogwork Assembler; 1 Master Trinketeer; 2 Fire Prophecy; 4 Wind-Scarred Crag; 1 Temple of Triumph; 6 Plains; 6 Mountain"),
        // Cat, dinosaur and nightmare, one on top of another, and each new layer comes with another bite.
        new("Snapdax, Apex of the Hunt", "Part Cat, Part Cat-astrophe", "3 Snapdax, Apex of the Hunt; 2 Serrated Scorpion; 2 Savai Sabertooth; 2 Helica Glider; 2 Forbidden Friendship; 2 Cubwarden; 1 Regal Leosaur; 1 Necropanther; 1 Huntmaster Liger; 1 Pyroceratops; 1 Savai Thundermane; 1 Mythos of Snapdax; 2 Heartless Act; 1 Fire Prophecy; 1 Savai Crystal; 4 Savai Triome; 3 Nomad Outpost; 2 Scoured Barrens; 2 Wind-Scarred Crag; 1 Bloodfell Caves; 2 Plains; 1 Swamp; 2 Mountain"),
        // It grows on whatever small thing is standing about, and then there are no more artifacts in the room.
        new("Gemrazer", "Bull in a Crystal Shop", "4 Gemrazer; 4 Essence Symbiote; 3 Humble Naturalist; 2 Almighty Brushwagg; 2 Mosscoat Goriak; 1 Glowstone Recluse; 2 Migratory Greathorn; 2 Auspicious Starrix; 1 Kogla, the Titan Ape; 2 Ram Through; 17 Forest"),
    ];
}

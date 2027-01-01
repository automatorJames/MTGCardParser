namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Dominaria.</summary>
static class DominariaRivals
{
    public static readonly Rival[] All =
    [
        // Serra's flock and New Benalia's knights, who hold the line until morning; every other angel is better for her being there.
        new("Lyra Dawnbringer", "The Sun Comes Up Anyway", "4 Lyra Dawnbringer; 2 Serra Angel; 1 Shalai, Voice of Plenty; 1 Archangel of Thune; 1 Danitha Capashen, Paragon; 2 Knight of Grace; 3 Mesa Unicorn; 2 Serra Disciple; 2 Pegasus Courser; 2 History of Benalia; 2 Seal Away; 1 On Serra's Wings; 16 Plains; 1 Memorial to Glory"),
        // She finds any color you could ask for, and has friends from everywhere who grow with each one she brings.
        new("Llanowar Envoy", "She Speaks Five Languages", "4 Llanowar Envoy; 3 Llanowar Scout; 2 Llanowar Elves; 3 Tajuru Stalwart; 3 Woodland Wanderer; 2 Etched Oracle; 1 Skyreach Manta; 1 Suntouched Myr; 1 Utopia Tree; 1 Oasis Ritualist; 1 Prophetic Prism; 1 Gift of Growth; 15 Forest; 2 Unknown Shores"),
        // All of it goes into the bog one way or another, and once the tide stands up, all of it comes back out.
        new("Muldrotha, the Gravetide", "Nothing Stays Sunk", "3 Muldrotha, the Gravetide; 2 Sakura-Tribe Elder; 2 Satyr Wayfinder; 2 Coiling Oracle; 1 Sylvan Caryatid; 2 Mulldrifter; 1 Eternal Witness; 1 Ravenous Chupacabra; 1 Shriekmaw; 1 World Shaper; 1 Seal of Doom; 1 Executioner's Capsule; 1 The Eldest Reborn; 1 Time of Ice; 2 Grow from the Ashes; 5 Forest; 3 Swamp; 3 Island; 2 Opulent Palace; 1 Tainted Wood; 1 Woodland Cemetery; 1 Hinterland Harbor; 1 Evolving Wilds; 1 Terramorphic Expanse"),
        // Goblins who know to duck, behind the one who doesn't look where it lands.
        new("Goblin Chainwhirler", "Stand Well Back", "4 Goblin Chainwhirler; 2 Skirk Prospector; 2 Goblin Wardriver; 2 Mardu Scout; 2 Bloodstone Goblin; 2 Goblin Rabblemaster; 1 Goblin Chieftain; 1 Squee, the Immortal; 1 Goblin Heelcutter; 2 Siege-Gang Commander; 2 Shivan Fire; 1 Goblin Barrage; 1 Chain Lightning; 17 Mountain"),
        // Nobody signed him aboard, and nobody can say how many children there are now; each one that goes is a small grief to you.
        new("Slimefoot, the Stowaway", "Not on the Manifest", "4 Slimefoot, the Stowaway; 3 Sporecrown Thallid; 3 Yavimaya Sapherd; 3 Deathbloom Thallid; 2 Saproling Migration; 1 Thallid Soothsayer; 1 Thallid Omnivore; 1 Spore Swarm; 1 Tendershoot Dryad; 1 Mycoloth; 1 Cast Down; 1 Vicious Offering; 1 Fungal Infection; 7 Forest; 6 Swamp; 2 Woodland Cemetery; 2 Foul Orchard"),
    ];
}

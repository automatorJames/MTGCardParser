namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Theros Beyond Death.</summary>
static class BeyondDeathRivals
{
    public static readonly Rival[] All =
    [
        // Somebody gains a little life every time anything happens, and the sun sees to it that they grow.
        new("Heliod, Sun-Crowned", "Up Before Everyone", "3 Heliod, Sun-Crowned; 4 Ajani's Pridemate; 3 Soul's Attendant; 3 Healer's Hawk; 2 Daxos, Blessed by the Sun; 2 Alseid of Life's Bounty; 1 Linden, the Steadfast Queen; 2 Archon of Sun's Grace; 2 Omen of the Sun; 2 Banishing Light; 16 Plains"),
        // She stalls behind turtles and looks for the one pearl that matters. Now and then a library does run out.
        new("Thassa's Oracle", "The Pearl Says No", "4 Thassa's Oracle; 3 Omenspeaker; 3 Towering-Wave Mystic; 2 Riptide Turtle; 2 Drowner of Secrets; 1 Callaphe, Beloved of the Sea; 2 Nyxborn Seaguard; 2 Triton Waverider; 2 Omen of the Sea; 2 Sweet Oblivion; 17 Island"),
        // Every hero who falls beside him leaves a satyr or two; the rest is red mana for his axe.
        new("Anax, Hardened in the Forge", "Satyrs All the Way Down", "3 Anax, Hardened in the Forge; 3 Careless Celebrant; 2 Underworld Rage-Hound; 2 Goblin Chainwhirler; 2 Tectonic Giant; 2 Fanatic of Mogis; 2 Heroes of the Revel; 2 Nyxborn Brute; 1 Purphoros, Bronze-Blooded; 2 Satyr's Cunning; 1 Omen of the Forge; 1 Iroas's Blessing; 17 Mountain"),
        // Everything is eaten: their hand, his own library, and five cards more each time he climbs out.
        new("Kroxa, Titan of Death's Hunger", "Are You Going to Finish That", "4 Kroxa, Titan of Death's Hunger; 4 Stitcher's Supplier; 3 Mire Triton; 3 Burglar Rat; 2 Underworld Rage-Hound; 2 Woe Strider; 2 Phoenix of Ash; 2 Drag to the Underworld; 1 Funeral Rites; 3 Temple of Malice; 3 Blood Crypt; 7 Swamp; 4 Mountain"),
        // Lands on the table and leaves in the graveyard, until there is enough of both for him to stand up.
        new("Uro, Titan of Nature's Wrath", "Older Than the Coastline", "4 Uro, Titan of Nature's Wrath; 4 Satyr Wayfinder; 3 Ilysian Caryatid; 2 Skola Grovedancer; 2 Growth Spiral; 2 The Binding of the Titans; 2 Courser of Kruphix; 3 Voracious Typhon; 1 Nessian Boar; 3 Temple of Mystery; 3 Breeding Pool; 7 Forest; 4 Island"),
    ];
}

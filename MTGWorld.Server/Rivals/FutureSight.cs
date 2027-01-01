namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Future Sight.</summary>
static class FutureSightRivals
{
    public static readonly Rival[] All =
    [
        // One of every kind of card, each of them soon dead and all of them counted, with the rest of the family at the same table.
        new("Tarmogoyf", "Six Kinds of Dead", "4 Tarmogoyf; 2 Lhurgoyf; 1 Terravore; 2 Sakura-Tribe Elder; 3 Wild Mongrel; 2 Werebear; 2 Penumbra Spider; 2 Call of the Herd; 2 Chromatic Star; 2 Mishra's Bauble; 1 Seal of Strength; 4 Terramorphic Expanse; 13 Forest"),
        // Whatever land you brought is a mountain now. It is no trouble for those who only ever had mountains.
        new("Magus of the Moon", "It's All Mountains Now", "4 Magus of the Moon; 1 Blood Moon; 2 Magus of the Scroll; 1 Magus of the Arena; 3 Prodigal Pyromancer; 2 Mogg War Marshal; 3 Keldon Marauders; 2 Avalanche Riders; 1 Jaya Ballard, Task Mage; 2 Lightning Bolt; 2 Spitting Earth; 17 Mountain"),
        // Every swamp makes him larger, and much else here counts them too.
        new("Korlash, Heir to Blackblade", "All This Mud Is Mine", "4 Korlash, Heir to Blackblade; 2 Nightmare Lash; 2 Tendrils of Corruption; 1 Corrupt; 2 Stromgald Crusader; 2 Withered Wretch; 1 Lord of the Undead; 2 Skulking Knight; 2 Mass of Ghouls; 2 Gravedigger; 1 Nightmare; 1 Magus of the Coffers; 18 Swamp"),
        // Nothing of yours stays where you put it, and something with wings goes by meanwhile.
        new("Venser, Shaper Savant", "You Were Never Here", "4 Venser, Shaper Savant; 3 Riftwing Cloudskate; 3 Man-o'-War; 2 Looter il-Kor; 2 Spiketail Drakeling; 1 Teferi, Mage of Zhalfir; 2 Serra Sphinx; 1 Draining Whelk; 2 Repulse; 2 Venser's Diffusion; 1 Cancel; 17 Island"),
        // The healers of Samite, each undoing a little of the harm, until their angels have won without any.
        new("Oriss, Samite Guardian", "Nobody Gets Hurt", "4 Oriss, Samite Guardian; 3 Samite Healer; 1 Orim, Samite Healer; 2 Master Apothecary; 2 D'Avenant Healer; 2 Doubtless One; 1 Cho-Manno, Revolutionary; 2 Serra Avenger; 2 Serra Angel; 2 Temporal Isolation; 1 Griffin Guide; 1 Sunlance; 17 Plains"),
    ];
}

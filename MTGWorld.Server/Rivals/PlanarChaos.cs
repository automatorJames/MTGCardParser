namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Planar Chaos.</summary>
static class PlanarChaosRivals
{
    public static readonly Rival[] All =
    [
        // Everything comes to the table face down, and one of those dull little things is an angel. Coal Stoker pays for her anger.
        new("Akroma, Angel of Fury", "Guess Who's Face Down", "3 Akroma, Angel of Fury; 3 Battering Craghorn; 2 Skirk Commando; 3 Skirk Marauder; 2 Blistering Firecat; 2 Coal Stoker; 1 Snapping Thragg; 2 Pardic Dragon; 1 Imperial Hellkite; 2 Sudden Shock; 1 Rift Bolt; 1 Lightning Axe; 17 Mountain"),
        // The cat who was bitten in Crovax's place, in the company she keeps now: vampires, other black cats, and the man himself.
        new("Mirri the Cursed", "Bitten in His Place", "3 Mirri the Cursed; 1 Entrails Feaster; 2 Urborg Panther; 1 Vampire Hounds; 2 Nightshade Assassin; 2 Big Game Hunter; 1 Crovax the Cursed; 1 Purraj of Urborg; 2 Sengir Vampire; 1 Sengir Nosferatu; 2 Vampiric Link; 1 Midnight Charm; 2 Sudden Death; 2 Tendrils of Corruption; 17 Swamp"),
        // She opens the door each morning and whatever was waiting comes in, which for her is a kraken. What it waits for without her is time.
        new("Braids, Conjurer Adept", "The Door Is Open", "4 Braids, Conjurer Adept; 2 Looter il-Kor; 2 Dream Stalker; 2 Fledgling Mawcor; 2 Riftwing Cloudskate; 2 Serra Sphinx; 1 Brine Elemental; 1 Keiga, the Tide Star; 3 Errant Ephemeron; 2 Deep-Sea Kraken; 1 Careful Consideration; 1 Pongify; 17 Island"),
        // Out of the gate at once, and the bill comes the morning after: all the beasts here are bought on credit.
        new("Timbermare", "Gallop Now, Pay Later", "4 Timbermare; 2 Llanowar Elves; 1 Tarpan; 2 Uktabi Drake; 2 Albino Troll; 2 Primal Forcemage; 1 Groundbreaker; 2 Citanul Centaurs; 2 Penumbra Spider; 1 Deranged Hermit; 1 Spectral Force; 2 Search for Tomorrow; 1 Harmonize; 17 Forest"),
        // Nobody can touch it and it can't stay, unless a friend calls it home in time for it to come again.
        new("Calciderm", "Four Turns Left", "4 Calciderm; 2 Benalish Cavalry; 2 Knight of the Holy Nimbus; 2 Serra Avenger; 3 Whitemane Lion; 2 Aven Riftwatcher; 2 Stonecloaker; 1 Dust Elemental; 1 Stormfront Riders; 2 Temporal Isolation; 2 Sunlance; 17 Plains"),
    ];
}

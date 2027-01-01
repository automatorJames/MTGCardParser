namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Dark Ascension.</summary>
static class DarkAscensionRivals
{
    public static readonly Rival[] All =
    [
        // The watch of Thraben, people to the last: she taxes every spell, so hardly anything in it is one.
        new("Thalia, Guardian of Thraben", "Hold the Cathedral Steps", "4 Thalia, Guardian of Thraben; 4 Champion of the Parish; 3 Elite Inquisitor; 2 Doomed Traveler; 3 Fiend Hunter; 2 Mentor of the Meek; 2 Thraben Doomsayer; 2 Slayer of the Wicked; 1 Mikaeus, the Lunarch; 1 Geist-Honored Monk; 16 Plains"),
        // His new flock has no people in it, because those he would strike down; the rest rise again, and are worth more the second time they come in.
        new("Mikaeus, the Unhallowed", "A Sermon for the Second Burial", "3 Mikaeus, the Unhallowed; 2 Diregraf Ghoul; 2 Typhoid Rats; 2 Black Cat; 2 Ghoulraiser; 1 Geralf's Messenger; 2 Abattoir Ghoul; 2 Farbog Boneflinger; 1 Morkrut Banshee; 1 Triskelion; 2 Tragic Slip; 2 Victim of Night; 1 Moan of the Unhallowed; 17 Swamp"),
        // Slow, rotten and bad at blocking, but as long as one zombie is about the crawler is never gone for good.
        new("Gravecrawler", "Cobble by Cobble", "4 Gravecrawler; 3 Diregraf Ghoul; 3 Walking Corpse; 2 Scathe Zombies; 2 Ghoulraiser; 2 Unbreathing Horde; 3 Sightless Ghoul; 2 Rotting Fensnake; 1 Ghoulcaller's Chant; 1 Dead Weight; 17 Swamp"),
        // Small devils, fast hounds and goblins in front; then the rider comes at a gallop and every one of them burns as it charges.
        new("Hellrider", "Nobody Holds the Reins", "4 Hellrider; 3 Goblin Guide; 2 Forge Devil; 3 Torch Fiend; 3 Ashmouth Hound; 2 Mogg War Marshal; 2 Keldon Marauders; 1 Hero of Oxid Ridge; 1 Flayer of the Hatebound; 2 Lightning Bolt; 1 Brimstone Volley; 16 Mountain"),
        // What dies in this wood comes back larger, and the bears and boars thrive on every death.
        new("Strangleroot Geist", "The Roots Remember You", "4 Strangleroot Geist; 3 Young Wolf; 2 Dawntreader Elk; 2 Orchard Spirit; 2 Ulvenwald Bear; 2 Festerhide Boar; 1 Woodland Sleuth; 1 Vorapede; 1 Kindercatch; 2 Hunger of the Howlpack; 2 Prey Upon; 1 Feed the Pack; 17 Forest"),
    ];
}

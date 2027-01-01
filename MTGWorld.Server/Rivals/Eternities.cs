namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Edge of Eternities.</summary>
static class EternitiesRivals
{
    public static readonly Rival[] All =
    [
        // Whatever is cheap comes in twos, and every second one of a turn brings two soldiers more or makes the whole line taller.
        new("Cosmogrand Zenith", "Second Wave, Same Hair", "4 Cosmogrand Zenith; 4 Thraben Inspector; 3 Clarion Spirit; 3 Brightspear Zealot; 2 Sunstar Lightsmith; 2 Honored Knight-Captain; 2 Dockworker Drone; 2 Honor; 1 Swords to Plowshares; 1 Seam Rip; 16 Plains"),
        // It asks, you lose your answer; small quick things empty its hand, and then every card it draws is two.
        new("Quantum Riddler", "What Has Four Wings and Your Homework?", "4 Quantum Riddler; 3 Illvoi Galeblade; 3 Illvoi Operative; 3 Sinister Cryologist; 3 Codecracker Hound; 2 Conundrum Sphinx; 2 Tractor Beam; 2 Desculpting Blast; 1 Unravel; 17 Island"),
        // Everybody who walks on has something to say, and while he is singing they all say it twice.
        new("Starfield Vocalist", "Everyone Gets an Encore", "3 Starfield Vocalist; 3 Man-o'-War; 3 Cloudkin Seer; 2 Mulldrifter; 2 Selfcraft Mechan; 2 Uthros Scanship; 2 Codecracker Hound; 3 Cryogen Relic; 1 Starbreach Whale; 1 Mechanozoa; 1 Mouth of the Storm; 17 Island"),
        // Its cousin counted the graveyard. This one counts what is gone for good, so the dead are dug up and thrown into space.
        new("Cosmogoyf", "Gone, and Good for Me", "4 Cosmogoyf; 3 Stitcher's Supplier; 3 Satyr Wayfinder; 3 Timeline Culler; 2 Seedship Broodtender; 2 Germinating Wurm; 2 Gurmag Angler; 2 Hooting Mandrills; 1 Murderous Cut; 1 Gravkill; 3 Overgrown Tomb; 2 Jungle Hollow; 6 Swamp; 6 Forest"),
        // One goes to two, two to four, four to eight: all it asks is a few small friends and a turn or two of peace.
        new("Ouroboroid", "Twice Around and Still Hungry", "4 Ouroboroid; 4 Llanowar Elves; 2 Elvish Mystic; 2 Gene Pollinator; 2 Hemosymbic Mite; 2 Drix Fatemaker; 2 Germinating Wurm; 1 Mightform Harmonizer; 1 Loading Zone; 2 Biosynthic Burst; 2 Diplomatic Relations; 16 Forest"),
    ];
}

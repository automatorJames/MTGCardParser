namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Judgment.</summary>
static class JudgmentRivals
{
    public static readonly Rival[] All =
    [
        // Each phantom lives as long as its counters do; under Mirari's Wake it no longer needs them.
        new("Phantom Nishoba", "It Only Looks Like Mist", "3 Phantom Nishoba; 2 Phantom Centaur; 2 Phantom Nantuko; 1 Phantom Tiger; 2 Phantom Nomad; 1 Phantom Flock; 1 Glory; 1 Anurid Brushhopper; 2 Werebear; 2 Harvester Druid; 2 Mirari's Wake; 1 Armadillo Cloak; 1 Battle Screech; 1 Chastise; 1 Far Wanderings; 2 Krosan Verge; 2 Savannah; 1 Elfhame Palace; 1 Sungrass Prairie; 1 Nantuko Monastery; 6 Forest; 4 Plains"),
        // Once it lies in the graveyard everything here can fly: crabs, turtles, and a constable who sends home whatever he pleases.
        new("Wonder", "Flying Lessons", "4 Wonder; 2 Hapless Researcher; 2 Cephalid Constable; 2 Cephalid Inkshrouder; 1 Wormfang Turtle; 1 Wormfang Drake; 1 Wormfang Crab; 1 Cephalid Retainer; 1 Aven Fogbringer; 1 Scalpelexis; 1 Mental Note; 2 Careful Study; 2 Syncopate; 1 Grip of Amnesia; 1 Repel; 16 Island; 1 Cephalid Coliseum"),
        // His minions die for him by the dozen, and then he has them all up again, with worse behind them.
        new("Balthor the Defiled", "Up, the Lot of You", "3 Balthor the Defiled; 2 Cabal Trainee; 2 Treacherous Werewolf; 2 Dirty Wererat; 2 Bone Shredder; 1 Painbringer; 1 Sadistic Hypnotist; 1 Filth; 1 Guiltfeeder; 2 Masked Gorgon; 1 Sutured Ghoul; 1 Buried Alive; 2 Stitch Together; 1 Chainer's Edict; 1 Toxic Stench; 16 Swamp; 1 Cabal Pit"),
        // Everybody is in a hurry, cards are thrown away in a temper, and one is always asked whether one would rather be hit.
        new("Anger", "I Am Perfectly Calm", "4 Anger; 2 Mad Dog; 2 Minotaur Explorer; 2 Barbarian Bully; 2 Spellgorger Barbarian; 1 Balthor the Stout; 1 Jeska, Warrior Adept; 2 Fledgling Dragon; 1 Dwarven Strike Force; 1 Goretusk Firebeast; 2 Browbeat; 1 Breaking Point; 1 Lava Dart; 1 Swelter; 1 Firecat Blitz; 16 Mountain"),
        // What dies here goes into the ground, and is dug up again each spring.
        new("Genesis", "Good Soil", "3 Genesis; 1 Brawn; 3 Werebear; 2 Yavimaya Elder; 2 Ironshell Beetle; 2 Centaur Rootcaster; 1 Phantom Centaur; 1 Centaur Chieftain; 1 Battlefield Scrounger; 1 Stone-Tongue Basilisk; 1 Thriss, Nantuko Primus; 2 Call of the Herd; 1 Grizzly Fate; 1 Elephant Guide; 1 Crush of Wurms; 15 Forest; 1 Centaur Garden; 1 Treetop Village"),
    ];
}

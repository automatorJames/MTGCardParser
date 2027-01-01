namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Magic 2012.</summary>
static class Magic2012Rivals
{
    public static readonly Rival[] All =
    [
        // Nobody else gets a word in on his turn, so his soldiers go about their work without surprises.
        new("Grand Abolisher", "You May Speak When I'm Done", "4 Grand Abolisher; 2 Gideon's Lawkeeper; 3 Armored Warhorse; 2 Alabaster Mage; 2 Gideon's Avenger; 2 Benalish Veteran; 1 Arbalest Elite; 1 Stonehorn Dignitary; 2 Peregrine Griffin; 1 Aegis Angel; 1 Angelic Destiny; 1 Guardians' Pledge; 2 Pacifism; 16 Plains"),
        // All of it much too big for its price, and none of it there if anybody pokes it.
        new("Phantasmal Dragon", "Please Don't Touch", "4 Phantasmal Dragon; 4 Phantasmal Bear; 2 Lord of the Unreal; 1 Phantasmal Image; 2 Illusionary Servant; 2 Phantom Beast; 2 Gossamer Phantasm; 1 Aether Figment; 1 Krovikan Mist; 2 Phantom Warrior; 1 Sleep; 1 Mana Leak; 17 Island"),
        // Someone small draws the first blood, and then everyone who smelled it comes to the table larger.
        new("Bloodlord of Vaasgoth", "First, a Small Cut", "3 Bloodlord of Vaasgoth; 3 Vampire Lacerator; 2 Pulse Tracker; 1 Tormented Soul; 2 Duskhunter Bat; 2 Child of Night; 1 Blood Seeker; 2 Bloodrage Vampire; 2 Vampire Nighthawk; 1 Captivating Vampire; 2 Vampire Outcasts; 1 Doom Blade; 1 Sorin's Thirst; 17 Swamp"),
        // Every spark that reaches a player calls the bird back, so Chandra and her friends throw them all day long.
        new("Chandra's Phoenix", "Burn Me Once", "4 Chandra's Phoenix; 3 Goblin Fireslinger; 2 Stormblood Berserker; 2 Chandra's Spitfire; 2 Blood Ogre; 2 Gorehorn Minotaurs; 1 Chandra, the Firebrand; 1 Bonebreaker Giant; 1 Furyborn Hellkite; 1 Lightning Bolt; 1 Incinerate; 2 Chandra's Outrage; 1 Fireball; 17 Mountain"),
        // One, two, four, eight: everything here is waiting behind a hedge for its numbers to come up.
        new("Primordial Hydra", "Give It a Few Turns", "3 Primordial Hydra; 1 Protean Hydra; 1 Feral Hydra; 2 Ivy Elemental; 3 Wall of Vines; 2 Wall of Wood; 2 Llanowar Elves; 2 Rampant Growth; 1 Cultivate; 1 Jade Mage; 2 Vastwood Gorger; 1 Arachnus Web; 1 Carnage Wurm; 1 Doubling Chant; 17 Forest"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Morningtide.</summary>
static class MorningtideRivals
{
    public static readonly Rival[] All =
    [
        // Everything small that falls out of the nest is brought back to it, and most of it flies.
        new("Reveillark", "Two More From the Nest", "4 Reveillark; 3 Aven Riftwatcher; 3 Avian Changeling; 2 Burrenton Bombardier; 2 Mistral Charger; 2 Karmic Guide; 2 Galepowder Mage; 1 Wispmare; 2 Cloudgoat Ranger; 2 Oblivion Ring; 17 Plains"),
        // Faeries, and nobody but faeries, who come when it suits them and take away the thing you were about to do.
        new("Vendilion Clique", "Three Heads, One Prank", "3 Vendilion Clique; 3 Pestermite; 3 Spellstutter Sprite; 3 Scion of Oona; 2 Mistbind Clique; 2 Sower of Temptation; 2 Sentinels of Glen Elendra; 2 Cloud Sprite; 1 Latchkey Faerie; 1 Dewdrop Spy; 1 Faerie Harbinger; 1 Mutavault; 16 Island"),
        // Nobody draws, everybody pays: her elves, the faeries that whisper to her, and a little life to pay it with.
        new("Maralen of the Mornsong", "Ask, and It Will Cost You", "3 Maralen of the Mornsong; 3 Lys Alana Scarblade; 3 Moonglove Winnower; 3 Nightshade Stinger; 2 Nectar Faerie; 2 Dreamspoiler Witches; 1 Thieving Sprite; 1 Weed-Pruner Poplar; 2 Eyeblight's Ending; 2 Peppersmoke; 1 Violet Pall; 17 Swamp"),
        // Every land in the graveyard is another house he has flattened, so some of these go there by themselves; his cousins come along.
        new("Countryside Crusher", "There Goes the Village", "4 Countryside Crusher; 3 Stinkdrinker Daredevil; 2 Blind-Spot Giant; 2 Taurean Mauler; 2 Giant Harbinger; 2 Thundercloud Shaman; 1 Axegrinder Giant; 1 Borderland Behemoth; 3 Tarfire; 2 Lash Out; 1 Crush Underfoot; 4 Forgotten Cave; 13 Mountain"),
        // They are all of them elves, warriors and whatever else is wanted, and everyone's captain takes them for his own.
        new("Chameleon Colossus", "Everyone You Ever Met", "4 Chameleon Colossus; 4 Woodland Changeling; 3 Game-Trail Changeling; 2 Changeling Titan; 2 Imperious Perfect; 2 Bramblewood Paragon; 1 Wolf-Skull Shaman; 1 Leaf-Crowned Elder; 1 Briarhorn; 2 Runed Stalactite; 1 Coat of Arms; 17 Forest"),
    ];
}

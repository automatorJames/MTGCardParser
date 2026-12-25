namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Prophecy.</summary>
static class ProphecyRivals
{
    public static readonly Rival[] All =
    [
        // Nothing hurts the lion, so whoever has it take the blame (Pariah) can't be hurt either, and everybody else may hit themselves.
        new("Glittering Lion", "Fold Along the Dotted Line", "4 Glittering Lion; 2 Glittering Lynx; 3 Diving Griffin; 2 Steadfast Guard; 1 Mageta the Lion; 1 Jhovall Queen; 1 Jeweled Spirit; 1 Avatar of Hope; 2 Pariah; 1 Worship; 1 Wave of Reckoning; 1 Serra's Embrace; 2 Arrest; 1 Seal of Cleansing; 16 Plains; 1 Kor Haven"),
        new("Spiketail Hatchling", "Still Wearing the Shell", "4 Spiketail Hatchling; 3 Spiketail Drake; 2 Drake Hatchling; 2 Cloud Sprite; 2 Troublesome Spirit; 1 Gulf Squid; 1 Alexi, Zephyr Mage; 1 Avatar of Will; 2 Coastal Piracy; 1 Rhystic Study; 2 Seal of Removal; 1 Treachery; 1 Counterspell; 15 Island; 2 Faerie Conclave"),
        // She comes cheaply once ten have died, and the deck sees to that on both sides, or digs her up itself.
        new("Avatar of Woe", "There Will Be Crying", "3 Avatar of Woe; 3 Plague Fiend; 2 Whipstitched Zombie; 2 Chilling Apparition; 2 Bone Shredder; 2 Highway Robber; 1 Abyssal Gatekeeper; 1 Greel, Mind Raker; 1 Buried Alive; 2 Exhume; 1 Animate Dead; 1 Vendetta; 1 Snuff Out; 1 Infernal Genesis; 1 Plague Wind; 14 Swamp; 2 Peat Bog"),
        // It tramples a land at every step, so the rest wins quickly or likes its own lands spent.
        new("Lesser Gargadon", "That Used to Be Our Field", "4 Lesser Gargadon; 2 Veteran Brawlers; 2 Fault Riders; 2 Keldon Berserker; 2 Keldon Champion; 1 Scoria Cat; 1 Keldon Firebombers; 1 Latulla, Keldon Overseer; 1 Keldon Battlewagon; 1 Avatar of Fury; 1 Citadel of Pain; 2 Seal of Fire; 2 Rhystic Lightning; 1 Fireblast; 15 Mountain; 2 Sandstone Needle"),
        new("Spore Frog", "Not Today, Thank You", "4 Spore Frog; 2 Spore Flower; 1 Dawnstrider; 2 Vine Trellis; 2 Vintara Snapper; 2 Rib Cage Spider; 1 Squirrel Wrangler; 2 Vintara Elephant; 1 Thresher Beast; 1 Spitting Spider; 1 Jolrael, Empress of Beasts; 1 Avatar of Might; 1 Saproling Cluster; 1 Wild Might; 1 Revive; 16 Forest; 1 Treetop Village"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Amonkhet.</summary>
static class AmonkhetRivals
{
    public static readonly Rival[] All =
    [
        // She only fights for those who have thrown all else away, so this hand is empty by the fourth turn and nobody minds.
        new("Hazoret the Fervent", "Come Empty-Handed", "3 Hazoret the Fervent; 4 Bloodrage Brawler; 3 Flameblade Adept; 4 Thresher Lizard; 3 Ahn-Crop Crasher; 2 Emberhorn Minotaur; 2 Magma Spray; 2 Trial of Zeal; 1 Cartouche of Zeal; 16 Mountain"),
        // Everyone here tries too hard, and sleeps it off the turn after; the dragons arrive when the others are spent.
        new("Glorybringer", "Tired but Glorious", "3 Glorybringer; 3 Battlefield Scavenger; 3 Ahn-Crop Crasher; 1 Combat Celebrant; 2 Emberhorn Minotaur; 3 Skyship Stalker; 2 Thunderbreak Regent; 2 Magma Spray; 2 Electrify; 1 Deem Worthy; 1 Hazoret's Monument; 17 Mountain"),
        // Big beasts with a burden on them, which she takes off a piece at a time and makes into mana for bigger ones.
        new("Channeler Initiate", "It Only Stings at First", "4 Channeler Initiate; 2 Naga Vitalist; 2 Exemplar of Strength; 2 Ornery Kudu; 2 Defiant Greatmaw; 2 Crocodile of the Crossing; 2 Quarry Hauler; 2 Colossapede; 1 Scaled Behemoth; 1 Greater Sandwurm; 1 Trial of Strength; 2 Shed Weakness; 17 Forest"),
        // Every drop of poison, on friend or foe, hatches a snake, and with the scarabs' nest about a beetle as well.
        new("Hapatra, Vizier of Poisons", "A Snake for Every Sip", "3 Hapatra, Vizier of Poisons; 3 Festering Mummy; 2 Exemplar of Strength; 1 Channeler Initiate; 3 Baleful Ammit; 2 Ornery Kudu; 1 Defiant Greatmaw; 2 Nest of Scarabs; 2 Splendid Agony; 2 Soulstinger; 2 Decimator Beetle; 2 Blooming Marsh; 2 Evolving Wilds; 7 Swamp; 6 Forest"),
        // Whoever falls in her service is wrapped in linen and back at work by evening.
        new("Angel of Sanctions", "Under Wraps", "3 Angel of Sanctions; 3 Sacred Cat; 2 Anointer Priest; 3 Trueheart Duelist; 2 Glory-Bound Initiate; 2 Gust Walker; 1 Unwavering Initiate; 2 Oketra's Attendant; 1 Anointed Procession; 2 Compulsory Rest; 2 Cast Out; 17 Plains"),
    ];
}

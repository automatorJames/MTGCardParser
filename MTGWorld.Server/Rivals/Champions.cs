namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Champions of Kamigawa.</summary>
static class ChampionsRivals
{
    public static readonly Rival[] All =
    [
        // The lord's own dog on the first turn, the lord's samurai after it, and something for it to fetch.
        new("Isamaru, Hound of Konda", "Good Dog, Bad War", "3 Isamaru, Hound of Konda; 2 Savannah Lions; 3 Devoted Retainer; 4 Kitsune Blademaster; 2 Mothrider Samurai; 1 Konda's Hatamoto; 1 Nagao, Bound by Honor; 1 Takeno, Samurai General; 2 Kabuto Moth; 2 Bonesplitter; 2 Swords to Plowshares; 1 Glorious Anthem; 1 Eiganjo Castle; 15 Plains"),
        // The people of the clouds, who live by picking up their lands, and a few noes and a wall of air until she is there to make the sky her own.
        new("Meloku the Clouded Mirror", "Every Island a Cloud", "3 Meloku the Clouded Mirror; 3 Soratami Cloudskater; 2 Soratami Rainshaper; 2 Soratami Mirror-Guard; 2 Soratami Savant; 2 Floating-Dream Zubera; 2 Wall of Air; 1 Keiga, the Tide Star; 1 Air Elemental; 2 Counterspell; 2 Hinder; 1 Thirst for Knowledge; 17 Island"),
        // It wants to fall: give it back and it falls again.
        new("Kokusho, the Evening Star", "The Evening Falls Twice", "3 Kokusho, the Evening Star; 2 Gravedigger; 2 Nezumi Cutthroat; 2 Ashen-Skin Zubera; 2 Thief of Hope; 2 Scuttling Death; 2 Gibbering Kami; 2 Nantuko Husk; 2 Zombify; 2 Rend Flesh; 1 Rend Spirit; 1 Terror; 17 Swamp"),
        // He makes another of whatever does something as it arrives, and by evening the other one is gone.
        new("Kiki-Jiki, Mirror Breaker", "I Did It Twice", "3 Kiki-Jiki, Mirror Breaker; 3 Flametongue Kavu; 2 Goblin Matron; 2 Siege-Gang Commander; 3 Ember-Fist Zubera; 2 Akki Coalflinger; 3 Akki Avalanchers; 2 Keldon Champion; 1 Lightning Bolt; 2 Glacial Ray; 17 Mountain"),
        // He blocks, he is gone, and a forest stands there. His family does the rest.
        new("Sakura-Tribe Elder", "He Became a Forest", "4 Sakura-Tribe Elder; 3 Orochi Ranger; 2 Orochi Sustainer; 2 Orochi Leafcaller; 2 Matsu-Tribe Decoy; 1 Sachi, Daughter of Seshiro; 2 Seshiro the Anointed; 2 Sosuke, Son of Seshiro; 1 Kodama of the North Tree; 1 Jugan, the Rising Star; 1 Kodama's Reach; 2 Kodama's Might; 17 Forest"),
    ];
}

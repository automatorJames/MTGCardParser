namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Rise of the Eldrazi.</summary>
static class EldraziRivals
{
    public static readonly Rival[] All =
    [
        // Fifteen mana is a long way off: every land and stone in it is a step there, the walls buy the time, and an amulet knows a shorter way.
        new("Emrakul, the Aeons Torn", "Fifteen Is Not So Far", "2 Emrakul, the Aeons Torn; 1 Hand of Emrakul; 3 Ulamog's Crusher; 1 Pathrazer of Ulamog; 1 Skittering Invasion; 1 Eldrazi Conscription; 2 Steel Wall; 2 Wall of Junk; 2 Quicksilver Amulet; 1 Sol Ring; 1 Grim Monolith; 2 Everflowing Chalice; 2 Worn Powerstone; 2 Thran Dynamo; 4 Eldrazi Temple; 4 Cloudpost; 2 Vesuva; 1 Eye of Ugin; 1 Ancient Tomb; 1 Temple of the False God; 4 Mishra's Factory"),
        // He takes four of yours and hands himself four: everything in it that isn't a mouth is a card or the mana to feed one.
        new("Kozilek, Butcher of Truth", "Four for Me, Four from You", "3 Kozilek, Butcher of Truth; 2 Artisan of Kozilek; 2 Ulamog's Crusher; 1 All Is Dust; 2 Su-Chi; 1 Triskelion; 2 Cathodion; 3 Runed Servitor; 2 Bottle Gnomes; 2 Expedition Map; 3 Mind Stone; 1 Dreamstone Hedron; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 4 Eldrazi Temple"),
        // What cannot be destroyed does the destroying; even the lands eat lands.
        new("Ulamog, the Infinite Gyre", "Round and Round and Gone", "2 Ulamog, the Infinite Gyre; 1 Pathrazer of Ulamog; 3 Ulamog's Crusher; 2 Duplicant; 3 Su-Chi; 2 Cathodion; 2 Steel Wall; 3 Everflowing Chalice; 3 Mind Stone; 1 Worn Powerstone; 1 Thran Dynamo; 4 Eldrazi Temple; 1 Eye of Ugin; 4 Crystal Vein; 2 Wasteland; 2 Tectonic Edge; 2 Ghost Quarter; 2 Temple of the False God"),
        // It was foretold that the walls would stand, and then, with Rolling Stones, that they would get up and come over here.
        new("Wall of Omens", "The Writing on the Wall", "4 Wall of Omens; 2 Wall of Hope; 2 Perimeter Captain; 2 Angelic Wall; 3 Stalwart Shield-Bearers; 2 Wall of Reverence; 1 Wakestone Gargoyle; 1 Ageless Sentinels; 1 Soulbound Guardians; 2 Rolling Stones; 2 Warmonger's Chariot; 1 Guardian Zendikon; 17 Plains"),
        // Two creatures in a turn and it is out of the ground again: so they are all cheap, and the lizards cost nothing at all.
        new("Vengevine", "Back Before You Blink", "4 Vengevine; 3 Llanowar Elves; 2 Arbor Elf; 3 Basking Rootwalla; 3 Wild Mongrel; 3 Nest Invader; 1 Elvish Visionary; 2 Wolfbriar Elemental; 1 Garruk Wildspeaker; 2 Rancor; 1 Khalni Garden; 2 Treetop Village; 13 Forest"),
    ];
}

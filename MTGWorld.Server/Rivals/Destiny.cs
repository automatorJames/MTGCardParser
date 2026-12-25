namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Urza's Destiny.</summary>
static class DestinyRivals
{
    public static readonly Rival[] All =
    [
        // The Rector's dying wish is always a book off the shelf, and Opalescence lets the books get up and fight.
        new("Academy Rector", "Long Overdue", "4 Academy Rector; 2 Monk Idealist; 2 Reliquary Monk; 1 Master Healer; 2 False Prophet; 2 Opal Gargoyle; 1 Opal Archangel; 1 Opalescence; 1 Worship; 2 Glorious Anthem; 1 Angelic Chorus; 1 Serra's Embrace; 1 Replenish; 2 Swords to Plowshares; 16 Plains; 1 Serra's Sanctum"),
        // It takes a card with every peck, and with Treachery whatever else shines.
        new("Thieving Magpie", "It Was Just Lying There", "4 Thieving Magpie; 2 Treachery; 1 Confiscate; 2 Kingfisher; 1 Fledgling Osprey; 1 Rayne, Academy Chancellor; 2 Temporal Adept; 1 Iridescent Drake; 2 Cloud of Faeries; 2 Metathran Soldier; 1 Bubbling Beebles; 1 Opportunity; 2 Miscalculation; 1 Zephid's Embrace; 16 Island; 1 Faerie Conclave"),
        // Five power for three mana, that comes apart wherever it is hit: let it be the first to hit.
        new("Phyrexian Negator", "Some Assembly Remaining", "4 Phyrexian Negator; 3 Dark Ritual; 2 Carnophage; 2 Ravenous Rats; 2 Foul Imp; 2 Phyrexian Debaser; 2 Bone Shredder; 1 Body Snatcher; 1 Plague Dogs; 1 Attrition; 2 Dark Banishing; 1 Eradicate; 1 Duress; 14 Swamp; 1 Spawning Pool; 1 Volrath's Stronghold"),
        // It leaves when the last of its treasures does, so there are plenty, and most of them pay for dragons.
        new("Covetous Dragon", "Look but Don't Touch", "4 Covetous Dragon; 1 Shivan Hellkite; 1 Lightning Dragon; 1 Masticore; 1 Keldon Champion; 2 Bottle Gnomes; 3 Fire Diamond; 2 Worn Powerstone; 1 Thran Dynamo; 1 Sol Ring; 1 Dragon Blood; 1 Wildfire; 3 Lightning Bolt; 1 Fireball; 1 Scent of Cinder; 14 Mountain; 1 Shivan Gorge; 1 Ancient Tomb"),
        // It eats a card every morning; the Junk Divers bring some of them back, and Urza's lands keep it spitting.
        new("Masticore", "What's in Your Hand?", "4 Masticore; 3 Metalworker; 3 Junk Diver; 2 Brass Secretary; 2 Extruder; 2 Mantis Engine; 1 Thran War Machine; 2 Thran Dynamo; 1 Grim Monolith; 2 Mind Stone; 1 Urza's Blueprints; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 2 Mishra's Factory; 3 Wastes"),
    ];
}

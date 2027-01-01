namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Eldritch Moon.</summary>
static class EldritchMoonRivals
{
    public static readonly Rival[] All =
    [
        // Cheap things of every type go to the graveyard first, and each makes her cheaper; then she comes for thirteen or less and plays a turn in the other's place.
        new("Emrakul, the Promised End", "The Moon Was a Door", "3 Emrakul, the Promised End; 3 Perilous Myr; 2 Runaway Carriage; 2 Matter Reshaper; 2 Thought-Knot Seer; 3 Spatial Contortion; 2 Warping Wail; 1 All Is Dust; 3 Mind Stone; 2 Hedron Archive; 4 Eldrazi Temple; 4 Cloudpost; 3 Blasted Landscape; 2 Geier Reach Sanitarium; 4 Mishra's Factory"),
        // A graveyard with a bit of everything in it, and then four spiders for the price of one, which each drain a life when there is mana to spare.
        new("Ishkanah, Grafwidow", "A Widow Never Weaves Alone", "3 Ishkanah, Grafwidow; 2 Gnarlwood Dryad; 2 Deathcap Cultivator; 2 Moldgraf Scavenger; 2 Wild-Field Scarecrow; 2 Swift Spinner; 2 Watcher in the Web; 1 Soul Swallower; 3 Vessel of Nascency; 2 Grapple with the Past; 2 Dead Weight; 10 Forest; 4 Swamp; 3 Evolving Wilds"),
        // Spirits that come down in the other's turn, each of them in the way of something.
        new("Spell Queller", "What the Lantern Keeps", "4 Spell Queller; 3 Mausoleum Wanderer; 2 Topplegeist; 3 Rattlechains; 3 Selfless Spirit; 3 Nebelgast Herald; 2 Drogskol Captain; 1 Geist of Saint Traft; 1 Bygone Bishop; 1 Essence Flux; 4 Glacial Fortress; 2 Prairie Stream; 6 Island; 5 Plains"),
        // The cathars who left the church with her: plain people who stand close together, while whoever comes against them comes late.
        new("Thalia, Heretic Cathar", "Saint Traft's New Order", "4 Thalia, Heretic Cathar; 4 Thraben Inspector; 2 Champion of the Parish; 3 Thalia's Lieutenant; 2 Steadfast Cathar; 1 Sigardian Priest; 2 Dauntless Cathar; 2 Fiend Binder; 1 Odric, Lunarch Marshal; 1 Thalia's Lancers; 2 Declaration in Stone; 16 Plains"),
        // Two bodies out of one grave, and a hand thrown away to do it again: what is thrown away would rather be there.
        new("Haunted Dead", "Beside Herself", "4 Haunted Dead; 2 Wailing Ghoul; 2 Rancid Rats; 2 Olivia's Dragoon; 2 Ghoulcaller's Accomplice; 2 Crow of Dark Tidings; 1 Liliana's Elite; 2 Ghoulsteed; 2 Gisa's Bidding; 2 Alms of the Vein; 1 Cemetery Recruitment; 1 Murderous Compulsion; 17 Swamp"),
    ];
}

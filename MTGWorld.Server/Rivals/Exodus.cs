namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Exodus.</summary>
static class ExodusRivals
{
    public static readonly Rival[] All =
    [
        // Fire and shadow can't touch the paladin; the wardens draw breath for every friend that comes, and the dragon asks for land.
        new("Paladin en-Vec", "Neither Fire nor Shadow", "4 Paladin en-Vec; 3 Soul Warden; 2 Knight of Dawn; 2 White Knight; 1 Charging Paladin; 2 Soltari Visionary; 2 Zealots en-Dal; 1 Orim, Samite Healer; 1 Wall of Nets; 1 Exalted Dragon; 2 Swords to Plowshares; 1 Spirit Mirror; 1 Empyrial Armor; 17 Plains"),
        // First he says no, then he says why.
        new("Ertai, Wizard Adept", "Top of the Class", "3 Ertai, Wizard Adept; 3 Merfolk Looter; 1 Keeper of the Mind; 2 Wall of Tears; 2 Whiptongue Frog; 2 Thalakos Drifters; 2 Wayward Soul; 1 Dominating Licid; 1 Scrivener; 1 Killer Whale; 1 Ephemeron; 2 Counterspell; 1 Forbid; 1 Dismiss; 17 Island"),
        // Everything here is cheap in mana and paid for in blood, its own first; what is left goes into one Hatred.
        new("Carnophage", "Seconds, Please", "4 Carnophage; 2 Foul Imp; 2 Vampire Hounds; 2 Serpent Warrior; 2 Dauthi Warlord; 2 Thrull Surgeon; 1 Plaguebearer; 1 Grollub; 1 Spike Cannibal; 1 Pit Spawn; 1 Hatred; 1 Unholy Strength; 1 Dark Ritual; 1 Dark Banishing; 1 Death Stroke; 16 Swamp; 1 Volrath's Stronghold"),
        // Cats that walk through forests, and elves enough to pay for what waits at the end of the branch.
        new("Mirri, Cat Warrior", "Soft Feet, Long Knife", "4 Mirri, Cat Warrior; 3 Cat Warriors; 1 Panther Warriors; 2 Skyshroud Elite; 3 Llanowar Elves; 2 Wood Elves; 2 Spike Weaver; 2 Jackalope Herd; 1 Rabid Wolverines; 1 Verdant Force; 1 Natural Order; 1 Survival of the Fittest; 1 Overrun; 16 Forest"),
        // Whatever goes on its legs here goes on counters, and can be taken apart for them.
        new("Workhorse", "Count Your Eggs", "4 Workhorse; 2 Mindless Automaton; 2 Thopter Squadron; 2 Triskelion; 1 Clockwork Beast; 1 Clockwork Avian; 2 Su-Chi; 2 Metallic Sliver; 2 Bottle Gnomes; 2 Fellwar Stone; 1 Sol Ring; 1 Icy Manipulator; 1 Erratic Portal; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 2 City of Traitors; 2 Mishra's Factory; 1 Stalking Stones"),
    ];
}

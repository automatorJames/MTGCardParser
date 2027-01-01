namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Ixalan.</summary>
static class IxalanRivals
{
    public static readonly Rival[] All =
    [
        // Every bite teaches it something, so its own friends fight and its enemies had better not.
        new("Ripjaw Raptor", "Bite Me and Learn", "4 Ripjaw Raptor; 3 Drover of the Mighty; 1 Commune with Dinosaurs; 2 Ranging Raptors; 2 Ravenous Daggertooth; 2 Deathgorge Scavenger; 2 Atzocan Archer; 1 Grazing Whiptail; 2 Snapping Sailback; 1 Carnage Tyrant; 2 Savage Stomp; 1 Pounce; 17 Forest"),
        // The whole school swims out together, and it costs extra to touch a single one of them.
        new("Kopala, Warden of Waves", "Hands Off the School", "3 Kopala, Warden of Waves; 3 River Sneak; 2 Shaper Apprentice; 2 Silvergill Adept; 2 Triton Shorestalker; 2 Merfolk Sovereign; 2 Watertrap Weaver; 2 Deeproot Waters; 2 Headwater Sentries; 1 Storm Sculptor; 1 Tempest Caller; 1 One With the Wind; 17 Island"),
        // Treasure for everybody, a flagship nobody has the crew for, and no plan at all beyond the next horizon.
        new("Captain Lannery Storm", "Laugh First, Steer Later", "4 Captain Lannery Storm; 2 Rigging Runner; 3 Wily Goblin; 3 Fathom Fleet Firebrand; 2 Headstrong Brute; 2 Lightning-Rig Crew; 2 Brazen Buccaneers; 1 Rowdy Crew; 1 Storm Fleet Pyromancer; 1 Fell Flagship; 2 Pirate's Cutlass; 17 Mountain"),
        // The priests and huntmasters clear the road, and whoever it bites gets to meet the rest of the family.
        new("Gishath, Sun's Avatar", "The Sun Has Teeth", "2 Gishath, Sun's Avatar; 2 Kinjalli's Caller; 3 Otepec Huntmaster; 3 Drover of the Mighty; 2 Ranging Raptors; 2 Territorial Hammerskull; 2 Ripjaw Raptor; 2 Regisaur Alpha; 1 Raging Swordtooth; 1 Charging Monstrosaur; 1 Burning Sun's Avatar; 1 Savage Stomp; 4 Jungle Shrine; 2 Rootbound Crag; 2 Sunpetal Grove; 5 Forest; 3 Mountain; 2 Plains"),
        // She pays in life and always has more of it, since everyone in her company drinks.
        new("Vona, Butcher of Magan", "Seven Is a Fair Price", "3 Vona, Butcher of Magan; 2 Vicious Conquistador; 3 Bishop's Soldier; 2 Adanto Vanguard; 2 Skymarch Bloodletter; 2 Mavren Fein, Dusk Apostle; 2 Vampire Nighthawk; 1 Inspiring Cleric; 2 Sanctum Seeker; 1 Bishop of the Bloodstained; 1 Call to the Feast; 1 Walk the Plank; 1 Vraska's Contempt; 4 Isolated Chapel; 3 Scoured Barrens; 5 Plains; 5 Swamp"),
    ];
}

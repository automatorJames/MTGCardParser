namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Modern Horizons 2.</summary>
static class HorizonsTwoRivals
{
    public static readonly Rival[] All =
    [
        // Finders keepers: a crew of pirates who come in under your guard, help themselves to the treasure, and then to your deck.
        new("Ragavan, Nimble Pilferer", "Finders, Keepers, Yours", "4 Ragavan, Nimble Pilferer; 3 Kari Zev, Skyship Raider; 2 Daring Buccaneer; 2 Rigging Runner; 2 Wily Goblin; 2 Dire Fleet Daredevil; 2 Storm Fleet Swashbuckler; 3 Captain Lannery Storm; 1 Headstrong Brute; 1 Captivating Crew; 2 Lightning Strike; 16 Mountain"),
        // It comes back again and again, and takes something from your hand each time; what is left behind is slow and sad.
        new("Grief", "It Comes in Waves", "4 Grief; 3 Clattering Augur; 2 Cinderbones; 2 Nyxathid; 2 Necroskitter; 2 Cinderhaze Wretch; 2 Mournwhelk; 1 Shriekmaw; 1 Dread; 2 Persist; 1 Tourach's Canticle; 1 Tragic Fall; 17 Swamp"),
        // One by one the others are sent away, and its own people step out for a moment and come back in to do it again.
        new("Solitude", "Room for One", "4 Solitude; 2 Thraben Inspector; 2 Wall of Omens; 2 Charming Prince; 3 Flickerwisp; 2 Felidar Guardian; 2 Restoration Angel; 2 Reveillark; 1 Cavalier of Dawn; 2 Ephemerate; 1 Swords to Plowshares; 17 Plains"),
        // Every nut counts: whatever else turns up, as many squirrels turn up with it, and the general knows what to spend them on.
        new("Chatterfang, Squirrel General", "The Drey Goes to War", "4 Chatterfang, Squirrel General; 4 Squirrel Sovereign; 3 Ravenous Squirrel; 2 Nested Shambler; 2 Chatter of the Squirrel; 2 Squirrel Mob; 2 Drey Keeper; 2 Deep Forest Hermit; 1 Scurry Oak; 1 Chitterspitter; 1 Toski, Bearer of Secrets; 4 Woodland Cemetery; 3 Darkmoss Bridge; 6 Forest; 3 Swamp"),
        // Small spells sink to the bottom one after another, until there are enough of them down there for something to feed on.
        new("Murktide Regent", "What the Silt Was Hiding", "3 Murktide Regent; 3 Hard Evidence; 3 Thought Scour; 2 Opt; 2 Preordain; 2 Pteramander; 2 Omenspeaker; 2 Cryptic Serpent; 2 Mental Journey; 1 Suspend; 1 Treasure Cruise; 17 Island"),
    ];
}

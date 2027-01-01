namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Aether Revolt.</summary>
static class AetherRevoltRivals
{
    public static readonly Rival[] All =
    [
        // Everything in it grows by counters, and the old towers of Urza pay for as many of them as you like.
        new("Walking Ballista", "Some Assembly, Then Aim", "4 Walking Ballista; 3 Hangarback Walker; 1 Endless One; 2 Arcbound Worker; 3 Steel Overseer; 2 Chief of the Foundry; 2 Metallic Mimic; 2 Foundry Inspector; 2 Filigree Familiar; 1 Treasure Keeper; 1 Triskelion; 4 Urza's Mine; 4 Urza's Power Plant; 4 Urza's Tower; 3 Mishra's Factory; 2 Foundry of the Consuls"),
        // One counter is never one counter while the snake is about, so here is everybody who brings some.
        new("Winding Constrictor", "And One More Coil", "4 Winding Constrictor; 1 Hardened Scales; 2 Narnam Renegade; 2 Walking Ballista; 2 Scrounging Bandar; 1 Kujar Seedsculptor; 2 Rishkar, Peema Renegade; 2 Fairgrounds Trumpeter; 1 Armorcraft Judge; 2 Verdurous Gearhulk; 2 Ridgescale Tusker; 2 Fatal Push; 4 Blooming Marsh; 2 Llanowar Wastes; 7 Forest; 4 Swamp"),
        // The best host in Ghirapur, and all the aetherborn on the list; some of the guests don't see the end of the evening.
        new("Yahenni, Undying Partisan", "A Party to Die For", "3 Yahenni, Undying Partisan; 3 Gifted Aetherborn; 1 Syndicate Trafficker; 2 Weaponcraft Enthusiast; 2 Lawless Broker; 2 Alley Strangler; 1 Vengeful Rebel; 2 Midnight Entourage; 1 Gonti, Lord of Luxury; 1 Night Market Aeronaut; 1 Ambitious Aetherborn; 2 Fatal Push; 1 Essence Extraction; 1 Yahenni's Expertise; 17 Swamp"),
        // Whatever he puts on a dwarf or a drawing board brings him the next idea, and most of the ideas are small.
        new("Sram, Senior Edificer", "Pending His Approval", "4 Sram, Senior Edificer; 2 Toolcraft Exemplar; 1 Kor Duelist; 2 Countless Gears Renegade; 2 Gearshift Ace; 1 Puresteel Paladin; 1 Master Trinketeer; 1 Aerial Responder; 1 Inventor's Goggles; 2 Bonesplitter; 1 Veteran's Sidearm; 2 Ethereal Armor; 2 Sky Skiff; 1 Renegade Freighter; 1 Sram's Expertise; 16 Plains"),
        // She borrows your best fighter, the monkey carries off the rest, and neither of them signed anything.
        new("Kari Zev, Skyship Raider", "The Monkey Takes a Share", "4 Kari Zev, Skyship Raider; 2 Kari Zev's Expertise; 1 Wrangle; 1 Collateral Damage; 1 Bomat Courier; 2 Aether Chaser; 1 Speedway Fanatic; 2 Sky Skiff; 1 Pia Nalaar; 2 Spireside Infiltrator; 2 Brazen Scourge; 1 Simian Spirit Guide; 1 Ravenous Baboons; 1 Skyship Stalker; 2 Harnessed Lightning; 16 Mountain"),
    ];
}

namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Worldwake.</summary>
static class WorldwakeRivals
{
    public static readonly Rival[] All =
    [
        // She knows which blade each of them needs, and has it out of the stone before they ask.
        new("Stoneforge Mystic", "Still Warm from the Stone", "4 Stoneforge Mystic; 3 Kor Duelist; 3 Kitesail Apprentice; 1 Kor Outfitter; 2 Armament Master; 2 Kor Skyfisher; 1 Stonehewer Giant; 1 Umezawa's Jitte; 1 Sword of Fire and Ice; 1 Basilisk Collar; 1 Trusty Machete; 1 Bonesplitter; 2 Journey to Nowhere; 1 Path to Exile; 16 Plains"),
        // A great house of vampires, where every death is charged to the guests; two servants who are no use without a mistress.
        new("Kalastria Highborn", "Good Help Is Hard to Find", "4 Kalastria Highborn; 3 Vampire Nighthawk; 2 Gatekeeper of Malakir; 2 Bloodghast; 2 Pulse Tracker; 2 Vampire Hexmage; 1 Bloodhusk Ritualist; 1 Malakir Bloodwitch; 2 Mindless Null; 1 Blade of the Bloodchief; 2 Feast of Blood; 1 Disfigure; 1 Urge to Feed; 16 Swamp"),
        // Makes more mana than it has any use for, and that is the use; what it does spend goes into things that take any amount.
        new("Omnath, Locus of Mana", "Saving It for Later", "4 Omnath, Locus of Mana; 3 Llanowar Elves; 2 Arbor Elf; 2 Greenweaver Druid; 1 Lotus Cobra; 2 Feral Hydra; 2 Wolfbriar Elemental; 2 Harmonize; 1 Rancor; 1 Whispersilk Cloak; 1 Doubling Cube; 1 Vines of Vastwood; 1 Overrun; 17 Forest"),
        // Nobody loses while he stands there, so everybody else here sees to it that somebody has to go, himself at last.
        new("Abyssal Persecutor", "You Haven't Lost Yet", "3 Abyssal Persecutor; 3 Fleshbag Marauder; 2 Abyssal Gatekeeper; 2 Gatekeeper of Malakir; 2 Nantuko Husk; 2 Bloodghast; 1 Anowon, the Ruin Sage; 1 Butcher of Malakir; 2 Bone Splinters; 2 Disfigure; 2 Hideous End; 1 Grim Discovery; 17 Swamp"),
        // Anything with a back can be ridden, once: lizards, boars, and a piece of the mountain.
        new("Goblin Roughrider", "Eight Seconds, Tops", "4 Goblin Roughrider; 3 Skitter of Lizards; 2 Goblin Shortcutter; 1 Goblin Bushwhacker; 2 Bladetusk Boar; 2 Grotag Thrasher; 2 Tuktuk Grunts; 1 Crusher Zendikon; 1 Quest for the Goblin Lord; 2 Goblin War Paint; 1 Bull Rush; 2 Burst Lightning; 17 Mountain"),
    ];
}

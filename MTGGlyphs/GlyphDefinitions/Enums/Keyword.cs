namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A keyword ability, keyword action or ability word as card text names it: "flying", "first strike", "cumulative upkeep", "jump-start", "venture into the dungeon", "landfall" - the name alone, with any cost or amount ("kicker {2}", "ward 1") read by the glyphs around it.</summary>
public enum Keyword
{
    Deathtouch,

    Defender,

    FirstStrike,

    DoubleStrike,

    Enchant,

    Equip,

    Flash,

    Flying,

    Haste,

    Hexproof,

    Indestructible,

    Intimidate,

    Landwalk,

    Plainswalk,

    Islandwalk,

    Swampwalk,

    Mountainwalk,

    Forestwalk,

    Desertwalk,

    Lifelink,

    Protection,

    Reach,

    Shroud,

    Trample,

    Vigilance,

    Attach,

    Counter,

    Exile,

    Fight,

    Regenerate,

    Sacrifice,

    Tap,

    Untap,

    Absorb,

    Affinity,

    Amplify,

    Annihilator,

    AuraSwap,

    Banding,

    BandsWithOther,

    BattleCry,

    Bestow,

    Bloodthirst,

    Bushido,

    Buyback,

    Cascade,

    Champion,

    Changeling,

    Cipher,

    [RegexPattern("clash with an opponent", "clash")]
    Clash,

    Conspire,

    Convoke,

    CumulativeUpkeep,

    Cycling,

    Delve,

    Detain,

    Devour,

    Dredge,

    Echo,

    Entwine,

    Epic,

    Evolve,

    Evoke,

    Exalted,

    Extort,

    Fading,

    Fateseal,

    Fear,

    Flanking,

    Flashback,

    Flip,

    Forecast,

    Fortify,

    Frenzy,

    Graft,

    Gravestorm,

    Haunt,

    Hideaway,

    Horsemanship,

    Infect,

    Kicker,

    LevelUp,

    LivingWeapon,

    Madness,

    Miracle,

    Modular,

    Monstrosity,

    Morph,

    Multikicker,

    Ninjutsu,

    Offering,

    Overload,

    Persist,

    Phasing,

    Poisonous,

    Populate,

    Proliferate,

    TimeTravel,

    Provoke,

    Prowl,

    Rampage,

    Rebound,

    Recover,

    Reinforce,

    Replicate,

    Retrace,

    Ripple,

    Scavenge,

    Scry,

    Shadow,

    Soulbond,

    Soulshift,

    [RegexPattern("splice onto instant or sorcery", "splice onto arcane", "splice")]
    Splice,

    SplitSecond,

    Storm,

    Sunburst,

    Suspend,

    [RegexPattern("totem armor", "umbra armor")]
    TotemArmor,

    Transfigure,

    Transform,

    Transmute,

    [RegexPattern("typecycling", "(basic land|plains|island|swamp|mountain|forest|sliver|wizard|halfling)cycling")]
    Typecycling,

    Undying,

    Unearth,

    Unleash,

    Vanishing,

    Wither,

    Battalion,

    Bloodrush,

    Channel,

    Chroma,

    Domain,

    FatefulHour,

    Grandeur,

    Hellbent,

    Heroic,

    Imprint,

    JoinForces,

    Kinship,

    Landfall,

    Metalcraft,

    Morbid,

    Radiance,

    Sweep,

    Threshold,

    Bury,

    Landhome,

    Substance,

    Devoid,

    Prowess,

    Ascend,

    Menace,

    Renown,

    Exert,

    Fuse,

    Fabricate,

    Ingest,

    Aftermath,

    Dash,

    Improvise,

    Ward,

    Crew,

    Investigate,

    Surveil,

    Connive,

    Discover,

    Incubate,

    Daybound,

    Nightbound,

    Mentor,

    Afterlife,

    Riot,

    Spectacle,

    Escape,

    Foretell,

    Disturb,

    Cleave,

    Training,

    Toxic,

    Backup,

    Bargain,

    Craft,

    Mutate,

    Embalm,

    Eternalize,

    [RegexPattern("jump-start")]
    JumpStart,

    Adapt,

    [RegexPattern("amass zombies", "amass orcs", "amass goblins", "amass")]
    Amass,

    Afflict,

    Partner,

    Companion,

    Encore,

    Boast,

    Blitz,

    Casualty,

    Enlist,

    Reconfigure,

    Squad,

    Prototype,

    Myriad,

    Melee,

    Skulk,

    Emerge,

    Escalate,

    Surge,

    Awaken,

    Megamorph,

    [RegexPattern("manifest dread")]
    ManifestDread,

    Manifest,

    Bolster,

    Support,

    Assist,

    Undaunted,

    Decayed,

    Plot,

    Saddle,

    Offspring,

    Gift,

    Impending,

    Disguise,

    Cloak,

    Suspect,

    Forage,

    Station,

    ReadAhead,

    Spree,

    Freerunning,

    Ravenous,

    LivingMetal,

    Dethrone,

    Outlast,

    Tribute,

    Exploit,

    Mobilize,

    Harmonize,

    Exhaust,

    Flurry,

    Renew,

    Endure,

    MoreThanMeetsTheEye,

    Specialize,

    Demonstrate,

    Compleated,

    Learn,

    [RegexPattern("start your engines!")]
    StartYourEngines,

    Warp,

    JobSelect,

    Increment,

    Earthbend,

    Waterbend,

    Explore,

    [RegexPattern("venture into the dungeon")]
    Venture,

    [RegexPattern("the ring tempts you")]
    TheRingTemptsYou,

    [RegexPattern("players finish voting")]
    PlayersFinishVoting,

    [RegexPattern("you become the monarch")]
    BecomeTheMonarch,

    [RegexPattern("you take the initiative")]
    TakeTheInitiative,

    CollectEvidence,

    Goad,

    Firebending,

    Recruit,

    [RegexPattern("empower jace", "empower")]
    Empower,

    Paradigm,

    [RegexPattern("for mirrodin!")]
    ForMirrodin,

    Storied,

    Teamwork,

    Airbend,

    Tiered,

    Blight,

    Mayhem,

    Sneak,

    [RegexPattern("web-slinging")]
    WebSlinging
}

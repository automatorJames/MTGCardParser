namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The kind of a counter, as card text names it before "counter": "+1/+1", "-1/-1", "charge", "loyalty", "poison", "stun", keyword counters ("flying", "first strike"), and the many named kinds ("doom", "crank!", "third-degree-burn").</summary>
public enum CounterType
{
    [RegexPattern(@"\+1/\+1")]
    PlusOnePlusOne,

    [RegexPattern("-1/-1")]
    MinusOneMinusOne,

    [RegexPattern(@"\+1/\+0")]
    PlusOnePlusZero,

    Charge,

    Defense,

    Energy,

    Exalted,

    Finality,

    Lore,

    Loyalty,

    Oil,

    Poison,

    Stun,

    Time,

    Deathtouch,

    DoubleStrike,

    FirstStrike,

    Flying,

    Haste,

    Hexproof,

    Indestructible,

    Lifelink,

    Menace,

    Reach,

    Shadow,

    Trample,

    Vigilance,

    Age,

    [RegexPattern("crank!")]
    Crank,

    Divinity,

    Fade,

    Ki,

    Level,

    Rad,

    Shield,

    Spore,

    Ticket,

    Brick,

    Depletion,

    Experience,

    Quest,
    Rally,
    Promotion,
    Cell,
    Odor,
    Saurian,
    Sin,

    Storage,

    Verse,

    Acorn,

    Aim,

    Blaze,

    Blood,

    Bounty,

    Coin,

    Collection,

    Corpse,

    Delay,

    Devotion,

    Doom,

    Dream,

    Egg,

    Eon,

    Fate,

    Feather,

    Fetch,

    Flame,

    Flood,

    Fungus,

    Fuse,

    Gold,

    Growth,

    Hatchling,

    Healing,

    Hit,

    Hour,

    Ice,

    Infection,

    Judgment,

    Landmark,

    Luck,

    Net,

    Omen,

    Page,

    Plague,

    Point,

    Pressure,

    Scream,

    Slime,

    Soul,

    Study,

    Tide,

    Velocity,

    Void,

    Wind,

    Wish,

    Aegis,

    Arrow,

    Arrowhead,

    Awakening,

    Bait,

    Blessing,

    Blight,

    Bloodline,

    Bloodstain,

    Book,

    Bore,

    Brain,

    Bribery,

    Burden,

    Cage,

    Carrion,

    Chip,

    Chorus,

    Contested,

    Credit,

    Croak,

    Crystal,

    Component,

    Corruption,

    Cube,

    Currency,

    Death,

    Descent,

    Despair,

    Discovery,

    Dread,

    Duty,

    Echo,

    Elixir,

    Ember,

    Enlightened,

    Eruption,

    Everything,

    Eyeball,

    Eyestalk,

    Feeding,

    Fellowship,

    Filibuster,

    Foreshadow,

    Funk,

    Fury,

    Gem,

    Ghostform,

    Globe,

    Glyph,

    Hack,

    Harmony,

    Hatching,

    Hone,

    Hoofprint,

    Hope,

    Hourglass,

    Hunger,

    Husk,

    Impostor,

    Incarnation,

    Incubation,

    Influence,

    Ingenuity,

    Intel,

    Intervention,

    Isolation,

    Invitation,

    Javelin,

    Kick,

    Knickknack,

    Knowledge,

    Loot,

    Magnet,

    Manifestation,

    Mannequin,

    Matrix,

    Memory,

    Midway,

    Mine,

    Mining,

    Mire,

    Music,

    Muster,

    Necrodermis,

    Nest,

    Night,

    Ore,

    Pain,

    Palliation,

    Paralyzation,

    Pause,

    Petal,

    Petrification,

    Phylactery,

    Phyresis,

    Pin,

    Plot,

    Polyp,

    [RegexPattern("Pop!")]
    Pop,

    Possession,

    Prey,

    Pupa,

    Rejection,

    Reprieve,

    Rev,

    Revival,

    Ribbon,

    Ritual,

    Rope,

    Rust,

    Scroll,

    Shell,

    Shoe,

    Shred,

    Skewer,

    Silver,

    Sleep,

    Sleight,

    Slumber,

    Soot,

    Spark,

    Spite,

    Stash,

    Story,

    Strife,

    Supply,

    Suspect,

    Takeover,

    Task,

    Theft,

    [RegexPattern("third-degree-burn")]
    ThirdDegreeBurn,

    Tower,

    Training,

    Trap,

    Treasure,

    Unity,

    Unlock,

    Valor,

    Vitality,

    Vortex,

    Vow,

    Voyage,

    Wage,

    Winch,

    Art,

    BasePower,

    BaseToughness,

    Day,

    Glass,

    Hole,

    Manabond,

    Milk,

    Primeval,

    Rebuilding,

    Release,

    Resonance,

    Shy,

    Stroopwafel,

    Token,

    Plan,

    Conqueror,

    Fire,

    Refine,

    Film,

    Invasion,

    Ingredient,

    Traffic
}

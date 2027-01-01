namespace MTGEngine.Core;

/// <summary>
/// An object's characteristics as they are now: printed values, then counters, temporary effects, and the static
/// abilities of permanents on the battlefield. A light version of the layer system: type, subtype and color changes
/// first, then abilities, then power and toughness, the type changes and the abilities given and taken each in timestamp
/// order (613.7) - enough for anthems, pumps, +1/+1 counters, keyword grants,
/// granted abilities, combat restrictions, losing all abilities, animation and "nonbasic lands are mountains".
/// </summary>
public sealed record Characteristics(
    int Power,
    int Toughness,
    ImmutableHashSet<string> Keywords,
    ImmutableHashSet<string> Types,
    ImmutableHashSet<string> Subtypes,
    ImmutableHashSet<Color> Colors,
    bool LostAbilities,
    ImmutableHashSet<string> Restrictions,
    ImmutableList<Ability> Abilities,
    ImmutableList<CombatRule> CombatRules = null,
    ImmutableHashSet<string> Supertypes = null,
    int? BasePower = null,
    int? BaseToughness = null,
    bool NoIntrinsicMana = false)
{
    // NoIntrinsicMana: it lost all abilities, the mana ability its basic land types give it (305.6) among them.

    public ImmutableList<CombatRule> Rules => CombatRules ?? ImmutableList<CombatRule>.Empty;

    /// <remarks>"Hexproof from [quality]" is a hexproof ability, so what asks for hexproof finds it ("creatures with hexproof");
    /// targeting reads the quality instead (Resolver.Protected).</remarks>
    public bool HasKeyword(string keyword) =>
        CardDefinition.Normalize(keyword) is var named && (Keywords.Contains(named)
            || named == "Hexproof" && Keywords.Any(x => x.StartsWith(KeywordAbilities.HexproofFrom, StringComparison.Ordinal)));

    public bool IsCreature => Types.Contains("Creature");

    // (Taken along by a copy with other abilities, which makes its own.)
    GameState.Aside<AbilityFacts> _facts;
    internal AbilityFacts Facts => _facts.Value is { } known && ReferenceEquals(known.Abilities, Abilities) ? known : _facts.Value = new(Abilities);

    static readonly string[] _numberWords = ["Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];

    /// <summary>How many more creatures "can block an additional seven creatures", "up to two additional creatures" allows; 1 for "an additional creature".</summary>
    public static int AdditionalBlocks(string count) =>
        Array.FindIndex(_numberWords, word => count?.Contains(word, StringComparison.Ordinal) == true) is var at and >= 0 ? at + 2 : 1;

    /// <summary>The standing rule a "can block …" count is kept as: any number, one more, or that many more ("BlockAdditional7").</summary>
    public static string BlockAllowance(string count) =>
        count is "AnyNumberOfCreatures" or "AnyNumber" ? "BlockAny" : AdditionalBlocks(count) is var more and > 1 ? $"BlockAdditional{more}" : "BlockAdditional";

    /// <summary>How many creatures beyond the first this one may block: every "can block an additional …" on it together.</summary>
    public int ExtraBlocks => Restrictions.Contains("BlockAdditional") || Restrictions.Any(x => x.StartsWith("BlockAdditional", StringComparison.Ordinal))
        ? Restrictions.Where(x => x.StartsWith("BlockAdditional", StringComparison.Ordinal)).Max(x => int.TryParse(x["BlockAdditional".Length..], out var more) ? more : 1)
        : 0;

    /// <summary>Whether a combat action is denied: "Attack", "Block", "BeBlocked".</summary>
    public bool Cant(string action) => Restrictions.Contains(action);

    /// <summary>Whether a standing rule applies to the object: "AssignsDamageByToughness".</summary>
    public bool Has(string rule) => Restrictions.Contains(rule);

    [ThreadStatic] static int _judgingCondition;

    static readonly ImmutableHashSet<string> _landTypes =
        ["Plains", "Island", "Swamp", "Mountain", "Forest", "Desert", "Gate", "Cave", "Lair", "Locus", "Mine", "PowerPlant", "Tower", "Sphere", "Town", "Planet", "Urzas"];

    public static bool IsLandType(string subtype) => _landTypes.Contains(subtype);

    /// <summary>The subtypes of spells and planeswalkers that records name in one list with creature types.</summary>
    static readonly ImmutableHashSet<string> _neverCreatures = ["Arcane", "Lesson", "Trap", "Omen", "Adventure", "Angrath", "Yanling"];

    /// <summary>Whether it has the type a text names where creature types are named. What is every creature type (Changeling) is no Equipment, Aura or Forest.</summary>
    public bool IsOfNamedType(string type) => Subtypes.Contains(type) || HasKeyword("Changeling") && IsCreatureType(type);

    /// <summary>Whether a subtype named beside creature types is one of them, and not an artifact's, an enchantment's, a land's or a spell's.</summary>
    internal static bool IsCreatureType(string type) =>
        !IsLandType(type) && !TypeChange.OtherSubtypes.Contains(type) && !_neverCreatures.Contains(type);

    /// <summary>"Is every land type": all of them, the basic ones among them.</summary>
    public static IEnumerable<string> LandTypes => _landTypes;

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Power, int Toughness)?> _statCounters = new();

    /// <summary>The counters that give the permanent they are on a keyword ability.</summary>
    public static readonly HashSet<string> KeywordCounters = new(StringComparer.OrdinalIgnoreCase)
    {
        "flying", "first strike", "double strike", "deathtouch", "haste", "hexproof", "indestructible", "lifelink", "menace", "reach", "trample", "vigilance", "exalted", "decayed", "shadow",
        // As some lines name them, run together.
        "firststrike", "doublestrike",
    };

    /// <summary>A counter of hexproof from a quality ("hexproof from Black") is a keyword counter too (122.1b).</summary>
    public const string HexproofFromCounter = "hexproof from ";

    public static bool IsKeywordCounter(string kind) => KeywordCounters.Contains(kind) || kind.StartsWith(HexproofFromCounter, StringComparison.OrdinalIgnoreCase);

    /// <summary>What a counter of this kind adds to power and toughness ("+1/+1", "-0/-1", "+2/+0"), or null for other kinds.</summary>
    public static (int Power, int Toughness)? StatCounter(string kind) => _statCounters.GetOrAdd(kind, static k =>
        System.Text.RegularExpressions.Regex.Match(k, @"^([+-]\d+)/([+-]\d+)$") is { Success: true } m
            ? (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value))
            : null);

    /// <summary>
    /// The allowance a "can … as though" grants, as a restriction word the combat rules read: attacking despite
    /// defender or as though it had haste, blocking creatures with shadow. Being blockable as though a creature didn't
    /// have landwalk is what the engine already does, so it grants nothing. Null for one the engine doesn't know.
    /// </summary>
    public const string BlockAsThoughReach = "BlockAsThoughReach";

    public static string AsThough(CanAsThough asThough) =>
        (asThough.Action, asThough.Keyword) switch
        {
            ("Attack", "Defender") => "AttackDespiteDefender",
            ("Attack", "Haste") => "AttackAsThoughHaste",
            ("Activate", "Haste") => "ActivateAsThoughHaste",
            ("Block", "Shadow") => "BlockShadow",
            // "Can block creatures with landwalk abilities as though they didn't have those abilities" (Street Savvy).
            ("Block", "Landwalk") => "BlockLandwalk",
            // "Tapped creatures you control can block as though they were untapped."
            ("Block", "Untapped") => "BlockTapped",
            ("BeBlocked", { } walk) when walk.EndsWith("walk") => "Landwalk",
            // "Can be the target of spells and abilities … as though it didn't have hexproof", "… shroud" (TargetableBy).
            (TargetedAction, "Hexproof" or "Shroud") when !asThough.Had => "TargetableDespite" + asThough.Keyword,
            _ => null,
        };

    /// <summary>The action of being targeted, as a "can … as though" names it.</summary>
    public const string TargetedAction = "BeTargeted";

    /// <summary>The restriction of what can't be the target of spells or activated abilities, but can of triggered ones.</summary>
    public const string TargetedBySpellsOrActivated = "BeTargetedBySpellsOrActivated";

    /// <summary>
    /// The restriction word for being targetable despite a keyword by one player's spells and abilities:
    /// "TargetableDespiteHexproof|1" (read by Resolver.Protected).
    /// </summary>
    public static string TargetableBy(string despite, PlayerId player) => $"{despite}|{player.Value}";

    /// <summary>
    /// A protection another permanent gives, by the choice made for that permanent: "enchanted creature has protection from
    /// the chosen color", "Humans you control have protection from creatures of the chosen type".
    /// </summary>
    static string ChosenBySource(string named, GameObject source, GameObject affected) =>
        // "Enchanted creature has landwalk of the chosen type", "this creature has …": the land type its source chose.
        named == global::MTGEngine.Core.Keywords.ChosenTypeLandwalk ? (source?.Chosen("LandType") is { } landType ? landType + "walk" : named)
        : source is null || source.Id == affected.Id ? named : named switch
        {
            "ProtectionFromTheChosenColor" when global::MTGEngine.Core.Colors.OfName(source.Chosen("Color")) is { } color => global::MTGEngine.Core.Keywords.ProtectionFrom + color,
            "ProtectionFromTheChosenCardType" when source.Chosen("CardType") is { } cardType => global::MTGEngine.Core.Keywords.ProtectionFrom + cardType,
            "ProtectionFromCreaturesOfTheChosenType" when source.Chosen("CreatureType") is { } type => global::MTGEngine.Core.Keywords.ProtectionFrom + global::MTGEngine.Core.Keywords.OfType + type,
            _ => named,
        };

    /// <summary>
    /// A keyword taken away: "loses hexproof" its hexproof from a quality too (a hexproof ability), "loses all landwalk
    /// abilities" each landwalk; "loses protection from black" leaves any other protection it has.
    /// </summary>
    static void Lose(ImmutableHashSet<string>.Builder keywords, string named)
    {
        keywords.Remove(named);
        if (named == "Hexproof")
            keywords.ExceptWith(keywords.Where(x => x.StartsWith(KeywordAbilities.HexproofFrom, StringComparison.Ordinal)).ToList());
        // "Loses all 'bands with other' abilities" (Shelkin Brownie, Tolaria): whatever they band with.
        if (named == "BandsWithOther")
            keywords.ExceptWith(keywords.Where(x => x.StartsWith("BandsWithOther", StringComparison.Ordinal)).ToList());
        if (named == "Landwalk")
            keywords.ExceptWith(keywords.Where(x => global::MTGEngine.Core.Keywords.Landwalk(x) is not null).ToList());
        if (named.StartsWith(global::MTGEngine.Core.Keywords.ProtectionFrom, StringComparison.Ordinal) && keywords.Any(x => x.StartsWith(global::MTGEngine.Core.Keywords.ProtectionFrom, StringComparison.Ordinal)))
            keywords.Add("Protection");
    }

    /// <summary>
    /// Adds a keyword something gives. Instances of toxic add up (702.164b: the total toxic value is the sum of every N), so one more
    /// toxic 1 on a creature with toxic 1 is kept as "Toxic:2" in the set.
    /// </summary>
    static void Gain(ImmutableHashSet<string>.Builder keywords, string named)
    {
        if (named?.StartsWith(Toxic, StringComparison.Ordinal) == true && int.TryParse(named[Toxic.Length..], out var more)
            && keywords.FirstOrDefault(x => x.StartsWith(Toxic, StringComparison.Ordinal)) is { } had && int.TryParse(had[Toxic.Length..], out var so))
        {
            keywords.Remove(had);
            named = Toxic + (so + more);
        }
        keywords.Add(named);
    }

    const string Toxic = "Toxic:";

    /// <summary>Runs a condition judged inside characteristics (a lasting effect's "for as long as"), where nested characteristics leave statics out so it can't recurse.</summary>
    public static int JudgingDepth => _judgingCondition;

    public static T Judging<T>(Func<T> judge)
    {
        _judgingCondition++;
        try { return judge(); }
        finally { _judgingCondition--; }
    }

    /// <summary>
    /// <paramref name="obj"/>'s characteristics with every static, whatever is being judged when it's asked: what the reducer keeps
    /// as a permanent leaves (GameState.LastKnownTraits), which must come out the same when the log is replayed outside the game.
    /// </summary>
    public static Characteristics Settled(GameState state, GameObject obj)
    {
        var (judging, plain, comparing) = (_judgingCondition, _readingPlain, Filters.Comparing);
        (_judgingCondition, _readingPlain, Filters.Comparing) = (0, false, 0);
        try { return Of(state, obj); }
        finally { (_judgingCondition, _readingPlain, Filters.Comparing) = (judging, plain, comparing); }
    }

    /// <summary>
    /// Set while a card elsewhere is looked at as though it were on the battlefield (a library search's "Plains card"): the
    /// statics on the battlefield don't reach it, as it isn't there (Prismatic Omen's "lands you control are every basic land
    /// type" made a Forest in the library a Plains for Flagstones of Trokair). Answers then aren't kept.
    /// </summary>
    [ThreadStatic] public static bool WhereItReallyIs;

    /// <summary>A judgement of a card looked at as though on the battlefield, without the battlefield's statics reaching it (<see cref="WhereItReallyIs"/>).</summary>
    public static T AsWhereItIs<T>(Func<T> judge)
    {
        var was = WhereItReallyIs;
        WhereItReallyIs = true;
        try { return judge(); }
        finally { WhereItReallyIs = was; }
    }

    public static Characteristics Of(GameState state, GameObject obj, bool withStatics = true)
    {
        // A static's condition is judged on characteristics without statics, so conditions can't recurse into themselves.
        withStatics &= _judgingCondition == 0;
        // Only the answers judged outside a condition are kept: inside one, the same question is asked with statics left out.
        if (_judgingCondition > 0 || Filters.Comparing > 0 || WhereItReallyIs || _beforeKeywordReaders)
            return Compute(state, obj, withStatics);
        var known = state.Answers.Traits;
        if (known.Of(obj, withStatics) is { } cached)
            return cached;
        var computed = Compute(state, obj, withStatics);
        known.Add(obj, withStatics, computed);
        return computed;
    }

    static CardDefinition FaceDownAs(GameObject obj) => obj.Chosen(Game.Cloaked) is not null ? _cloaked.GetValue(obj.Card, Game.CloakedCard) : _faceDown.GetValue(obj.Card, Game.FaceDownCard);
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, CardDefinition> _faceDown = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, CardDefinition> _cloaked = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, CardDefinition> _prototyped = new();

    internal static CardDefinition AsPrototype(CardDefinition card) => _prototyped.GetValue(card, Prototyped);

    /// <summary>A card's prototype: "prototype {1}{w} — 2/2" as its mana cost, the colors of that cost, and that power and toughness.</summary>
    internal static CardDefinition Prototyped(CardDefinition card)
    {
        if (card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => x.Keyword == "Prototype") is not { Cost: PayMana cost } prototype)
            return card;
        var mana = ManaCost.Parse(string.Concat(cost.Symbols));
        return card with
        {
            ManaCost = mana,
            Colors = mana.Colored.Keys.Concat(mana.Hybrid.SelectMany(x => x)).Concat(mana.TwoOrColors).Concat(mana.Phyrexians.SelectMany(x => x)).ToImmutableHashSet(),
            Power = prototype.Stats?.Power is Fixed { Value: var power } ? power : card.Power,
            Toughness = prototype.Stats?.Toughness is Fixed { Value: var toughness } ? toughness : card.Toughness,
        };
    }

    /// <summary>Whether a card says what it is in every zone: a characteristic-defining ability (604.3).</summary>
    internal static bool DefinesItself(CardDefinition card) => card.Abilities.OfType<StaticAbility>().Where(x => x.While is null).SelectMany(x => Continuous(x.Effect))
        .Any(x => x is SetStats { Objects: null or Self } or BecomesAspect { Objects: Self, Duration: null } or WhileElsewhere);

    /// <summary>
    /// Whether an object is just what its card says: no counters, no choice of how it was cast, nothing that lasts on it and no static that
    /// reaches it. So most are, most of the time, and what <see cref="Work"/> makes of them is the card's alone. (What it reads of
    /// an object or a state has to be asked about here: with VERIFY_QUIET defined, both are worked out and held against each other.)
    /// </summary>
    static bool Alone(GameState state, GameObject obj, bool withStatics, CardFacts card)
    {
        var there = obj.Zone == Zone.Battlefield;
        if (obj.FaceDown && obj.Zone is not (Zone.Battlefield or Zone.Stack) || CastAsAnother(obj.CastWith) || !obj.CounterMap.IsEmpty || card.Leveled || obj.BothHalves || there && (Game.IsRoom(obj) || Game.RingLevel(state, obj) > 0))
            return false;
        foreach (var held in state.Temporary)
            if (held.Target == obj.Id)
                return false;
        if (!withStatics)
            return !(_judgingCondition > 0 && !_readingPlain && there && PlainStatics(state).Count > 0);
        if (!there && card.DefinesItself)
            return false;
        var reaching = Reaching(state);
        // (Those that read types or sizes as they end up reach it by what they become, below.)
        if (there && reaching.AsTheyEndUp)
            return false;
        foreach (var (_, objects, source) in WhereItReallyIs ? reaching.All : there ? reaching.Here : reaching.Elsewhere)
            if (objects is Self ? source.Id == obj.Id && there : Applies(state, objects, source, obj))
                return false;
        return there || obj.Zone is not (Zone.Hand or Zone.Graveyard) || !Game.GrantedInZone(state, obj).Any();
    }

    /// <summary>The statics of a state by what they can reach: worked out once, as they are held against every object.</summary>
    internal sealed class Reach
    {
        /// <summary>On the battlefield, and anywhere else; one names either (<see cref="ReachesElsewhere"/>), but for a union of both.</summary>
        public (Effect Effect, Selector Objects, GameObject Source)[] All, Here, Elsewhere;

        /// <summary>One reads types or sizes as the others leave them.</summary>
        public bool AsTheyEndUp;

        /// <summary>Those that reach what has or lacks a keyword ("creatures you control with flying get +1/+1").</summary>
        public (Effect Effect, Selector Objects, GameObject Source)[] KeywordReaders;
    }

    static Reach Reaching(GameState state)
    {
        if (state.Answers.Reaching is { } known)
            return known;
        var statics = StaticEffects(state).ToArray();
        return state.Answers.Reaching = new()
        {
            All = statics,
            Here = Array.FindAll(statics, x => !ReachesElsewhere(x.Objects)),
            Elsewhere = Array.FindAll(statics, x => NamesElsewhere(x.Objects)),
            AsTheyEndUp = Array.Exists(statics, x => ReadsTypes(x.Objects) || JudgedLast(x.Effect, x.Objects)),
            KeywordReaders = Array.FindAll(statics, x => x.Effect is not CombatRestriction && ReadsKeywords(x.Objects) && TypeChangeOf(x.Effect, x.Source) is null),
        };
    }

    /// <summary>Set while a permanent is worked out without the statics that reach by keyword, for them to be judged on it (<see cref="Work"/>).</summary>
    [ThreadStatic] static bool _beforeKeywordReaders;

    /// <summary>Whether <see cref="AppliesElsewhere"/> can be true of any object.</summary>
    static bool NamesElsewhere(Selector objects) =>
        objects is Union union ? union.Members.Any(NamesElsewhere) : objects is ObjectSelector selector && (InZone(selector) is not null || ReachesElsewhere(selector));

    /// <summary>Whether something was cast in a way that says what it is (<see cref="Work"/>), and not only from where or when.</summary>
    static bool CastAsAnother(ImmutableHashSet<string> how) =>
        // (Asked each time, not kept: nearly every spell has a set of its own, and to keep something with each costs more than to look.)
        how is { Count: > 0 } && (how.Contains("Prototyped") || how.Contains("Impending") || how.Contains("Suspended") || how.Contains("Dashed") || how.Contains("Blitz") || how.Contains("Bestowed"));

    /// <summary>One addition to a permanent's power and toughness over its base and its counters: what gave it, and whether it ends (<see cref="TemporaryEffect"/>) or stands as long as its source does.</summary>
    public sealed record StatChange(ObjectId? From, int Power, int Toughness, bool Passing);

    [ThreadStatic] static List<StatChange> _changes;

    /// <summary>What adds to a permanent's power and toughness now besides counters, each apart, as <see cref="Of"/> adds them up (for showing them; the game never asks).</summary>
    public static IReadOnlyList<StatChange> Changes(GameState state, GameObject obj)
    {
        List<StatChange> changes = _changes = [];
        try { Work(state, obj, true); }
        finally { _changes = null; }
        return changes;
    }

    static Characteristics Compute(GameState state, GameObject obj, bool withStatics)
    {
        // (What a face-down one is, its card there says: that of a 2/2 without a name.)
        var card = CardFacts.Of(obj.FaceDown && obj.Zone is Zone.Battlefield or Zone.Stack ? FaceDownAs(obj) : obj.Card);
        if (!Alone(state, obj, withStatics, card))
            return Work(state, obj, withStatics);
#if VERIFY_QUIET
        var worked = Work(state, obj, withStatics);
        if (card.Traits is { } kept && Told(kept) != Told(worked))
            throw new InvalidOperationException($"VERIFY_QUIET: {obj.Card.Name} isn't what its card says: {Told(kept)}; {Told(worked)}");
        static string Told(Characteristics x) => string.Join(" ", x.Power, x.Toughness, x.LostAbilities, x.BasePower, x.BaseToughness, x.NoIntrinsicMana, x.Rules.Count, string.Join(",", x.Keywords.Order()), string.Join(",", x.Types.Order()),
            string.Join(",", x.Subtypes.Order()), string.Join(",", x.Supertypes.Order()), string.Join(",", x.Colors.Order()), string.Join(",", x.Restrictions.Order()), string.Join(",", x.Abilities.Select(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode)));
#endif
        return card.Traits ??= Work(state, obj, withStatics);
    }

    static Characteristics Work(GameState state, GameObject obj, bool withStatics)
    {
        // (Taken here, so that what's worked out of other permanents on the way isn't listed.)
        var changes = _changes;
        _changes = null;
        // A face-down spell or permanent is a nameless, colorless 2/2 creature with no abilities.
        if (obj.FaceDown && obj.Zone is Zone.Battlefield or Zone.Stack)
            obj = obj with { Card = FaceDownAs(obj) };
        // Cast for its prototype cost, it has the prototype's mana cost, color, power and toughness.
        else if (obj.WasCastWith("Prototyped") && obj.Zone is Zone.Battlefield or Zone.Stack)
            obj = obj with { Card = AsPrototype(obj.Card) };
        // Cast for its impending cost, it isn't a creature while it has time counters.
        if (obj.WasCastWith("Impending") && obj.Zone == Zone.Battlefield && obj.CountersOf("time") > 0 && obj.Card.Types.Contains("Creature"))
            obj = obj with { Card = obj.Card with { Types = obj.Card.Types.Remove("Creature") } };
        // Layer 1 static copy effects ("enchanted creature is a copy of the chosen creature", Metamorphic Alteration).
        if (withStatics && obj.Zone == Zone.Battlefield)
            foreach (var (effect, objects, source) in StaticEffects(state))
                if (effect is BecomeCopy { Verb: "Becomes", Duration: null } copy && Applies(state, objects, source, obj)
                    && CopyModelOf(state, copy, source) is { } model)
                    obj = obj with { Card = Game.WithExceptions(model.Card, obj, copy.Exceptions).Copy };
        // A room has the abilities and colors of its open doors: both halves' when fully unlocked, none with both locked.
        if (obj.Zone == Zone.Battlefield && Game.IsRoom(obj) && Game.UnlockedDoorsOf(obj) is not 1 and var doors)
            obj = obj with { Card = obj.Card with { Abilities = Game.PrintedAbilities(obj), Keywords = doors == 0 ? [] : obj.Card.Keywords,
                Colors = doors == 0 ? [] : obj.Card.Colors.Union((obj.Transformed ? obj.FrontFace : obj.Card.Back)?.Colors ?? []) } };
        var card = obj.Card;
        var power = card.Power ?? 0;
        var toughness = card.Toughness ?? 0;
        var keywords = card.Keywords.ToBuilder();
        // A creature cast as its last time counter was removed has haste, and one cast for its dash cost.
        if (obj.Zone == Zone.Battlefield && (obj.WasCastWith("Suspended") || obj.WasCastWith("Dashed") || obj.WasCastWith("Blitz")))
            keywords.Add("Haste");
        var restrictions = ImmutableHashSet.CreateBuilder<string>();
        var rules = ImmutableList.CreateBuilder<CombatRule>();
        var abilities = card.Abilities.ToBuilder();
        var types = card.Types;
        var subtypes = card.Subtypes;
        var supertypes = card.Supertypes;
        // A Ring-bearer is legendary and has the Ring's abilities so far (Game.TemptWithRing).
        if (Game.RingLevel(state, obj) is > 0 and var ringLevel)
        {
            supertypes = supertypes.Add("Legendary");
            abilities.AddRange(Game.RingAbilities(ringLevel));
        }
        // Bestowed and attached, it's an aura, not a creature; when what it enchants leaves, it's a creature again.
        if (obj.Zone == Zone.Battlefield && obj.AttachedTo is not null && obj.WasCastWith("Bestowed"))
        {
            types = types.Remove("Creature");
            subtypes = subtypes.Add("Aura");
        }
        var colors = card.Colors;
        // A split card anywhere but the stack is both halves' colors (709.4): Fire // Ice in hand is red and blue.
        if (obj.BothHalves)
            colors = colors.Union(card.Back.Colors);
        var lost = false;

        // (What has been made of a permanent since isn't of the spell it was cast as: The Fantasticar, an artifact creature by now, was a noncreature spell.)
        var spellBefore = obj.Zone == Zone.Stack && state.Object(obj.Id) is { Zone: Zone.Battlefield };
        var temporary = state.Temporary.Where(x => x.Target == obj.Id && !spellBefore && x.ActiveIn(state)).ToList();
        // A type change whose reach depends on the types an object has ("basic lands of the first chosen type are …") is
        // judged on the types as the other changes leave them, after them (613.8).
        var dependent = withStatics && obj.Zone == Zone.Battlefield ? StaticEffects(state).Where(x => ReadsTypes(x.Objects) && TypeChangeOf(x.Effect, x.Source) is not null).ToList() : [];
        // "Creatures with power greater than the number of cards in your hand can't attack" (Ensnaring Bridge): a restriction that
        // reads power or toughness is judged on them as they end up (a Germ's 0/0 with Batterskull's +4/+4), after the pumps. So is one that
        // reads keywords ("creatures without flying can't attack", Moat): with those other effects give, as Flight does.
        var bySize = withStatics && obj.Zone == Zone.Battlefield ? StaticEffects(state).Where(x => JudgedLast(x.Effect, x.Objects)).ToList() : [];
        // "Creatures you control with flying get +1/+1" (Favorable Winds) reaches those given flying by something else (Flight), and not
        // those that lost it (613.8): judged on what the permanent is without such statics.
        var keywordReaders = withStatics && obj.Zone == Zone.Battlefield && !WhereItReallyIs ? Reaching(state).KeywordReaders : [];
        Characteristics withoutReaders = null;
        if (keywordReaders.Length > 0 && !_beforeKeywordReaders)
        {
            _beforeKeywordReaders = true;
            try { withoutReaders = Work(state, obj, true); }
            finally { _beforeKeywordReaders = false; }
        }
        bool Reaches((Effect Effect, Selector Objects, GameObject Source) x, GameObject on) =>
            keywordReaders.Length > 0 && keywordReaders.Contains(x) ? withoutReaders is not null && Applies(state, x.Objects, x.Source, obj, withoutReaders) : Applies(state, x.Objects, x.Source, on);
        var statics = withStatics ? StaticEffects(state).Where(x => (dependent.Count == 0 || !dependent.Contains(x)) && !bySize.Contains(x) && Reaches(x, obj)).ToList() : [];
        // 604.3: a characteristic-defining ability works in every zone — "Tarmogoyf's power is equal to …" in the hand, "Ghostfire
        // is colorless" on the stack, "this card is all colors" in the library: the card's own, unconditional, saying what it is.
        if (withStatics && obj.Zone != Zone.Battlefield)
            foreach (var own in obj.Card.Abilities.OfType<StaticAbility>().Where(x => x.While is null).SelectMany(x => Continuous(x.Effect)))
                if (own is SetStats { Objects: null or Self } or BecomesAspect { Objects: Self, Duration: null })
                    statics.Add((own, new Self(), obj));
                // "As long as Grist isn't on the battlefield, it's a 1/1 insect creature in addition to its other types."
                else if (own is WhileElsewhere elsewhere)
                    statics.Add((elsewhere.Effect, new Self(), obj));
        // Inside a condition or a count, statics are left out so nothing can recurse; but those that state no condition
        // and only say what a thing is ("each land is a swamp in addition to its other land types", "permanents with ice
        // counters on them are snow", "equipped creature is every creature type") are still read, so "as long as you
        // control a swamp" and "the number of snow permanents" see them.
        List<(Effect Effect, Selector Objects, GameObject Source)> plain = [];
        if (!withStatics && _judgingCondition > 0 && !_readingPlain && obj.Zone == Zone.Battlefield && PlainStatics(state) is { Count: > 0 } saying)
        {
            _readingPlain = true;
            try { plain = saying.Where(x => Applies(state, x.Objects, x.Source, obj)).ToList(); }
            finally { _readingPlain = false; }
        }

        // Types, subtypes and colors (layers 4 and 5): statics and effects for a while in timestamp order (613.7) — a
        // static's from when its source entered or was attached, an effect's from when it began; on a tie, statics first.
        var loseLandAbilities = false;
        var loseCreatureTypes = false;
        void Change(TypeChange change)
        {
            if (change is null)
                return;
            if (change.Types is { Count: > 0 })
                types = change.InAddition || change.Retains ? types.Union(change.Types) : change.Types.ToImmutableHashSet();
            // "Loses all creature types" / "becomes a Human" (Wishful Merfolk): clear old creature types before adding new ones.
            if (change.RemovesCreatureTypes)
            {
                subtypes = subtypes.Where(x => IsLandType(x) || TypeChange.OtherSubtypes.Contains(x)).ToImmutableHashSet();
                loseCreatureTypes = true;
            }
            // "Loses all land types" (Alpine Moon).
            if (change.RemovesLandTypes)
                subtypes = subtypes.Where(x => !IsLandType(x)).ToImmutableHashSet();
            if (change.Subtypes is { Count: > 0 })
            {
                if (change.InAddition || change.Retains)
                    subtypes = subtypes.Union(change.Subtypes);
                else if (change.Subtypes.All(IsLandType) && types.Contains("Land"))
                {
                    // A land given a land type loses its other land types and the abilities of its rules text (305.7). "Is a colorless forest
                    // land" (Song of the Dryads), its card types set too, leaves it no other subtype either (205.1a): an equipment is one no longer.
                    subtypes = change.Types is { Count: > 0 } ? change.Subtypes.ToImmutableHashSet() : subtypes.Where(x => !IsLandType(x)).ToImmutableHashSet().Union(change.Subtypes);
                    loseLandAbilities = true;
                }
                else
                    subtypes = change.Subtypes.ToImmutableHashSet();
            }
            if (change.Colors is { } newColors)
                colors = change.InAddition && !change.OnlyTheseColors ? colors.Union(newColors) : newColors.ToImmutableHashSet();
            if (change.Supertypes is { Count: > 0 } gainedSupertypes)
                supertypes = supertypes.Union(gainedSupertypes);
            if (change.Removes is { Count: > 0 } removed)
                types = types.Except(removed);
            // "No longer an equipment", "no longer snow", "except it isn't legendary".
            if (change.RemovesSubtypes is { Count: > 0 } removedSubtypes)
                subtypes = subtypes.Except(removedSubtypes);
            if (change.RemovesSupertypes is { Count: > 0 } removedSupertypes)
                supertypes = supertypes.Except(removedSupertypes);
        }
        List<(int Stamp, int Order, TypeChange Change)> typeChanges = [];
        foreach (var (effect, _, source) in statics.Concat(plain))
            if (TypeChangeOf(effect, source) is { } change)
                typeChanges.Add((source.Timestamp, typeChanges.Count, change));
        // "Has the … creature types of the last creature card exiled with it. it's still a shapeshifter": in its source's
        // timestamp order, its creature types become that card's (and the one kept), its other subtypes staying.
        var takesEveryCreatureType = false;
        foreach (var (effect, _, source) in statics)
            if (effect is HasCharacteristicsOf having && having.Characteristics.Contains("CreatureTypes") && TakenFrom(state, having, source) is { } model)
            {
                var taken = model.Subtypes.Where(x => !IsLandType(x) && !TypeChange.OtherSubtypes.Contains(x)).ToImmutableList();
                typeChanges.Add((source.Timestamp, typeChanges.Count, new TypeChange(RemovesCreatureTypes: true)));
                typeChanges.Add((source.Timestamp, typeChanges.Count, new TypeChange(Subtypes: having.Still is { } kept ? taken.Add(kept) : taken, InAddition: true)));
                // A changeling card is every creature type: so is what takes its creature types.
                takesEveryCreatureType |= model.HasKeyword("Changeling");
            }
        foreach (var effect in temporary)
            if (effect.TypeChange is { } change)
                typeChanges.Add((effect.Timestamp, typeChanges.Count, change));
        foreach (var (_, _, change) in typeChanges.OrderBy(x => x.Stamp).ThenBy(x => x.Order))
            Change(change);
        // Where a change of types that reached the object came from.
        var typeChangers = statics.Where(x => TypeChangeOf(x.Effect, x.Source) is not null).ToList();
        // The dependent ones, each once, the first in timestamp order that reaches the object as it is by then: one that
        // a later one makes reach it ("forests are islands" after "islands are swamps"… made a forest) still applies.
        if (dependent.Count > 0)
        {
            var pending = dependent.OrderBy(x => x.Source.Timestamp).ToList();
            for (var at = pending.FindIndex(ReachesByType); at >= 0; at = pending.FindIndex(ReachesByType))
            {
                Change(TypeChangeOf(pending[at].Effect, pending[at].Source));
                typeChangers.Add(pending[at]);
                pending.RemoveAt(at);
            }
            bool ReachesByType((Effect Effect, Selector Objects, GameObject Source) x) => ReachesNow(((ObjectSelector)x.Objects).Filter, x.Source, types, subtypes, supertypes);
        }
        // No longer a creature, it has no creature types either (205.1a): Tom, Bert, and William an artifact, a Hidden Stag an
        // enchantment again, a God without its devotion. A kindred card keeps its own.
        if (!types.Contains("Creature") && !types.Contains("Kindred") && !types.Contains("Tribal") && (card.Types.Contains("Creature") || typeChanges.Any(x => x.Change.Types?.Contains("Creature") == true)))
        {
            subtypes = subtypes.Where(x => IsLandType(x) || TypeChange.OtherSubtypes.Contains(x) || _neverCreatures.Contains(x)).ToImmutableHashSet();
            loseCreatureTypes = true;
        }
        // Nor a planeswalker's types where it is one no longer (a Jace imprisoned in the moon is a land and no Jace).
        if (!types.Contains("Planeswalker") && card.Types.Contains("Planeswalker") && card.Types.Count == 1)
            subtypes = subtypes.Except(card.Subtypes).ToImmutableHashSet();
        // 613.6: what a later layer's static reaches is judged on the types and colors the layers before it left: "creatures you
        // control get +1/+1" pumps an enchantment Opalescence made a creature, Bad Moon what Darkest Hour made black, and
        // "nonartifact creatures get -1/-1" spares a creature made an artifact (The Flesh Is Weak).
        // ("Equipped creature is every creature type" (Runed Stalactite), said as changeling, is such a change too: it makes a goblin of it for Goblin King.)
        var everyCreatureType = withStatics && !card.Keywords.Contains("Changeling")
            && statics.Any(x => x.Effect is Animate { AllCreatureTypes: true } || x.Effect is Pump { Remove: false, Keywords: { } given } && given.Any(k => k.Keyword == "Changeling"));
        if (withStatics && obj.Zone == Zone.Battlefield && (everyCreatureType || !types.SetEquals(card.Types) || !subtypes.SetEquals(card.Subtypes) || !colors.SetEquals(card.Colors)))
        {
            var retyped = obj with { Card = card with { Types = types, Subtypes = subtypes, Supertypes = supertypes, Colors = colors, Keywords = everyCreatureType ? card.Keywords.Add("Changeling") : card.Keywords } };
            // ("Skeletons you control and other zombies you control" (Death Baron): each part so.)
            static bool OfAKind(Selector objects) => objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any } || objects is Union { Members: { Count: > 0 } parts } && parts.All(OfAKind);
            statics.RemoveAll(x => OfAKind(x.Objects) && TypeChangeOf(x.Effect, x.Source) is null
                && !SaidWithATypeChange(x.Effect, x.Objects, x.Source, typeChangers) && !Reaches(x, retyped));
            foreach (var late in StaticEffects(state))
                if (OfAKind(late.Objects) && TypeChangeOf(late.Effect, late.Source) is null
                    && !statics.Contains(late) && !dependent.Contains(late) && Reaches(late, retyped))
                    statics.Add(late);
        }
        if (loseLandAbilities)
        {
            foreach (var printed in card.Abilities)
                abilities.Remove(printed);
            keywords.ExceptWith(card.Keywords);
        }

        // Layer 7a then 7b (613.4a–b): an object's own characteristic-defining "its power is …" first, then what sets base power
        // and toughness, static or lasting, in timestamp order — "becomes a 1/1 frog" cast after Lignify makes a 1/1.
        List<(int Stamp, int Order, Action Apply)> setting = [];
        foreach (var effect in temporary)
            if (effect.BaseStats is { } stats)
                setting.Add((effect.Timestamp, setting.Count, () =>
                {
                    if (stats.Power is Fixed p) power = p.Value;
                    if (stats.Toughness is Fixed t) toughness = t.Value;
                }));
        foreach (var entry in statics)
            if (entry.Effect is SetStats && entry.Source.Id == obj.Id)
                SetBase(entry.Effect, entry.Source);
            else
                setting.Add((entry.Source.Timestamp, setting.Count, () => SetBase(entry.Effect, entry.Source)));
        foreach (var (_, _, apply) in setting.OrderBy(x => x.Stamp).ThenBy(x => x.Order))
            apply();

        void SetBase(Effect effect, GameObject source)
        {
            if (effect is SetStats set)
            {
                // A characteristic-defining ability: its count is judged without statics, so it can't count itself into a loop.
                int? value;
                _judgingCondition++;
                // "Each other non-aura enchantment … has base power and base toughness each equal to its mana value": "its" is the object given them.
                try { value = Quantities.Evaluate(set.Amount, EffectContext.Snapshot(state, source.Controller, source.Id) with { TriggerSubject = obj.Id == source.Id ? null : TargetRef.Of(obj.Id) }); }
                finally { _judgingCondition--; }
                if (value is { } amount)
                {
                    if (set.Which is "Power" or "PowerAndToughness")
                        power = amount;
                    if (set.Which is "Toughness" or "PowerAndToughness")
                        toughness = amount;
                }
                return;
            }
            // "Has the power, toughness, … of the last creature card exiled with it": that card's, as it is where it is.
            if (effect is HasCharacteristicsOf taking && TakenFrom(state, taking, source) is { } takenFrom)
            {
                if (taking.Characteristics.Contains("Power"))
                    power = takenFrom.Power;
                if (taking.Characteristics.Contains("Toughness"))
                    toughness = takenFrom.Toughness;
                return;
            }
            var stats = effect switch
            {
                Pump { BaseStats: { } pumped } => pumped,
                Animate { BaseStats: { } animated } => animated,
                Animate { Power: not null } or Animate { Toughness: not null } => new StatsMod(((Animate)effect).Power, ((Animate)effect).Toughness),
                _ => null,
            };
            if (stats is not null)
            {
                // ("The number of loyalty counters on it": on the object given the stats, Spark Rupture.)
                var snap = EffectContext.Snapshot(state, source.Controller, source.Id) with { TriggerSubject = obj.Id == source.Id ? null : TargetRef.Of(obj.Id) };
                // "Each noncreature artifact … becomes an artifact creature with power and toughness each equal to its mana value":
                // "its" in a static's stats is each object it speaks of, its mana value read from the card (no layer changes it).
                // ("Each noncreature artifact is …, equal to its mana value": "its" bound to the static's own objects, March of the Machines.)
                var own = (effect as Animate)?.Objects is ObjectSelector { Binding: { } named } ? named : null;
                int? Stat(Quantity quantity) => quantity is CharacteristicOf { Of: Reference { Binding: var bound }, Characteristic: "ManaValue" } && (bound is null || bound == own) && obj.Id != source.Id
                    ? obj.ManaValue
                    : Quantities.Evaluate(quantity, snap);
                if (stats.Power is not null && Stat(stats.Power) is { } p) power = p;
                if (stats.Toughness is not null && Stat(stats.Toughness) is { } t) toughness = t;
            }
        }

        // Base power and toughness: as set by the card and by effects that set them, before counters and pumps modify them
        // ("each with power greater than its base power").
        var basePower = power;
        var baseToughness = toughness;

        // Every +X/+Y counter counts, not only +1/+1 and -1/-1: Wall of Roots' -0/-1, a +1/+0 or a +0/+2.
        List<(int Stamp, string Keyword)> counted = [];
        if (!obj.CounterMap.IsEmpty)
        foreach (var (kind, count) in obj.CounterMap)
            if (StatCounter(kind) is var (dp, dt))
            {
                power += dp * count;
                toughness += dt * count;
            }
            // "Put a flying counter on it": a permanent has the keyword of a keyword counter on it, from when it was put
            // (with the other abilities given and taken, below).
            else if (count > 0 && IsKeywordCounter(kind))
                counted.Add((obj.CounterStamps?.GetValueOrDefault(kind) ?? 0, kind.ToLowerInvariant() switch { "firststrike" => "FirstStrike", "doublestrike" => "DoubleStrike", _ => CardDefinition.Normalize(kind) }));

        // "Each creature card in your graveyard has unearth {2}{b}": what permanents give a card where it is.
        if (withStatics && obj.Zone is Zone.Hand or Zone.Graveyard)
            foreach (var keyword in Game.GrantedInZone(state, obj))
            {
                foreach (var named in KeywordAbilities.NamesOf(keyword))
                    keywords.Add(named);
                // ("Each artifact creature card in your graveyard gains unearth {3} until end of turn", Ghost Ark: what gives it for a while holds what it does already.)
                var does = Game.GrantedAbilities(keyword);
                if (does.Count > 0 && state.Temporary.Any(x => x.Target == obj.Id && x.Abilities is { } held && held.Any(a => ReferenceEquals(a, does[0])) && x.ActiveIn(state)))
                    continue;
                abilities.AddRange(does);
            }

        // "Can block an additional creature" is cumulative: two of them let it block three (Brave the Sands' rulings).
        var extraBlocks = 0;
        bool AddsBlocks(string allowance)
        {
            if (!allowance.StartsWith("BlockAdditional", StringComparison.Ordinal))
                return false;
            extraBlocks += int.TryParse(allowance["BlockAdditional".Length..], out var more) ? more : 1;
            return true;
        }

        foreach (var effect in temporary)
        {
            power += effect.Power;
            toughness += effect.Toughness;
            if (changes is not null && (effect.Power, effect.Toughness) != (0, 0))
                changes.Add(new(effect.From, effect.Power, effect.Toughness, true));
            foreach (var restriction in effect.Restrictions ?? [])
                if (!AddsBlocks(restriction))
                    restrictions.Add(restriction);
            rules.AddRange(effect.CombatRules ?? []);
        }

        // Abilities (layer 6): what statics and effects for a while give and take away, in timestamp order — "all
        // creatures lose all abilities" takes what an older effect gave, not what a newer one gives.
        var noIntrinsicMana = false;
        List<(int Stamp, int Order, Effect Static, GameObject Source, TemporaryEffect Temporary, string Counter)> layer6 = [];
        foreach (var (stamp, keyword) in counted)
            layer6.Add((stamp, layer6.Count, null, null, null, keyword));
        foreach (var (effect, _, source) in statics.Concat(plain))
            if (effect is Pump { Keywords.Count: > 0 } or Animate or GrantAbility or GainAbilitiesOf or LoseAllAbilities or SharesKeywords)
                layer6.Add((source.Timestamp, layer6.Count, effect, source, null, null));
        foreach (var effect in temporary)
            if (effect.Keywords.Count > 0 || effect.Abilities is { Count: > 0 } || effect.LosesAbilities || effect.LosesKeywords is { Count: > 0 })
                layer6.Add((effect.Timestamp, layer6.Count, null, null, effect, null));
        foreach (var (_, _, effect, source, held, counter) in layer6.OrderBy(x => x.Stamp).ThenBy(x => x.Order))
        {
            if (counter is not null)
            {
                keywords.Add(counter);
                // "For each instance of exalted": an exalted counter is an instance of a triggered ability, each its own.
                if (counter == "Exalted")
                    for (var i = 0; i < obj.CountersOf("exalted"); i++)
                        abilities.AddRange(Game.GrantedAbilities(new KeywordInstance("Exalted")));
                // A decayed counter: it can't block, and it's sacrificed at end of combat when it attacks.
                if (counter == "Decayed" && !abilities.OfType<KeywordLine>().Any(x => x.Keywords.Any(k => k.Keyword == "Decayed")))
                    abilities.AddRange(KeywordAbilities.Expand([new KeywordLine([new KeywordInstance("Decayed")])], false).Skip(1));
                continue;
            }
            if (held is not null)
            {
                if (held.LosesAbilities)
                    LoseAll(held.KeepsManaAbilities);
                // "Target creature loses flying until end of turn": a keyword the effect takes away.
                foreach (var keyword in held.LosesKeywords ?? [])
                    LoseWithAbilities(CardDefinition.Normalize(keyword));
                foreach (var keyword in held.Keywords)
                    Gain(keywords, CardDefinition.Normalize(keyword));
                foreach (var ability in held.Abilities ?? [])
                {
                    abilities.Add(ability);
                    if (ability is KeywordLine line)
                    {
                        foreach (var named in line.Keywords.SelectMany(KeywordAbilities.NamesOf))
                            Gain(keywords, named);
                        abilities.AddRange(KeywordAbilities.Expand([line], false).Skip(1));
                    }
                }
                if (held.Keywords.Count > 0 || held.Abilities is { Count: > 0 })
                    lost = false;
                continue;
            }
            switch (effect)
            {
                case Pump pump:
                    foreach (var keyword in pump.Keywords)
                    {
                        if (keyword.Keyword == "ProtectionFromAnyColor" && !pump.Remove)
                        {
                            foreach (var opp in state.Battlefield.Where(o => o.Controller != source.Controller && !Filters.HasName(o, source.Card.Name) && o.Id != obj.Id))
                                if (Of(state, opp, withStatics: false) is { IsCreature: true } oppTraits)
                                    foreach (var prot in oppTraits.Keywords.Where(k => k.StartsWith("Protection", StringComparison.OrdinalIgnoreCase)))
                                        keywords.Add(prot);
                            continue;
                        }
                        // "Humans you control have each of the chosen abilities": the keyword abilities chosen for the source (ChooseOption).
                        if (keyword.Keyword == "ChosenKeyword")
                        {
                            if (source?.Chosen("Option") is { } chosenOptions)
                                foreach (var opt in chosenOptions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                {
                                    var chosenKeyword = new KeywordInstance(opt);
                                    foreach (var named in KeywordAbilities.NamesOf(chosenKeyword))
                                        if (pump.Remove)
                                            LoseWithAbilities(named);
                                        else
                                            keywords.Add(named);
                                    if (!pump.Remove && obj.Zone == Zone.Battlefield)
                                        abilities.AddRange(Game.GrantedAbilities(chosenKeyword));
                                }
                            continue;
                        }
                        foreach (var named in KeywordAbilities.NamesOf(keyword).Select(x => ChosenBySource(x, source, obj)))
                            if (pump.Remove)
                                LoseWithAbilities(named);
                            else
                                Gain(keywords, named);
                        // "Has ward {2}", "Equipment you control have equip {0}": a keyword with a cost is an ability of its own,
                        // as it is where a card prints it.
                        if (!pump.Remove && keyword is { Cost: not null, Keyword: "Ward" or "Equip" })
                            abilities.AddRange(KeywordAbilities.Expand([new KeywordLine([keyword])], false).Skip(1));
                        // "Enchanted creature has trample and annihilator 2", "has flanking", "other creatures you control have
                        // exalted": what the keyword does comes with it, as where a card prints it. A permanent's only: a card
                        // elsewhere gets its granted keywords' abilities where it is (Game.GrantedInZone), a spell its affinity as it's cast.
                        else if (!pump.Remove && obj.Zone == Zone.Battlefield)
                            abilities.AddRange(Game.GrantedAbilities(keyword));
                    }
                    if (!pump.Remove)
                        lost = false;
                    break;
                // "As long as a creature card with flying is in a graveyard, this creature has flying. The same is true for …": the
                // keywords those cards print (read as printed, so this doesn't come back through the statics).
                case SharesKeywords shares:
                    foreach (var id in Resolver.Objects(shares.From, EffectContext.Snapshot(state, source.Controller, source.Id)))
                        if (id != obj.Id && state.Object(id) is { } from)
                            foreach (var named in from.Card.Keywords.Where(k => shares.Keywords.Any(wanted => k == wanted
                                || wanted == "Hexproof" && k.StartsWith(KeywordAbilities.HexproofFrom, StringComparison.Ordinal)
                                || wanted == "Landwalk" && k.EndsWith("walk", StringComparison.Ordinal) || wanted == "Protection" && k.StartsWith("ProtectionFrom", StringComparison.Ordinal))))
                            {
                                keywords.Add(named);
                                lost = false;
                            }
                    break;
                case Animate animate:
                    foreach (var keyword in animate.Keywords ?? [])
                    {
                        foreach (var named in KeywordAbilities.NamesOf(keyword))
                            Gain(keywords, named);
                        // "Is a vehicle artifact with crew 5", "a 7/7 giant creature with ward {3}": what the keyword does comes with it.
                        if (keyword is { Keyword: "Crew", Amount: not null } or { Keyword: "Ward" or "Equip", Cost: not null })
                            abilities.AddRange(KeywordAbilities.Expand([new KeywordLine([keyword])], false).Skip(1));
                        else if (obj.Zone == Zone.Battlefield)
                            abilities.AddRange(Game.GrantedAbilities(keyword));
                    }
                    if (animate.Keywords is { Count: > 0 })
                        lost = false;
                    // "Is every creature type": what changeling says.
                    if (animate.AllCreatureTypes)
                        keywords.Add("Changeling");
                    break;
                case GrantAbility grant:
                    abilities.Add(CardDefinition.FromGranter(CardDefinition.AsGranted(grant.Ability), source.Id, source.AttachedTo == obj.Id));
                    // "… has '{t}: … activate only as a sorcery.'": the limit follows the ability it limits, as on a card.
                    if (grant.Limits is not null)
                        abilities.Add(grant.Limits);
                    if (grant.Ability is KeywordLine line)
                    {
                        foreach (var named in line.Keywords.SelectMany(KeywordAbilities.NamesOf))
                            Gain(keywords, named);
                        abilities.AddRange(KeywordAbilities.Expand([line], false).Skip(1));
                    }
                    foreach (var named in (grant.Alongside ?? []).SelectMany(KeywordAbilities.NamesOf))
                        Gain(keywords, named);
                    lost = false;
                    break;
                case GainAbilitiesOf gained:
                    abilities.AddRange(GainedAbilities(state, gained, EffectContext.Snapshot(state, source.Controller, source.Id)));
                    break;
                case LoseAllAbilities lose:
                    LoseAll(lose.Except == ManaAbilities);
                    break;
            }
        }

        // "Attacking creatures lose flanking": the keyword, and the abilities it stands for that the permanent has so far
        // (printed, or given by an older effect); one given later is had again.
        void LoseWithAbilities(string named)
        {
            Lose(keywords, named);
            abilities.RemoveAll(x => KeywordAbilities.StandsFor(x) == named);
        }

        // "Loses all abilities": every one, and the mana ability its land types give it (305.6) with them; "… except mana
        // abilities": its mana abilities stay, each with the rules that follow it ("spend this mana only to …").
        void LoseAll(bool exceptMana)
        {
            keywords.Clear();
            if (!exceptMana)
            {
                lost = true;
                noIntrinsicMana = true;
                abilities.Clear();
                return;
            }
            var kept = new List<Ability>();
            var keeping = false;
            foreach (var ability in abilities)
            {
                if (ability is ActivatedAbility made)
                    keeping = Game.IsManaAbility(made);
                else if (ability is not (ActivationLimits or StaticAbility { Effect: ManaRestriction }))
                    keeping = false;
                if (keeping)
                    kept.Add(ability);
            }
            abilities.Clear();
            abilities.AddRange(kept);
        }

        // Decayed however it was come by (a decayed counter): it can't block.
        if (keywords.Contains("Decayed"))
            restrictions.Add("Block");
        // Unleash given by another ("other dogs you control have unleash"): it can't block as long as it has a +1/+1 counter on it.
        if (keywords.Contains("Unleash") && obj.CountersOf("+1/+1") > 0)
            restrictions.Add("Block");
        foreach (var (effect, _, source) in statics)
            switch (effect)
            {
                case Pump pump:
                {
                    var factor = pump.Remove ? -1 : 1;
                    // "Gets +1/+1 for each other creature you control": counted as the source sees it, without statics
                    // (as a characteristic-defining count is), so a count can't feed on itself.
                    if (pump.PerEach is not null)
                    {
                        _judgingCondition++;
                        // "Its" in the count is the pumped object ("enchanted creature gets -x/-x, where x is the number of creature cards in its controller's graveyard").
                        try { factor *= Quantities.Evaluate(pump.PerEach, EffectContext.Snapshot(state, source.Controller, source.Id) with { TriggerSubject = TargetRef.Of(obj.Id), OtherThan = Quantities.OtherThan(pump, obj.Id) }) ?? 0; }
                        finally { _judgingCondition--; }
                    }
                    // "Gets +x/+y, where x is half the number of forests you control": an amount that is counted, judged as a count is.
                    int Amount(Quantity amount)
                    {
                        if (amount is null or Fixed)
                            return (amount as Fixed)?.Value ?? 0;
                        _judgingCondition++;
                        try { return Quantities.Evaluate(amount, EffectContext.Snapshot(state, source.Controller, source.Id) with { TriggerSubject = obj.Id == source.Id ? null : TargetRef.Of(obj.Id) }) ?? 0; }
                        finally { _judgingCondition--; }
                    }
                    var (more, tougher) = (factor * Amount(pump.Power), factor * Amount(pump.Toughness));
                    power += more;
                    toughness += tougher;
                    if (changes is not null && (more, tougher) != (0, 0))
                        changes.Add(new(source.Id, more, tougher, false));
                    break;
                }
                case CombatRestriction { By: null, If: null, Modifiers: null or { Count: 0 }, Recipient: null } restriction:
                    foreach (var cant in restriction.Cant)
                        restrictions.Add(cant);
                    break;
                case CombatRestriction restriction:
                    foreach (var cant in restriction.Cant)
                        rules.Add(new CombatRule(cant, restriction.By, restriction.If, restriction.Modifiers, restriction.Recipient, source.Id, source.Controller));
                    break;
                case CantBeRegenerated:
                    restrictions.Add("BeRegenerated");
                    break;
                // "Creatures your opponents control with hexproof can be the targets of spells and abilities you control as
                // though they didn't have hexproof": for the source's controller.
                case CanAsThough { Action: TargetedAction, By: null or PlayerSelector { Kind: PlayerKind.You } } targeted when AsThough(targeted) is { } despite:
                    restrictions.Add(TargetableBy(despite, source.Controller));
                    break;
                case CanAsThough { Action: not TargetedAction } asThough when AsThough(asThough) is { } allowance:
                    restrictions.Add(allowance);
                    break;
                // "Can block Dragons as though it had reach": a rule naming the attackers it may block despite flying.
                case CanAsThough { Action: "Block", Keyword: "Reach" } reach:
                    rules.Add(new CombatRule(BlockAsThoughReach, reach.Blocked, null, null, null, source.Id, source.Controller));
                    break;
                case CanBlock { Only: { } only, Count: null }:
                    rules.Add(new CombatRule("BlockOnly", only, null, null, null, source.Id, source.Controller));
                    break;
                // "Can block an additional creature each combat", "can block any number of creatures".
                case CanBlock { Count: { } howMany }:
                    if (BlockAllowance(howMany) is var allowed && !AddsBlocks(allowed))
                        restrictions.Add(allowed);
                    break;
                // "Can block an additional creature each combat for each equipment attached to this creature."
                case ForEachOf { Effect: CanBlock { Count: "AnAdditionalCreature" }, Count: var perEach }:
                    int extra;
                    _judgingCondition++;
                    try { extra = Quantities.Evaluate(perEach, EffectContext.Snapshot(state, source.Controller, source.Id) with { TriggerSubject = obj.Id == source.Id ? null : TargetRef.Of(obj.Id) }) ?? 0; }
                    finally { _judgingCondition--; }
                    extraBlocks += Math.Max(0, extra);
                    break;
                case CantBeActivated cantActivate:
                    // "Its activated abilities with {t} in their costs can't be activated": only those.
                    restrictions.Add(cantActivate.TapCostOnly ? "ActivateTapCost" : cantActivate.ExceptMana ? "ActivateNonMana" : "Activate");
                    break;
                case MustCombat must:
                    foreach (var action in must.Actions)
                        restrictions.Add("Must" + action);
                    break;
                // "Can't be the target of aura spells", "of blue or black spells": only of those, which is judged as a
                // target is chosen (Resolver.WardedFrom), not a bar on all targeting.
                case CantBeTargeted { ByQualifiers: { Count: > 0 } }:
                    break;
                case CantBeTargeted cantBe when TargetingBar(cantBe, source.Controller, obj) is { } bar:
                    restrictions.Add(bar);
                    break;
                case AssignsDamageByToughness:
                    restrictions.Add("AssignsDamageByToughness");
                    break;
                case StationsByToughness:
                    restrictions.Add("StationsByToughness");
                    break;
                case AssignsDamageAsThoughPowerPositive:
                    restrictions.Add("AssignsDamageAsThoughPowerPositive");
                    break;
                case HealedByNewDamage:
                    restrictions.Add("HealedByNewDamage");
                    break;
                case KeepsOneLoyalty:
                    restrictions.Add("KeepsOneLoyalty");
                    break;
                case AssignsDamageAsThoughUnblocked:
                    restrictions.Add("AssignsDamageAsThoughUnblocked");
                    break;
                case AssignsDamageToADefendingCreature:
                    restrictions.Add("AssignsDamageToADefendingCreature");
                    break;
                case DividesCombatDamageAmongDefenders:
                    restrictions.Add("DividesCombatDamageAmongDefenders");
                    break;
            }

        if (extraBlocks > 0)
            restrictions.Add(extraBlocks > 1 ? $"BlockAdditional{extraBlocks}" : "BlockAdditional");
        if (loseCreatureTypes)
            keywords.Remove("Changeling");
        if (takesEveryCreatureType)
            keywords.Add("Changeling");
        // "Can't have or gain flying": gone, whatever gave it.
        foreach (var (effect, _, _) in statics)
            if (effect is CantHaveKeywords cant)
                foreach (var keyword in cant.Keywords)
                    keywords.Remove(CardDefinition.Normalize(keyword));
        foreach (var held in temporary)
            foreach (var keyword in held.CantHaveKeywords)
                keywords.Remove(keyword);
        // A leveler's or class's replacement under a level it hasn't reached isn't one it has.
        abilities.RemoveAll(x => !Levels.HasAtLevel(x, state, obj));
        // Layer 7d: switched last of all (613.4d), so that what's added to its power later raises its toughness; switched twice, it is as it was.
        if (temporary.Count(x => x.Switches) % 2 == 1)
        {
            changes?.Add(new(temporary.Last(x => x.Switches).From, toughness - power, power - toughness, true));
            (power, toughness) = (toughness, power);
        }
        if (bySize.Count > 0)
        {
            // Evaluated with the permanent's computed types and colors so animated enchantments (Starfield of Nyx),
            // animated lands, and crewed vehicles are still seen as creatures by Ensnaring Bridge and its kin.
            var computed = new Characteristics(power, toughness, keywords.ToImmutable(), types, subtypes, colors, lost, restrictions.ToImmutable(), abilities.ToImmutable(), rules.ToImmutable(), supertypes, BasePower: basePower, BaseToughness: baseToughness, NoIntrinsicMana: noIntrinsicMana);
            foreach (var (effect, objects, source) in bySize)
            {
                var bounds = SizeBounds(objects);
                var rest = (ObjectSelector)objects with { Filter = ((ObjectSelector)objects).Filter with { With = ((ObjectSelector)objects).Filter.With.Where(x => !bounds.Contains(x)).ToList() } };
                if (!Applies(state, rest, source, obj, computed))
                    continue;
                _judgingCondition++;
                try
                {
                    if (!bounds.All(b => Quantities.Evaluate(b.Value, EffectContext.Snapshot(state, source.Controller, source.Id)) is { } bound
                            && b.Characteristics.Any(c => Filters.Compare(c == "Power" ? power : toughness, b.Comparison, bound))))
                        continue;
                }
                finally { _judgingCondition--; }
                var restriction = (CombatRestriction)effect;
                foreach (var cant in restriction.Cant)
                    if (restriction is { By: null, If: null, Modifiers: null or { Count: 0 }, Recipient: null })
                        restrictions.Add(cant);
                    else
                        rules.Add(new CombatRule(cant, restriction.By, restriction.If, restriction.Modifiers, restriction.Recipient, source.Id, source.Controller));
            }
        }
        return new Characteristics(power, toughness, keywords.ToImmutable(), types, subtypes, colors, lost, restrictions.ToImmutable(), abilities.ToImmutable(), rules.ToImmutable(), supertypes, BasePower: basePower, BaseToughness: baseToughness, NoIntrinsicMana: noIntrinsicMana);
    }

    /// <summary>What "all lands lose all abilities except mana abilities" keeps.</summary>
    public const string ManaAbilities = "ManaAbilities";

    /// <summary>
    /// Whether a static's selector reaches objects by the types they have in a way <see cref="ReachesNow"/> judges as the
    /// type changes go: "basic lands of the first chosen type".
    /// </summary>
    static bool ReadsTypes(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Other: false, Filter: { Controller: null, Zone: null, With: [OfChosen { Characteristic: Choices.OfTheFirstChosenType, Negated: false }] } filter }
        && (filter.Kinds ?? []).All(x => x.Vocabulary is "CardType" or "LandType")
        && (filter.Qualifiers ?? []).All(x => x.Vocabulary is "Supertype" or "CardType" or "LandType");

    /// <summary>Whether an object with these types, subtypes and supertypes is one a <see cref="ReadsTypes"/> filter speaks of.</summary>
    static bool ReachesNow(ObjectFilter filter, GameObject source, ImmutableHashSet<string> types, ImmutableHashSet<string> subtypes, ImmutableHashSet<string> supertypes)
    {
        bool Has(string value, string vocabulary) => vocabulary switch
        {
            "Supertype" => supertypes.Contains(value),
            "CardType" => types.Contains(value),
            _ => subtypes.Contains(value),
        };
        return (filter.Kinds ?? []).All(x => Has(x.Value, x.Vocabulary)) && (filter.Qualifiers ?? []).All(x => Has(x.Quality, x.Vocabulary) != x.Negated)
            && source.Chosen(Choices.FirstLandType) is { } first && subtypes.Contains(first);
    }

    /// <summary>
    /// The characteristics of the object a <see cref="HasCharacteristicsOf"/> takes from, as it is where it is (statics left
    /// out, as a count's are, so nothing loops); with Latest, of those its selector names the one exiled with its source
    /// last. Null when there is none.
    /// </summary>
    static Characteristics TakenFrom(GameState state, HasCharacteristicsOf having, GameObject source)
    {
        if (_judgingCondition > 2)
            return null;
        _judgingCondition++;
        try
        {
            var from = Resolver.Objects(having.From, EffectContext.Snapshot(state, source.Controller, source.Id));
            if (from.Count == 0)
                return null;
            var chosen = from[0];
            if (having.Latest)
            {
                // "The last creature card exiled with it": the links are kept in the order the cards were exiled.
                var latest = ExileLinks.Of(state, source.Id).LastOrDefault(x => from.Contains(x.Card) && state.Object(x.Card)?.ZoneChangeCount == x.CardZoneChanges);
                chosen = latest is null ? from[^1] : latest.Card;
            }
            return state.Object(chosen) is { } model ? Of(state, model) : null;
        }
        finally { _judgingCondition--; }
    }

    /// <summary>
    /// A permanent with the name, mana cost and the rest of the card that a static ability has it be ("enchanted creature is a copy of the
    /// chosen creature", Volrath's Shapeshifter), for what reads its card; its characteristics have been through that already.
    /// </summary>
    public static GameObject AsCopied(GameState state, GameObject obj)
    {
        if (_copying || obj is not { Zone: Zone.Battlefield, FaceDown: false } || !state.Battlefield.Any(x => x.Card.Abilities.Any(a => a is StaticAbility { Effect: BecomeCopy { Verb: "Becomes", Duration: null } })))
            return obj;
        _copying = true;
        try
        {
            foreach (var (effect, objects, source) in StaticEffects(state))
                if (effect is BecomeCopy { Verb: "Becomes", Duration: null } copy && Applies(state, objects, source, obj) && CopyModelOf(state, copy, source) is { } model)
                    obj = obj with { Card = Game.WithExceptions(model.Card, obj, copy.Exceptions).Copy };
            return obj;
        }
        finally { _copying = false; }
    }

    [ThreadStatic]
    static bool _copying;

    /// <summary>Whether a static ability of it makes something a copy of the creature chosen for it ("enchanted creature is a copy of the chosen creature").</summary>
    internal static bool CopiesTheChosen(GameObject source) => source?.Card.Abilities.Any(a => a is StaticAbility { Effect: BecomeCopy { Verb: "Becomes", Duration: null, Of: ObjectSelector { Quantifier: Quantifier.Those, Filter: { Kinds: [{ Value: not "Card" }], Qualifiers: { } q } } } } && q.Any(x => x is { Quality: "Chosen", Vocabulary: "Provenance" })) == true;

    /// <summary>A permanent's copiable values (707.2): its card, or what it is a copy of; a face-down one is a 2/2 without a name.</summary>
    internal static CardDefinition Copiable(GameState state, GameObject obj) => obj.FaceDown ? FaceDownAs(obj) : AsCopied(state, obj).Card;

    /// <summary>The object a static <see cref="BecomeCopy"/> copies ("the chosen creature" on Metamorphic Alteration).</summary>
    static GameObject CopyModelOf(GameState state, BecomeCopy copy, GameObject source)
    {
        if (copy.Of is ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } q } && q.Any(x => x is { Quality: "Chosen", Vocabulary: "Provenance" }))
        {
            if (source.Chosen("ChosenObject") is not { Length: > 0 } noted || !int.TryParse(noted.Split(',')[0], out var raw))
                return null;
            var id = new ObjectId(raw);
            // "The last chosen card": the card where it lies, not the permanent it was.
            if (copy.Of is ObjectSelector { Filter.Kinds: [{ Value: "Card" }] })
                return state.Object(id);
            if (source.Model is { } locked)
                return (state.Object(id) ?? state.LastKnownOf(id) ?? source) with { Card = locked };
            return (state.Object(id) is { Zone: Zone.Battlefield } live ? live : state.LastKnownOf(id)) ?? state.Object(id);
        }
        if (copy.Of is ObjectSelector && _judgingCondition <= 2)
        {
            _judgingCondition++;
            try
            {
                var found = Resolver.Objects(copy.Of, EffectContext.Snapshot(state, source.Controller, source.Id));
                return found.Count > 0 ? state.Object(found[0]) : null;
            }
            finally { _judgingCondition--; }
        }
        return null;
    }

    /// <summary>The abilities an object has now: printed, granted for a while, and granted by statics on the battlefield.</summary>
    public static ImmutableList<Ability> AbilitiesOf(GameState state, GameObject obj) => Of(state, obj).Abilities;

    /// <summary>The abilities of permanents and emblems that say what may not be played, or as though it had flash, in the permanents' order: few have one, and it is asked of every card at every priority.</summary>
    internal static IReadOnlyList<(GameObject Source, StaticAbility Ability)> Restricting(GameState state)
    {
        // (Kept as characteristics are: not what is answered inside a condition.)
        var kept = _judgingCondition == 0 && Filters.Comparing == 0 && !WhereItReallyIs;
        if (kept && state.Answers.Restricting is { } known)
            return known;
        var found = state.Battlefield.Concat(state.Emblems).Where(x => Of(state, x).Facts.Restricts).SelectMany(source => AbilitiesOf(state, source).OfType<StaticAbility>()
            .Where(x => x.Effect is CastAsThoughFlash { Extra: null } or Optional { Effect: CastAsThoughFlash { Extra: null } } or CantPlay).Select(x => (source, x))).ToArray();
        if (kept)
            state.Answers.Restricting = found;
        return found;
    }

    /// <summary>The type, subtype and color change a static effect makes, read for <paramref name="source"/> (whose choices "the chosen type" means); null for none.</summary>
    public static TypeChange TypeChangeOf(Effect effect, GameObject source) =>
        effect switch
        {
            BecomesAspect { Negated: true } aspect => TypeChange.Removal(aspect.Aspects),
            BecomesAspect aspect => TypeChange.OfAspects(aspect.Aspects, aspect.InAddition, source)?.With(aspect.OnlyTheseColors),
            Animate animate => TypeChange.OfAnimate(animate),
            _ => null,
        };

    /// <summary>
    /// Whether one ability says the effect and a change of types that reached the object: then all of it goes on applying to
    /// what it began with (613.6, "each noncreature artifact loses all abilities and becomes an artifact creature"), also where
    /// it is kept as several abilities of one line (Bludgeon Brawl). Where the ability can't be told, it's taken to be so.
    /// </summary>
    static bool SaidWithATypeChange(Effect effect, Selector objects, GameObject source, List<(Effect Effect, Selector Objects, GameObject Source)> typeChangers)
    {
        var changes = typeChangers.Where(x => x.Source.Id == source.Id).ToList();
        if (changes.Count == 0)
            return false;
        var abilities = Game.PrintedAbilities(source).OfType<StaticAbility>().ToList();
        StaticAbility Says(Effect said) => abilities.FirstOrDefault(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).Any(n => ReferenceEquals(n, said)));
        return Says(effect) is not { } own || changes.Any(x => Says(x.Effect) is not { } other || ReferenceEquals(own, other)
            || SaidIn.TryGetValue(objects, out var line) && SaidIn.TryGetValue(x.Objects, out var its) && ReferenceEquals(line, its));
    }

    /// <summary>The printed line an object selector stands in, where a line is kept as several static abilities.</summary>
    internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Selector, object> SaidIn = new();

    /// <summary>Set while it is judged which objects a plain static speaks of, where nothing of any static is read.</summary>
    [ThreadStatic] static bool _readingPlain;

    /// <summary>
    /// The statics that state no condition and only say what something is — a type, a supertype, a color, or a keyword
    /// with nothing counted: the ones still read inside a condition or a count (<see cref="Compute"/>). One that makes something a
    /// creature or a land (Ashaya, Soul of the Wild; Living Lands) is read for its types, not for the power and toughness it gives.
    /// </summary>
    static IReadOnlyList<(Effect Effect, Selector Objects, GameObject Source)> PlainStatics(GameState state)
    {
        if (state.Answers.PlainStatics is { } known)
            return known;
        List<(Effect Effect, Selector Objects, GameObject Source)> found = [];
        List<(Effect Effect, Selector Objects, GameObject Source)> losses = [];
        foreach (var source in state.Battlefield)
        {
            if (source.FaceDown || !CardFacts.Of(source.Card).States && !Game.IsRoom(source))
                continue;
            foreach (var ability in Game.PrintedAbilities(source).OfType<StaticAbility>())
                if (ability.While is null)
                    foreach (var effect in Continuous(ability.Effect))
                        if (effect is BecomesAspect { Duration: null } or Animate { Duration: null } or Pump { Duration: null, Remove: false, PerEach: null, Keywords.Count: > 0 } or LoseAllAbilities && ObjectsOf(effect) is { } objects)
                            (effect is LoseAllAbilities ? losses : found).Add((effect, objects, source));
        }
        // What a source that lost its abilities says no more (see LostWith), judged where nothing of any static is read.
        if (found.Count > 0 && (losses.Count > 0 || state.Temporary.Any(x => x.LosesAbilities)))
        {
            var reading = _readingPlain;
            _readingPlain = true;
            try { found = found.Where(x => !LostWith(state, x.Source, x.Effect, losses)).ToList(); }
            finally { _readingPlain = reading; }
        }
        // And what a land given a land type no longer says (Urborg under Blood Moon).
        if (found.Count > 0)
        {
            var reading = _readingPlain;
            _readingPlain = true;
            try
            {
                if (Retyped(state, found) is { Count: > 0 } retyped)
                    found = found.Where(x => !LostToLandType(state, x.Source, x.Effect, retyped)).ToList();
            }
            finally { _readingPlain = reading; }
        }
        var plain = found.ToArray();
        state.Answers.PlainStatics = plain;
        return plain;
    }

    /// <summary>
    /// The continuous effects of static abilities on the battlefield whose condition (if any) holds now: each effect with
    /// what it applies to and its source. Worked out once per state (a condition is always judged without statics, so the
    /// answer depends on the state alone): every object's characteristics read them.
    /// </summary>
    public static IReadOnlyList<(Effect Effect, Selector Objects, GameObject Source)> StaticEffects(GameState state)
    {
        if (state.Answers.Statics is { } known)
            return known;
        var found = FindStaticEffects(state).ToArray();
        // "Artifacts you control have 'equipped creature gets +1/+0'", "enchanted equipment has 'equipped creature has flying'".
        if (found.Any(x => x.Effect is GrantAbility { Ability: StaticAbility or EffectLine }))
            found = [.. found, .. GrantedToWearers(state, found)];
        // What a source that lost its abilities says no more.
        if (found.Any(x => x.Effect is LoseAllAbilities) || state.Temporary.Any(x => x.LosesAbilities))
        {
            var losses = found.Where(x => x.Effect is LoseAllAbilities).ToList();
            found = found.Where(x => !LostWith(state, x.Source, x.Effect, losses)).ToArray();
        }
        if (Retyped(state, found) is { Count: > 0 } retyped)
            found = found.Where(x => !LostToLandType(state, x.Source, x.Effect, retyped)).ToArray();
        // (The counter gives it, not an ability of the equipment, which may have lost them all.)
        if (state.Battlefield.Any(Honed))
            found = [.. found, .. state.Battlefield.Where(Honed).Select(x => ((Effect)new Pump(_wearer, new Fixed(x.CountersOf("hone")), new Fixed(0)), (Selector)_wearer, x))];
        state.Answers.Statics = found;
        return found;
    }

    static readonly ObjectSelector _wearer = new(Quantifier.Attached, null);

    /// <summary>An attached equipment with hone counters: each gives the equipped creature +1/+0 (Dwalin, Weaponmaster).</summary>
    static bool Honed(GameObject x) => x.AttachedTo is not null && x.CountersOf("hone") > 0 && x.Card.Subtypes.Contains("Equipment");

    /// <summary>
    /// The lands another effect gives a land type ("nonbasic lands are mountains", "enchanted land is an island", "each land
    /// of the first chosen type becomes the second chosen type until end of turn"): such a land loses the abilities of its
    /// rules text (305.7), and what its statics say with them. The effect that gives the type applies first, whatever the
    /// timestamps, as the land's own effect depends on it (613.8): under Blood Moon, Urborg makes no land a swamp.
    /// </summary>
    static HashSet<ObjectId> Retyped(GameState state, IReadOnlyList<(Effect Effect, Selector Objects, GameObject Source)> found)
    {
        // (Or that makes a land of anything: "enchanted permanent is a colorless forest land", on a Glorious Anthem.)
        static bool MakesLand((Effect Effect, Selector Objects, GameObject Source) x) => TypeChangeOf(x.Effect, x.Source).Types?.Contains("Land") == true;
        static bool SetsLandType(TypeChange change) => change is { InAddition: false, Subtypes: { Count: > 0 } subtypes } && subtypes.All(IsLandType);
        var setters = found.Where(x => SetsLandType(TypeChangeOf(x.Effect, x.Source))).ToList();
        var lasting = state.Temporary.Where(x => SetsLandType(x.TypeChange) && x.ActiveIn(state)).Select(x => x.Target).ToHashSet();
        HashSet<ObjectId> retyped = [];
        if (setters.Count == 0 && lasting.Count == 0)
            return retyped;
        foreach (var land in state.Battlefield)
            if (!land.FaceDown && land.Card.Abilities.Any(x => x is StaticAbility)
                && (land.Card.IsLand && lasting.Contains(land.Id) || setters.Any(x => x.Source.Id != land.Id && (land.Card.IsLand || MakesLand(x)) && Applies(state, x.Objects, x.Source, land))))
                retyped.Add(land.Id);
        return retyped;
    }

    /// <summary>Whether a static of <paramref name="source"/> is one of its rules text, which it no longer has as a land given a land type (<see cref="Retyped"/>).</summary>
    static bool LostToLandType(GameState state, GameObject source, Effect effect, HashSet<ObjectId> retyped) =>
        source.Zone == Zone.Battlefield && retyped.Contains(source.Id)
        && !state.Temporary.Where(x => x.Target == source.Id && x.ActiveIn(state)).SelectMany(x => x.Abilities ?? []).OfType<StaticAbility>()
            .SelectMany(x => Flatten(x.Effect)).Any(granted => ReferenceEquals(granted, effect));

    /// <summary>
    /// Whether a static effect of <paramref name="source"/> is gone because the source lost its abilities, to an effect
    /// for a while ("target creature loses all abilities until end of turn") or to a static among <paramref name="losses"/>
    /// ("all lands lose all abilities except mana abilities": a static isn't a mana ability). A change of types or colors
    /// still applies, in layer 4 or 5 before abilities are lost in layer 6 (613.6: "each land is a swamp" stays), and so
    /// does a loss of abilities itself. So does an effect that takes another card's creature types (Duplicant's): it began
    /// to apply in layer 4, so its power and toughness still apply in layer 7b (613.6), as an animation's do.
    /// </summary>
    static bool LostWith(GameState state, GameObject source, Effect effect, IReadOnlyList<(Effect Effect, Selector Objects, GameObject Source)> losses) =>
        effect is not (LoseAllAbilities or BecomesAspect or Animate or ManaRestriction)
        && !(effect is HasCharacteristicsOf { Characteristics: var taken } && taken.Contains("CreatureTypes"))
        && (state.Temporary.Any(x => x.Target == source.Id && x.LosesAbilities && x.ActiveIn(state)) || losses.Any(x => Applies(state, x.Objects, x.Source, source)))
        && !GrantedAfterLoss(state, source, effect);

    /// <summary>"It gains equip {3} and 'equipped creature gets +3/+3' and loses all other abilities": a static granted by an effect later
    /// than the object's latest loss of all abilities (timestamp order, 613.7) stays.</summary>
    static bool GrantedAfterLoss(GameState state, GameObject source, Effect effect)
    {
        var temporary = state.Temporary;
        var lostAt = -1;
        for (var i = 0; i < temporary.Count; i++)
            if (temporary[i].Target == source.Id && temporary[i].LosesAbilities && temporary[i].ActiveIn(state))
                lostAt = i;
        if (lostAt < 0)
            return false;
        for (var i = lostAt + 1; i < temporary.Count; i++)
            if (temporary[i].Target == source.Id && temporary[i].ActiveIn(state)
                && (temporary[i].Abilities ?? []).OfType<StaticAbility>().SelectMany(x => Flatten(x.Effect)).Any(granted => ReferenceEquals(granted, effect)))
                return true;
        return false;
    }

    /// <summary>
    /// What a static gives another permanent to say of what it is attached to, or of itself ("all sliver creatures have 'this
    /// creature gets +1/+1 as long as you control a swamp'"), with that permanent as the source: one level
    /// deep, and matched without statics, as every static's reach is, so that this never comes back to itself.
    /// </summary>
    static IEnumerable<(Effect Effect, Selector Objects, GameObject Source)> GrantedToWearers(GameState state, IReadOnlyList<(Effect Effect, Selector Objects, GameObject Source)> found)
    {
        foreach (var (effect, objects, source) in found)
        {
            if (effect is not GrantAbility { Ability: StaticAbility or EffectLine } grant || CardDefinition.AsGranted(grant.Ability) is not StaticAbility given)
                continue;
            var stated = Continuous(given.Effect).Select(said => (Effect: said, Objects: ObjectsOf(said)))
                .Where(said => said.Objects is Self or ObjectSelector { Quantifier: Quantifier.Attached }).ToList();
            if (stated.Count == 0)
                continue;
            foreach (var holder in state.Battlefield)
                if ((holder.AttachedTo is not null || stated.Any(x => x.Objects is Self)) && Applies(state, objects, source, holder) && Holds(state, given.While, holder))
                    foreach (var (said, about) in stated)
                        if (about is Self || holder.AttachedTo is not null)
                            yield return (said, about, holder);
        }
    }

    /// <summary>Whether the condition of a static given to <paramref name="holder"/> holds, judged without statics.</summary>
    internal static bool Holds(GameState state, Condition condition, GameObject holder)
    {
        if (condition is null)
            return true;
        _judgingCondition++;
        try { return Conditions.Evaluate(condition, Judging(state, holder, condition)) == true; }
        finally { _judgingCondition--; }
    }

    /// <summary>The rules held for a time (<see cref="IsHeldRule"/>), each with what made it, controlled by who made it.</summary>
    static IEnumerable<(Effect Effect, GameObject Maker)> HeldRules(GameState state) =>
        from held in state.Temporary
        where IsHeldRule(held) && held.ActiveIn(state)
        let maker = state.Object(held.Target) ?? state.LastKnownOf(held.Target)
        where maker is not null
        select (((StaticAbility)held.Abilities[0]).Effect, maker with { Controller = held.WhileController.Value });

    /// <summary>Whether <paramref name="held"/> is a rule about whatever fits it, made for a time by a spell or ability (Interpreter.IsRuleAboutAny).</summary>
    static bool IsHeldRule(TemporaryEffect held) =>
        held is { Standing: true, WhileController: not null, Abilities: [StaticAbility { Effect: CombatRestriction or MustCombat or CantBeTargeted or MayPlayFrom or CanAsThough }] or [StaticAbility { Effect: MayPlayFrom }, RiddenAbility] };

    /// <summary>Whether a permanent states nothing: its card has no static ability, and it was given none.</summary>
    static bool StatesNothing(GameState state, GameObject source)
    {
        if (CardFacts.Of(source.Card).States || Game.IsRoom(source) || Game.RingLevel(state, source) > 0)
            return false;
        foreach (var held in state.Temporary)
            if (held.Target == source.Id)
                return false;
        return true;
    }

    /// <summary>What a static states with what each is about (<see cref="Continuous"/>), the same at any time; null where the time says (<see cref="During"/>).</summary>
    static (Effect Effect, Selector Objects)[] StatedAlways(Effect effect) => _statedAlways.GetValue(effect, x => new(OfAPhase(x) ? null :
        Continuous(x).Select(said => (Effect: said, Objects: ObjectsOf(said))).Where(said => said.Objects is not null).ToArray())).Value;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Effect, System.Runtime.CompilerServices.StrongBox<(Effect, Selector)[]>> _statedAlways = new();

    static bool OfAPhase(Effect effect) =>
        effect is Sequence sequence ? sequence.Steps.Any(OfAPhase) : effect.GetType().GetProperty("Duration")?.GetValue(effect) is DuringPhase;

    static IEnumerable<(Effect Effect, Selector Objects, GameObject Source)> FindStaticEffects(GameState state)
    {
        foreach (var source in state.Battlefield.Concat(state.Emblems))
        {
            if (source.FaceDown || StatesNothing(state, source))
                continue;
            // Printed and temporarily granted statics, and a Ring-bearer's from the Ring; statics granted by other statics would recurse, so only those.
            var abilities = Game.PrintedAbilities(source).Concat(state.Temporary.Where(x => x.Target == source.Id && !IsHeldRule(x) && x.ActiveIn(state)).SelectMany(x => x.Abilities ?? []))
                .Concat(Game.RingLevel(state, source) is > 0 and var ringLevel ? Game.RingAbilities(ringLevel) : []).ToList();
            for (var i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] is not StaticAbility ability)
                    continue;
                var stated = ability.Effect;
                if (ability.While is { } condition)
                {
                    bool? holds;
                    _judgingCondition++;
                    try { holds = Conditions.Evaluate(condition, Judging(state, source, condition)); }
                    finally { _judgingCondition--; }
                    // "Enchanted creature gets +3/+3 as long as it's a zombie. Otherwise, it gets -3/-3": the line after, when it isn't,
                    // its "it" being what the static is about.
                    if (holds == false && i + 1 < abilities.Count && abilities[i + 1] is EffectLine { Effect: Otherwise { Effect: { } instead } })
                        stated = Aimed(instead, ObjectsOf(ability.Effect));
                    else if (holds != true)
                        continue;
                }
                // "Equipped creature has deathtouch during your turn. Otherwise, it has reach" (Hunter's Blowgun).
                else if (stated is Pump { Duration: DuringPhase } && i + 1 < abilities.Count && abilities[i + 1] is EffectLine { Effect: Otherwise { Effect: { } else_ } }
                    && During(stated, state, source) is null)
                    stated = Aimed(else_, ObjectsOf(ability.Effect));
                if (StatedAlways(stated) is { } always)
                    foreach (var (effect, objects) in always)
                        yield return (effect, objects, source);
                else
                    foreach (var effect in Continuous(During(stated, state, source)))
                        if (ObjectsOf(effect) is { } objects)
                            yield return (effect, objects, source);
            }
        }

        // "Creatures without flying can't block this turn": the rule, held for its time by what made it, wherever that is now.
        foreach (var (effect, maker) in HeldRules(state))
            if (Continuous(effect).Any() && ObjectsOf(effect) is { } objects)
                yield return (effect, objects, maker);

        foreach (var (ability, source) in FromGraveyards(state).Concat(FromStack(state)))
            foreach (var effect in Continuous(During(ability.Effect, state, source)))
                if (ObjectsOf(effect) is { } objects)
                    yield return (effect, objects, source);
    }

    /// <summary>An "otherwise" effect with its "it" as <paramref name="objects"/>, what the static before it is about.</summary>
    static Effect Aimed(Effect effect, Selector objects)
    {
        if (effect is Sequence sequence)
            return new Sequence(sequence.Steps.Select(x => Aimed(x, objects)).ToList());
        var property = effect.GetType().GetProperty("Objects");
        if (objects is null || property?.GetValue(effect) is not Reference)
            return effect;
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, objects);
        return copy;
    }

    /// <summary>A static effect "during your turn" as the effect without its phase when it's that phase now, nothing when it isn't.</summary>
    static Effect During(Effect effect, GameState state, GameObject source)
    {
        if (effect is Sequence sequence)
            return new Sequence(sequence.Steps.Select(x => During(x, state, source)).Where(x => x is not null).ToList());
        var property = effect.GetType().GetProperty("Duration");
        if (property?.GetValue(effect) is not DuringPhase during)
            return effect;
        // "During each player's turn, that player may …": whose turn it is matters to who may (Game.PermissionTimely).
        if (effect is MayPlayFrom && during.Phase.Whose is PlayerSelector { Kind: PlayerKind.ThatPlayer })
            return effect;
        if (!PhaseHolds(during.Phase, state, source))
            return null;
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, null);
        return copy;
    }

    /// <summary>Whether it's the named phase of the named player's turn now, read from <paramref name="source"/>'s controller's side.</summary>
    public static bool PhaseHolds(PhaseRef phase, GameState state, GameObject source)
    {
        var whose = phase.Whose switch
        {
            null => true,
            PlayerSelector { Kind: PlayerKind.You } => state.ActivePlayer == source.Controller,
            PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.AnyOpponent or PlayerKind.YourOpponents or PlayerKind.EachOtherPlayer } => state.ActivePlayer != source.Controller,
            _ => true,
        };
        return whose && phase.Phase switch
        {
            null or "Turn" => true,
            "CombatPhase" or "Combat" => state.Step is Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers or Step.CombatDamage or Step.EndCombat,
            var named => Conditions.StepOf(named) == state.Step,
        };
    }

    /// <summary>
    /// Whether <paramref name="effect"/>, stated by a permanent's line without a trigger or cost ("creatures you control
    /// get +1/+1", "this creature attacks each combat if able", "during your turn, …"), is a continuous effect the static
    /// rules apply - so the line is a static ability.
    /// </summary>
    public static bool IsContinuous(Effect effect) =>
        effect switch
        {
            Sequence sequence => sequence.Steps.Count > 0 && sequence.Steps.All(IsContinuous),
            _ => WithoutPhase(effect) is { } plain && Continuous(plain).Any() && ObjectsOf(plain) is not null,
        };

    /// <summary>The effect without a "during your turn" duration (applied by <see cref="During"/>), or itself.</summary>
    public static Effect WithoutPhase(Effect effect)
    {
        var property = effect.GetType().GetProperty("Duration");
        if (property?.GetValue(effect) is not DuringPhase)
            return effect;
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, null);
        return copy;
    }

    /// <summary>
    /// What "can't be the target of …" denies: "BeTargeted" (spells and abilities), "BeTargetedBySpells",
    /// "BeTargetedByAbilities", and of opponents' only "BeTargetedByOpponents", "BeTargetedBySpellsOfOpponents",
    /// "BeTargetedByAbilitiesOfOpponents", with whose opponents ("BeTargetedByOpponents|1") where <paramref name="obj"/> isn't
    /// controlled by who says so (<paramref name="you"/>). Null when it names neither spells nor abilities.
    /// </summary>
    public static string TargetingBar(CantBeTargeted cantBe, PlayerId you, GameObject obj) =>
        TargetingBar(cantBe) is { } bar ? cantBe.Controller is not null && obj.Controller != you ? TargetableBy(bar, you) : bar : null;

    public const string ByOpponents = "BeTargetedByOpponents";

    public static string TargetingBar(CantBeTargeted cantBe)
    {
        var spells = ByKind(cantBe, true);
        var abilities = ByKind(cantBe, false);
        if (!spells && !abilities)
            return null;
        var opponents = cantBe.Controller is not null;
        // "Can't be the targets of spells or activated abilities" (Peace Talks): triggered ones still can.
        if (spells && !abilities && !opponents && cantBe.By.Contains("ActivatedAbilities"))
            return TargetedBySpellsOrActivated;
        return spells && abilities ? (opponents ? ByOpponents : "BeTargeted")
            : (spells ? "BeTargetedBySpells" : "BeTargetedByAbilities") + (opponents ? "OfOpponents" : "");
    }

    /// <summary>Whether the rule speaks of spells (or of abilities) as what can't target.</summary>
    public static bool ByKind(CantBeTargeted cantBe, bool spells) =>
        cantBe.By?.Any(x => x is "SpellsOrAbilities" || (spells ? x is "Spells" or "Spell" : x is "Abilities" or "Ability")) == true;

    static IEnumerable<Effect> Continuous(Effect effect) =>
        effect switch
        {
            null => [],
            Pump { Duration: null } => [effect],
            SharesKeywords { Duration: null } or WhileElsewhere => [effect],
            CombatRestriction { Duration: null } => [effect],
            MustCombat { Period: null or "EachCombat" } => [effect],
            CantBeTargeted { Duration: null } => [effect],
            SetStats => [effect],
            CanAsThough { Duration: null } => [effect],
            // "Creatures dealt damage by this creature this turn can't be regenerated this turn."
            CantBeRegenerated { Duration: null or ThisTurn } => [effect],
            CanBlock { Only: not null, Count: null } or CanBlock { Count: not null, Period: null or "EachCombat" } => [effect],
            ForEachOf { Effect: CanBlock { Count: "AnAdditionalCreature", Period: null or "EachCombat" } } => [effect],
            CantBeActivated => [effect],
            GrantAbility => [effect],
            LoseAllAbilities => [effect],
            BecomesAspect { Duration: null } => [effect],
            Animate { Duration: null, Transforms: false } => [effect],
            PreventDamage { Duration: null } => [effect],
            // "Damage can't be prevented", "combat damage that would be dealt by creatures you control can't be prevented" (Prevention.Unpreventable).
            DamageCantBePrevented { Duration: null } => [effect],
            RedirectDamage { Duration: null } => [effect],
            MayPlayFrom { Duration: null } => [effect],
            // "During each player's turn, that player may …" (Game.PermissionTimely).
            MayPlayFrom { Duration: DuringPhase { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer } } } } => [effect],
            GainControl { Duration: null } => [effect],
            ExtraLandPlays { EachTurn: true, Duration: null } => [effect],
            DoesntUntap { If: null, Step: null or { Next: false } } => [effect],
            MustBlock { Duration: null } => [effect],
            ChooseBlocks { Duration: null } => [effect],
            CounterCap { Holder: null or Self, Limit: Fixed } => [effect],
            MustBeBlocked { Duration: null } => [effect],
            AssignsDamageByToughness { Duration: null } => [effect],
            StationsByToughness => [effect],
            AssignsDamageAsThoughPowerPositive => [effect],
            HealedByNewDamage => [effect],
            KeepsOneLoyalty => [effect],
            TransformsInsteadOfDying => [effect],
            ExilesInsteadOfPayingLife => [effect],
            ExhaustAgain => [effect],
            AssignsDamageAsThoughUnblocked { Duration: null } => [effect],
            DividesCombatDamageAmongDefenders => [effect],
            AssignsDamageToADefendingCreature => [effect],
            GainAbilitiesOf { Duration: null } => [effect],
            HasCharacteristicsOf => [effect],
            BecomeCopy { Verb: "Becomes", Duration: null } => [effect],
            Optional when Game.ExiledPlayPermission(effect) is not null => [effect],
            CantGainLife { Duration: null, RestOfGame: false } => [effect],
            CantHaveCounters or KeepUnspentMana or CantEnterBattlefield or AttachableOnlyTo or PlayOnlyWhen or CantHaveKeywords or CantBeAttached or ManaProductionChange or ActivateTwice { Duration: null } => [effect],
            // Damage dealt as though its source had wither or infect (Game.DealDamage), permanents that can't transform (Game.Transform).
            DamageDealtAsThough or CantTransform or CantBeTurnedFaceUp => [effect],
            Sequence sequence => sequence.Steps.SelectMany(Continuous),
            _ => [],
        };

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Condition, string[]> _namedInCondition = new();

    /// <summary>
    /// The context a static ability's condition is judged in. On an aura or an equipment, a word that points back at
    /// something named earlier in the line ("equipped creature gets +1/+1. as long as it's legendary, …", "as long as you
    /// control enchanted creature") is what it's attached to.
    /// </summary>
    static EffectContext Judging(GameState state, GameObject source, Condition condition)
    {
        var ctx = EffectContext.Snapshot(state, source.Controller, source.Id);
        if (source.AttachedTo is not { } host || !(source.Card.IsAura || source.Card.IsEquipment))
            return ctx;
        // "Enchanted creature doesn't untap during its controller's untap step unless that player is the monarch" (Fall from Favor).
        if (condition is Not { Condition: HasDesignation { Player: PlayerSelector { Kind: PlayerKind.ThatPlayer } } } && state.Object(host) is { } enchanted)
            return ctx with { TriggerSubject = TargetRef.Of(enchanted.Controller) };
        var names = _namedInCondition.GetValue(condition, x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).OfType<Reference>()
            .Where(r => r.Binding is not null && r.Text is not ("they" or "their" or "them" or "that player" or "that player's" or "that opponent" or "who"))
            .Select(r => r.Binding).Distinct().ToArray());
        if (names.Length == 0)
            return ctx;
        ImmutableList<TargetRef> worn = [TargetRef.Of(host)];
        return ctx with { Bindings = names.ToDictionary(x => x, _ => worn) };
    }

    static Selector ObjectsOf(Effect effect) =>
        effect switch
        {
            Pump pump => pump.Objects ?? new Self(),
            DamageCantBePrevented cantPrevent => cantPrevent.Source ?? new Self(),
            SharesKeywords shares => shares.Objects ?? new Self(),
            CombatRestriction restriction => restriction.Objects ?? new Self(),
            GrantAbility grant => grant.Objects ?? new Self(),
            LoseAllAbilities lose => lose.Objects ?? new Self(),
            BecomesAspect aspect => aspect.Objects ?? new Self(),
            MustCombat must => must.Objects ?? new Self(),
            CantBeTargeted cantBe => cantBe.Objects ?? new Self(),
            SetStats set => set.Objects ?? new Self(),
            CanAsThough asThough => asThough.Objects ?? new Self(),
            CantBeRegenerated cantRegenerate => cantRegenerate.Objects ?? new Self(),
            CanBlock canBlock => canBlock.Objects ?? new Self(),
            ForEachOf { Effect: CanBlock perEach } => perEach.Objects ?? new Self(),
            CantBeActivated cantActivate => AbilityHolders(cantActivate.Abilities),
            Animate animate => animate.Objects ?? new Self(),
            // Prevention is read by the damage rules (Game.Prevent), not applied to an object's characteristics.
            PreventDamage => new Self(),
            RedirectDamage => new Self(),
            // "Players can't gain life" is read by the life rules (Game.ChangeLife).
            CantGainLife => new Self(),
            // Counters that can't be put (Game.CountersInstead), unspent mana kept (Game.EmptyPools), cards that can't enter (Game.MoveToZone).
            CantHaveCounters or KeepUnspentMana or CantEnterBattlefield or DamageDealtAsThough or CantTransform or CantBeTurnedFaceUp => new Self(),
            // And what an equipment may be attached to (Game.MayBeAttachedTo), and when spells may be cast (Game.OutOfTime).
            AttachableOnlyTo or PlayOnlyWhen or ManaProductionChange or ActivateTwice => new Self(),
            // What can't have or gain a keyword (Compute), and what can't be enchanted or equipped (Game.MayBeAttachedTo).
            CantHaveKeywords cant => cant.Objects ?? new Self(),
            CantBeAttached cant => cant.Objects ?? new Self(),
            // So are permissions to play from elsewhere (Game.StaticPermitted).
            MayPlayFrom => new Self(),
            // And control (Game.UpdateControl).
            GainControl gain => gain.Objects ?? new Self(),
            // And land plays (Game.LandPlays).
            ExtraLandPlays => new Self(),
            // And untapping (Game.DoesntUntap).
            DoesntUntap doesnt => doesnt.Objects ?? new Self(),
            // And blocking requirements (Game.DeclareBlockers).
            MustBlock must => must.Blockers ?? new Self(),
            // About no objects: who declares the blocks (Game.BlockChooser).
            ChooseBlocks => new Self(),
            // And the counters it may have (the CountersChanged reducer, GameEvent.CounterLimit).
            CounterCap => new Self(),
            MustBeBlocked lure => lure.Objects ?? new Self(),
            AssignsDamageByToughness doran => doran.Objects ?? new Self(),
            StationsByToughness stations => stations.Objects ?? new Self(),
            AssignsDamageAsThoughPowerPositive positive => positive.Objects ?? new Self(),
            HealedByNewDamage healed => healed.Objects ?? new Self(),
            KeepsOneLoyalty kept => kept.Objects ?? new Self(),
            TransformsInsteadOfDying saved => saved.Objects ?? new Self(),
            ExilesInsteadOfPayingLife => new Self(),
            ExhaustAgain => new Self(),
            AssignsDamageAsThoughUnblocked unblocked => unblocked.Objects ?? new Self(),
            DividesCombatDamageAmongDefenders divides => divides.Objects ?? new Self(),
            AssignsDamageToADefendingCreature toOne => toOne.Objects ?? new Self(),
            GainAbilitiesOf gained => gained.Objects ?? new Self(),
            HasCharacteristicsOf having => having.Objects ?? new Self(),
            BecomeCopy copy => copy.Objects ?? new Self(),
            Optional when Game.ExiledPlayPermission(effect) is not null => new Self(),
            _ => null,
        };

    /// <summary>
    /// The abilities of a category <paramref name="gained"/> takes from other objects, as printed on them (a gained
    /// ability can't itself gain, so the copying can't loop): "has all activated abilities of all creature cards exiled with it".
    /// </summary>
    /// <summary>A GainAbilitiesOf category: activated abilities, each to be activated only once each turn.</summary>
    public const string ActivatedOnceEachTurn = "ActivatedOnceEachTurn";

    /// <summary>A GainAbilitiesOf category: activated abilities that aren't mana abilities.</summary>
    public const string ActivatedNonMana = "ActivatedNonMana";

    public static IEnumerable<Ability> GainedAbilities(GameState state, GainAbilitiesOf gained, EffectContext ctx)
    {
        if (_judgingCondition > 2)
            return [];
        ImmutableList<ObjectId> from;
        _judgingCondition++;
        try { from = Resolver.Objects(gained.From, ctx); }
        finally { _judgingCondition--; }
        // "Has each activated ability of the exiled cards used to craft it. You may activate each of those abilities only once each turn":
        // each with that limit following it.
        if (gained.Category == ActivatedOnceEachTurn)
            return from.Select(state.Object).Where(x => x is not null).SelectMany(x => x.Card.Abilities).OfType<ActivatedAbility>()
                .SelectMany(x => new Ability[] { x, new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))]) }).ToList();
        // "Has all activated abilities of lands your opponents control except mana abilities", each with the limits stated after it.
        if (gained.Category == ActivatedNonMana)
            return from.Select(state.Object).Where(x => x is not null).SelectMany(x => x.Card.Abilities.SelectMany((ability, i) =>
                ability is ActivatedAbility activated && !Game.IsManaAbility(activated)
                    ? x.Card.Abilities.Skip(i + 1).TakeWhile(next => next is ActivationLimits).Prepend(ability) : [])).ToList();
        return from.Select(state.Object).Where(x => x is not null).SelectMany(x => x.Card.Abilities.Concat(OfLandTypes(state, x))).Where(x => gained.Category switch
        {
            nameof(AbilityCategory.Activated) => x is ActivatedAbility,
            nameof(AbilityCategory.Triggered) => x is TriggeredAbility,
            "Loyalty" => x is LoyaltyAbility,
            _ => false,
        }).ToList();
    }

    /// <summary>"{T}: Add {G}", for each basic land type a land has (305.6): a Forest's own activated abilities, though no line of it says them.</summary>
    static IEnumerable<Ability> OfLandTypes(GameState state, GameObject land) =>
        !land.Card.IsLand || Of(state, land) is not { NoIntrinsicMana: false } traits ? []
        : MTGEngine.Core.Colors.All.Where(x => traits.Subtypes.Contains(MTGEngine.Core.Colors.BasicLandTypeOf(x))).Select(x => _tapsFor[x]);

    static readonly Dictionary<Color, ActivatedAbility> _tapsFor = MTGEngine.Core.Colors.All.ToDictionary(x => x, x => new ActivatedAbility([new TapSelf()], new AddMana([new ManaAmount([$"{{{"wubrg"[(int)x]}}}"])])));

    /// <summary>The effects of static abilities whose condition holds now, whatever they act on, each with its source; sequences flattened. For rules read elsewhere than an object's characteristics (hand sizes, untap steps).</summary>
    /// <summary>
    /// What <paramref name="source"/> is as a source of damage: as it is, but colorless where a rule says so ("black and/or red permanents
    /// and spells are colorless sources of damage", DamageSourcesColorless).
    /// </summary>
    public static Characteristics AsDamageSource(GameState state, GameObject source)
    {
        var traits = Of(state, source);
        if (traits.Colors.Count == 0)
            return traits;
        foreach (var (effect, holder) in ActiveStatics(state))
            if (effect is DamageSourcesColorless { Sources: ObjectSelector named } && Filters.Matches(state, (named.Filter ?? new ObjectFilter()) with { Zone = null }, source, holder.Controller, holder.Id))
                return traits with { Colors = ImmutableHashSet<Color>.Empty };
        return traits;
    }

    public static IReadOnlyList<(Effect Effect, GameObject Source)> ActiveStatics(GameState state)
    {
        if (state.Answers.Active is { } known)
            return known;
        var found = FindActiveStatics(state).ToArray();
        // "Equipped creature has 'you can't lose the game …'", "creatures you control with flying have 'spells your opponents cast
        // that target this creature cost {2} more to cast'": the rule is the one's that has it, and "you" is its controller.
        if (found.Any(x => x.Effect is GrantAbility { Ability: StaticAbility }))
            found = [.. found, .. GrantedRules(state, found)];
        // "Reliquary Tower" under "all lands lose all abilities except mana abilities": its rule is gone with it.
        if (found.Any(x => x.Effect is LoseAllAbilities) || state.Temporary.Any(x => x.LosesAbilities))
        {
            var losses = found.Where(x => x.Effect is LoseAllAbilities).Select(x => (x.Effect, ObjectsOf(x.Effect), x.Source)).ToList();
            found = found.Where(x => x.Source.Zone != Zone.Battlefield || !LostWith(state, x.Source, x.Effect, losses)).ToArray();
        }
        // "Reliquary Tower" under Blood Moon: a mountain, without its rules text.
        if (Retyped(state, found.Where(x => x.Source.Zone == Zone.Battlefield && ObjectsOf(x.Effect) is not null).Select(x => (x.Effect, ObjectsOf(x.Effect), x.Source)).ToList()) is { Count: > 0 } retyped)
            found = found.Where(x => !LostToLandType(state, x.Source, x.Effect, retyped)).ToArray();
        state.Answers.Active = found;
        return found;
    }

    /// <summary>The rules a static gives other permanents to state, one level deep, with each of those permanents as the source.</summary>
    static IEnumerable<(Effect Effect, GameObject Source)> GrantedRules(GameState state, IReadOnlyList<(Effect Effect, GameObject Source)> found)
    {
        foreach (var (effect, source) in found)
        {
            if (effect is not GrantAbility { Ability: StaticAbility given } || ObjectsOf(effect) is not { } objects)
                continue;
            foreach (var holder in state.Battlefield)
            {
                if (!Applies(state, objects, source, holder) || !Holds(state, given.While, holder))
                    continue;
                foreach (var said in Flatten(given.Effect))
                    yield return (said, holder);
            }
        }
    }

    static IEnumerable<(Effect Effect, GameObject Source)> FindActiveStatics(GameState state)
    {
        foreach (var source in state.Battlefield.Concat(state.Emblems))
        {
            if (source.FaceDown || StatesNothing(state, source))
                continue;
            var abilities = Game.PrintedAbilities(source).Concat(state.Temporary.Where(x => x.Target == source.Id && !IsHeldRule(x) && x.ActiveIn(state)).SelectMany(x => x.Abilities ?? []));
            foreach (var ability in abilities.OfType<StaticAbility>())
            {
                if (ability.While is { } condition)
                {
                    bool? holds;
                    _judgingCondition++;
                    try { holds = Conditions.Evaluate(condition, Judging(state, source, condition)); }
                    finally { _judgingCondition--; }
                    if (holds != true)
                        continue;
                }
                foreach (var effect in Flatten(ability.Effect))
                    yield return (effect, source);
            }
        }

        foreach (var (effect, source) in HeldRules(state))
            yield return (effect, source);

        foreach (var (ability, source) in FromGraveyards(state))
            foreach (var effect in Flatten(ability.Effect))
                yield return (effect, source);

        foreach (var (ability, source) in FromStack(state))
            yield return (ability.Effect, source);
    }

    /// <summary>
    /// "As long as this spell is on the stack, each creature has '…'": a spell's grants, while it's there. (Only grants: "as long as
    /// this is on the stack, spells that target it cost {2} more" is read where costs are.)
    /// </summary>
    static IEnumerable<(StaticAbility Ability, GameObject Source)> FromStack(GameState state)
    {
        foreach (var item in state.Stack)
        {
            if (item.Spell is not { } spellId || state.Object(spellId) is not { Zone: Zone.Stack } spell || StackStatics(spell.Card) is not { Count: > 0 } statics)
                continue;
            foreach (var ability in statics)
            {
                bool? holds;
                _judgingCondition++;
                try { holds = Conditions.Evaluate(ability.While, Judging(state, spell, ability.While)); }
                finally { _judgingCondition--; }
                if (holds == true)
                    yield return (ability, spell);
            }
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, IReadOnlyList<StaticAbility>> _stackStatics = new();

    /// <summary>A card's "as long as this is on the stack, … has '…'" statics.</summary>
    static IReadOnlyList<StaticAbility> StackStatics(CardDefinition card) =>
        _stackStatics.GetValue(card, x => x.Abilities.OfType<StaticAbility>()
            .Where(a => a.Effect is GrantAbility && a.While is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(a.While).Any(n => n is IsInZone { Object: Self, Place.Zone: "Stack" })).ToList());

    /// <summary>
    /// "As long as this card is in your graveyard and you control a mountain, creatures you control have haste": the
    /// statics that work from a graveyard and hold now, each with its card (controlled by its owner).
    /// </summary>
    internal static IEnumerable<(StaticAbility Ability, GameObject Source)> FromGraveyards(GameState state)
    {
        foreach (var player in state.Players)
            foreach (var id in player.Graveyard)
            {
                if (state.Object(id) is not { } card || GraveyardStatics(card.Card) is not { Count: > 0 } statics)
                    continue;
                var source = card with { Controller = card.Owner };
                foreach (var ability in statics)
                {
                    bool? holds;
                    _judgingCondition++;
                    try { holds = Conditions.Evaluate(ability.While, Judging(state, source, ability.While)); }
                    finally { _judgingCondition--; }
                    if (holds == true)
                        yield return (ability, source);
                }
            }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, IReadOnlyList<StaticAbility>> _graveyardStatics = new();

    /// <summary>A card's static abilities that say "as long as this card is in your graveyard".</summary>
    static IReadOnlyList<StaticAbility> GraveyardStatics(CardDefinition card) =>
        _graveyardStatics.GetValue(card, x => x.Abilities.OfType<StaticAbility>()
            .Where(a => a.While is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(a.While).Any(n => n is IsInZone { Object: Self, Place.Zone: "Graveyard" })).ToList());

    static IEnumerable<Effect> Flatten(Effect effect) =>
        effect is Sequence sequence ? sequence.Steps.SelectMany(Flatten) : [effect];

    /// <summary>
    /// What "its activated abilities", "activated abilities of artifacts" belong to: the selector the abilities are of,
    /// with a reference ("its", on an aura) read as the enchanted permanent.
    /// </summary>
    public static Selector AbilityHolders(Selector abilities) =>
        abilities switch
        {
            ObjectSelector { Filter.With: { } with } when with.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.AbilityOf) is { } of =>
                // ("Activated abilities of the chosen permanent can't be activated", Scheming Fence: of what it chose, not of what it's attached to.)
                of.To is Reference { Text: not ("the chosen permanent" or "the chosen creature") } ? new ObjectSelector(Quantifier.Attached, null) : of.To,
            ObjectSelector { Filter.Kinds: { } kinds } selector when kinds.Any(x => x.Value == nameof(ObjectKind.Ability)) =>
                selector with { Filter = selector.Filter with { Kinds = kinds.Where(x => x.Value != nameof(ObjectKind.Ability)).ToList() is { Count: > 0 } rest ? rest : null, Qualifiers = selector.Filter.Qualifiers?.Where(q => q.Vocabulary is not ("AbilityCategory" or "AbilityKindWord" or "AbilityWord" or "Keyword")).ToList(),
                    // "An eternalize or embalm ability": which keyword's ability it is, asked of the ability (Triggers), not the holder's zone.
                    With = selector.Filter.With?.Where(x => x is not QualifierChoice { Options: var options } || !options.All(o => o.Vocabulary == "Keyword")).ToList() is { Count: > 0 } with ? with : null } },
            _ => abilities ?? new Self(),
        };

    /// <summary>Whether a static effect from <paramref name="source"/> applies to <paramref name="obj"/>: its selector, matched without statics (so anthems don't recurse).</summary>
    /// <summary>Whether a static's selector, read from <paramref name="source"/>, covers <paramref name="obj"/>.</summary>
    public static bool Covers(GameState state, Selector objects, GameObject source, GameObject obj) => Applies(state, objects, source, obj);

    /// <summary>
    /// Whether <paramref name="objects"/> names things that aren't on the battlefield in the way a static ability can reach:
    /// "creature spells you control", "creature cards you own that aren't on the battlefield".
    /// </summary>
    public static bool ReachesElsewhere(Selector objects) =>
        objects switch
        {
            Union union => union.Members.Count > 0 && union.Members.All(ReachesElsewhere),
            // "Cards in graveyards lose all abilities": cards in a named zone other than the battlefield.
            ObjectSelector { Quantifier: Quantifier.All } selector when InZone(selector) is not null => true,
            // "All cards that aren't on the battlefield, spells, and permanents are colorless": with no controller, everyone's.
            // ("Permanent spells you control": whose they are may be said as a predicate, Secret Arcade.)
            ObjectSelector { Quantifier: Quantifier.All, Filter: { Zone: null, Controller: null, With: [CastBy { Player: PlayerSelector { Kind: PlayerKind.You }, Relation: "Control", From: null, During: null } yours], Kinds: [{ Value: "Spell" }] } said } spells =>
                ReachesElsewhere(spells with { Filter = said with { With = null, Controller = new Controlled(yours.Player) } }),
            ObjectSelector { Quantifier: Quantifier.All, Filter: { With: null or { Count: 0 }, Zone: null, Kinds: [{ Value: "Spell" or "Card" } kind], Controller: null or { Player: PlayerSelector { Kind: PlayerKind.You } } } filter } =>
                (filter.Qualifiers ?? []) is var qualities
                && (kind.Value == "Spell" || qualities.Any(x => x is { Quality: NotOnTheBattlefield, Negated: false }))
                && qualities.All(x => x.Quality is NotOnTheBattlefield or "Permanent" && !x.Negated || _cardTypes.Contains(x.Quality)),
            _ => false,
        };

    const string NotOnTheBattlefield = "NotOnTheBattlefield";
    static readonly ImmutableHashSet<string> _cardTypes = ["Creature", "Artifact", "Enchantment", "Land", "Planeswalker", "Battle", "Instant", "Sorcery"];

    /// <summary>Whether a spell or a card somewhere else is one <see cref="ReachesElsewhere"/> names, by the types printed on it.</summary>
    /// <summary>
    /// The zone "cards in graveyards", "cards in your hand" name, with whose they are: only for cards (or cards of a type), with
    /// nothing else asked of them.
    /// </summary>
    static (Zone Zone, PlayerKind Owner)? InZone(ObjectSelector selector) =>
        selector.Filter is { With: null or { Count: 0 }, Controller: null, Kinds: [{ Value: "Card" }], Zone: { Zone: var named, Owner: var owner, Position: null, State: null } } filter
            && (filter.Qualifiers ?? []).All(x => _cardTypes.Contains(x.Quality))
            && named switch { "Graveyard" => Zone.Graveyard, "Hand" => Zone.Hand, "Exile" => Zone.Exile, "Library" => Zone.Library, _ => (Zone?)null } is { } zone
            && (owner switch { null => PlayerKind.EachPlayer, PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.You or PlayerKind.EachOpponent } player => player.Kind, _ => (PlayerKind?)null }) is { } whose
            ? (zone, whose)
            : null;

    static bool AppliesElsewhere(Selector objects, GameObject source, GameObject obj) =>
        objects switch
        {
            Union union => union.Members.Any(member => AppliesElsewhere(member, source, obj)),
            ObjectSelector selector when InZone(selector) is var (zone, owner) =>
                obj.Zone == zone && !obj.FaceDown
                && (selector.Filter.Qualifiers ?? []).All(x => obj.Card.Types.Contains(x.Quality) != x.Negated)
                && owner switch { PlayerKind.You => obj.Owner == source.Controller, PlayerKind.EachOpponent => obj.Owner != source.Controller, _ => true },
            ObjectSelector { Filter: { Kinds: [{ Value: var kind }], Qualifiers: var named, Controller: var controlled, With: var theirs } } when ReachesElsewhere(objects) =>
                (named ?? []) is var qualities
                && (kind == "Spell" ? obj.Zone == Zone.Stack && (controlled is null && theirs is not { Count: > 0 } || obj.Controller == source.Controller)
                    : obj.Zone is Zone.Hand or Zone.Library or Zone.Graveyard or Zone.Exile && (controlled is null || obj.Owner == source.Controller))
                && !obj.FaceDown
                && qualities.All(x => x.Quality switch
                {
                    NotOnTheBattlefield => true,
                    "Permanent" => !obj.Card.Types.Contains("Instant") && !obj.Card.Types.Contains("Sorcery"),
                    var type => obj.Card.Types.Contains(type) != x.Negated,
                }),
            _ => false,
        };

    /// <summary>The bounds on power or toughness in what a static reaches ("creatures with power greater than …"), of plain filters only.</summary>
    static List<CharacteristicBound> SizeBounds(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Filter.With: { Count: > 0 } with }
            ? with.OfType<CharacteristicBound>().Where(b => b.Characteristics.Count > 0 && b.Characteristics.All(c => c is "Power" or "Toughness") && !b.Total && b.Value is not AnyOf).ToList()
            : [];

    /// <summary>Whether a static is a restriction on creatures of some power, toughness or keyword, judged once all else about them is known.</summary>
    static bool JudgedLast(Effect effect, Selector objects) =>
        effect is CombatRestriction && (SizeBounds(objects).Count > 0 || ReadsKeywords(objects));

    static bool ReadsKeywords(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Filter.With: { Count: > 0 } with } && with.Any(x => x is HasKeywords);

    /// <summary>What "ChosenObject" noted of each object besides: how often it had changed zones, which says whether it is that object still.</summary>
    internal const string ChosenObjectAt = "ChosenObjectAt";

    /// <summary>Whether <paramref name="obj"/> is (one of) what <paramref name="source"/> last chose, and not one that has left and come back since (400.7).</summary>
    internal static bool IsTheChosen(GameObject source, GameObject obj)
    {
        var at = Array.IndexOf((source.Chosen("ChosenObject") ?? "").Split(','), obj.Id.Value.ToString());
        return at >= 0 && (source.Chosen(ChosenObjectAt)?.Split(',').ElementAtOrDefault(at) is not { } then || then == obj.ZoneChangeCount.ToString());
    }

    internal static bool Applies(GameState state, Selector objects, GameObject source, GameObject obj, Characteristics known = null)
    {
        if (obj.Zone != Zone.Battlefield)
            return AppliesElsewhere(objects, source, obj);
        if (WhereItReallyIs && state.Object(obj.Id) is { Zone: not Zone.Battlefield } real)
            return AppliesElsewhere(objects, source, real);
        if (ReachesElsewhere(objects))
            return false;

        switch (objects)
        {
            case Self:
                return obj.Id == source.Id;
            case ObjectSelector { Quantifier: Quantifier.Attached }:
                return source.AttachedTo == obj.Id;
            // "As this creature enters, choose another creature you control. The chosen creature gets +3/+3 and has flying" (Tyrannical Pitlord):
            // the one it noted.
            case Reference { Binding: null, Text: "the chosen creature" or "the chosen permanent" } when source.Chosen("ChosenObject") is { Length: > 0 }:
                return IsTheChosen(source, obj);
            // "As long as enchanted creature is blue, it gets +1/+1", "as long as equipped creature is a human, it has lifelink":
            // "it" in an aura's or an equipment's standing rule is what it's on.
            case Reference when source.AttachedTo is { } host && (source.Card.IsAura || source.Card.IsEquipment):
                return host == obj.Id;
            // "Each of those creatures", "both creatures": a soulbond pair, read from either creature.
            case ObjectSelector { Quantifier: Quantifier.Those } when source.PairedWith is { } pair:
                return obj.Id == source.Id || obj.Id == pair;
            case ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any } selector:
                return Filters.Matches(state, selector.Filter, obj, source.Controller, source.Id, selector.Other ? source.Id : null, withStatics: false, known: known);
            case Union union:
                return union.Members.Any(member => Applies(state, member, source, obj, known));
            default:
                return false;
        }
    }
}

/// <summary>A change to an object's card types, subtypes and colors: added to what it has, or instead of it.</summary>
public sealed record TypeChange(ImmutableList<string> Types = null, ImmutableList<string> Subtypes = null, ImmutableList<Color> Colors = null, bool InAddition = false, ImmutableList<string> Removes = null,
    ImmutableList<string> RemovesSubtypes = null, ImmutableList<string> RemovesSupertypes = null, ImmutableList<string> Supertypes = null, bool RemovesCreatureTypes = false, bool RemovesLandTypes = false, bool Retains = false)
{
    /// <summary>"It's a white Spirit in addition to its other types": the types are added, and the colors said are the ones it has (105.3).</summary>
    public bool OnlyTheseColors { get; init; }

    /// <summary>The aspect "the second chosen type", of two land types chosen.</summary>
    public const string SecondChosenType = "SecondChosenType";

    /// <summary>The aspect "all creature types", as in "loses all creature types".</summary>
    public const string AllCreatureTypes = "AllCreatureTypes";

    /// <summary>The aspect "all land types", as in "lose all land types".</summary>
    public const string AllLandTypes = "AllLandTypes";

    public static readonly ImmutableHashSet<string> ArtifactSubtypes =
    [
        "Equipment", "Vehicle", "Fortification", "Food", "Treasure", "Clue", "Blood", "Gold", "Map", "Powerstone", "Vibranium", "Junk", "Incubator", "Contraption", "Attraction", "Spacecraft", "Bobblehead", "Book", "Infinity", "Stone",
    ];

    public static readonly ImmutableHashSet<string> EnchantmentSubtypes =
    [
        "Aura", "Saga", "Shrine", "Curse", "Role", "Class", "Case", "Room", "Cartouche", "Rune", "Background", "Plan",
    ];

    /// <summary>Subtypes of permanents that aren't creature types (land types apart): what "loses all creature types" leaves.</summary>
    public static readonly ImmutableHashSet<string> OtherSubtypes = ArtifactSubtypes.Union(EnchantmentSubtypes);

    /// <summary>The subtype vocabularies an aspect can name.</summary>
    public static readonly ImmutableHashSet<string> SubtypeVocabularies = ["CreatureType", "LandType", "ArtifactType", "EnchantmentType", "PlaneswalkerType", "PermanentSubtype", "SpellSubtype"];

    /// <summary>The change "is no longer an equipment", "isn't legendary", "are no longer snow", "isn't a creature" describes: types, subtypes and supertypes lost.</summary>
    public static TypeChange Removal(IEnumerable<Term> aspects)
    {
        var terms = aspects.ToList();
        return new TypeChange(
            Removes: terms.Where(x => x.Vocabulary == "CardType").Select(x => x.Value).ToImmutableList(),
            RemovesSubtypes: terms.Where(x => SubtypeVocabularies.Contains(x.Vocabulary)).Select(x => x.Value).ToImmutableList(),
            RemovesSupertypes: terms.Where(x => x.Vocabulary == "Supertype").Select(x => x.Value).ToImmutableList(),
            RemovesCreatureTypes: terms.Any(x => x.Value == AllCreatureTypes),
            RemovesLandTypes: terms.Any(x => x.Value == AllLandTypes));
    }

    /// <summary>Whether every aspect is one <see cref="Removal"/> can take away.</summary>
    public static bool Removable(IEnumerable<Term> aspects) =>
        aspects.All(x => x.Vocabulary is "CardType" or "Supertype" || SubtypeVocabularies.Contains(x.Vocabulary) || x.Value is AllCreatureTypes or AllLandTypes);
    /// <summary>The change "is the chosen type", "are mountains", "becomes an artifact" describes; null when an aspect isn't one the engine can apply.</summary>
    public static TypeChange OfAspects(IEnumerable<Term> aspects, bool inAddition, GameObject source)
    {
        var types = ImmutableList.CreateBuilder<string>();
        var subtypes = ImmutableList.CreateBuilder<string>();
        var supertypes = ImmutableList.CreateBuilder<string>();
        ImmutableList<Color>.Builder colors = null;
        foreach (var aspect in aspects)
            switch (aspect.Vocabulary)
            {
                case "CardType":
                    types.Add(aspect.Value);
                    break;
                // "Becomes snow", "is legendary": a supertype, always in addition to what it is.
                case "Supertype" when aspect.Value is "Snow" or "Legendary" or "Basic":
                    supertypes.Add(aspect.Value);
                    break;
                case "CreatureType" or "LandType" or "ArtifactType" or "EnchantmentType" or "PermanentSubtype":
                    subtypes.Add(aspect.Value);
                    break;
                case "ManaColor":
                    colors ??= ImmutableList.CreateBuilder<Color>();
                    if (MTGEngine.Core.Colors.OfName(aspect.Value) is { } color)
                        colors.Add(color);
                    break;
                // "Is all colors."
                case "SetColor" or "AllColors" when aspect.Value == "AllColors":
                    colors ??= ImmutableList.CreateBuilder<Color>();
                    colors.AddRange(MTGEngine.Core.Colors.All);
                    break;
                case "TypeDesignation" when aspect.Value == "ChosenType" && (source?.Chosen("CreatureType") ?? source?.Chosen("LandType")) is { } chosenType:
                    subtypes.Add(chosenType);
                    break;
                case "TypeDesignation" when aspect.Value == "ChosenColor" && MTGEngine.Core.Colors.OfName(source?.Chosen("Color")) is { } chosenColor:
                    colors ??= ImmutableList.CreateBuilder<Color>();
                    colors.Add(chosenColor);
                    break;
                // "Basic lands of the first chosen type are the second chosen type."
                case "TypeDesignation" when aspect.Value == SecondChosenType && source?.Chosen(Choices.SecondLandType) is { } second:
                    subtypes.Add(second);
                    break;
                case "TypeDesignation" when aspect.Value == SecondChosenType:
                    return new TypeChange(InAddition: true);
                case "TypeDesignation" when aspect.Value == "EveryLandType":
                    subtypes.AddRange(Characteristics.LandTypes);
                    break;
                case "TypeDesignation" when aspect.Value == "EveryBasicLandType":
                    subtypes.AddRange(["Plains", "Island", "Swamp", "Mountain", "Forest"]);
                    break;
                case "TypeDesignation" when aspect.Value is "ChosenType" or "ChosenColor":
                    return new TypeChange(InAddition: true);
                default:
                    return null;
            }
        // "Becomes a Human" without "in addition" (Wishful Merfolk, CR 205.1a): replaces existing creature types while
        // keeping its card types and non-creature subtypes. A type word alone ("is an artifact") adds to what it is.
        // A color alone ("becomes the color of your choice", "becomes red") is the object's color instead of its others.
        // "Is a black Zombie" (Nim Deathmantle): those are all its colors and creature types, while its card types stay.
        var replacesCreatureTypes = !inAddition && types.Count == 0 && subtypes.Count > 0 && subtypes.All(x => !Characteristics.IsLandType(x) && !OtherSubtypes.Contains(x));
        return new TypeChange(types.ToImmutable(), subtypes.ToImmutable(), colors?.ToImmutable(),
            inAddition || types.Count > 0 && subtypes.Count == 0 || colors is null && subtypes.Count > 0 && subtypes.All(x => !Characteristics.IsLandType(x)) && types.Count == 0 || types.Count == 0 && subtypes.Count == 0 && colors is null,
            Supertypes: supertypes.Count > 0 ? supertypes.ToImmutable() : null,
            RemovesCreatureTypes: replacesCreatureTypes, Retains: replacesCreatureTypes && colors is not null);
    }

    /// <summary>This change, its colors instead of those there were where <paramref name="only"/>.</summary>
    public TypeChange With(bool? only) => only == true ? this with { OnlyTheseColors = true } : this;

    /// <summary>The type change of "becomes a 3/3 red elemental creature [that's still a land]".</summary>
    public static TypeChange OfAnimate(Animate animate)
    {
        if (animate.Types is not { Count: > 0 } && animate.Subtypes is not { Count: > 0 } && animate.Colors is not { Count: > 0 })
            return null;
        var keep = animate.InAddition || animate.Still is not null;
        var colors = animate.Colors?.Select(MTGEngine.Core.Colors.OfName).Where(x => x is not null).Select(x => x.Value).ToImmutableList();
        var types = (animate.Types ?? []).Select(CardDefinition.Normalize).ToImmutableList();
        if (animate.Still is { } still)
            types = types.Add(CardDefinition.Normalize(still));
        // "Is a colorless forest land", "becomes a colorless 2/2 creature": colorless sets its colors to none.
        if (colors is not { Count: > 0 } && animate.Colors?.Any(x => string.Equals(x, "Colorless", StringComparison.OrdinalIgnoreCase)) == true)
            colors = [];
        // "Becomes an artifact creature", "is a 5/5 golem artifact creature": it keeps the card types and subtypes it had (205.1b), but for its
        // creature types where it is given others; its colors are only those said.
        var artifactCreature = !keep && types.Contains("Artifact") && types.Contains("Creature");
        return new TypeChange(types, animate.Subtypes?.ToImmutableList(), colors is { Count: > 0 } || colors is [] && !keep ? colors : null, keep,
            RemovesCreatureTypes: artifactCreature && animate.Subtypes is { Count: > 0 }, Retains: artifactCreature) { OnlyTheseColors = animate.OnlyTheseColors == true };
    }
}

namespace MTGEngine.Core;

/// <summary>
/// Paying mana costs from the pool and from untapped mana sources: basic lands by their type, and permanents with a
/// "{T}: add …" ability (also one that hurts its controller as well, a pain land's). Finds an assignment of sources to the cost's symbols (colored first, then hybrid, then
/// generic) and taps them. Mana abilities don't use the stack.
/// </summary>
public static partial class ManaPayment
{
    /// <summary>What a payment is for, so mana that can be spent only on some things is used only for those: the spell being cast, or the object whose ability is being activated.</summary>
    /// <summary>
    /// What a payment is for: a spell, an ability of a permanent, or a special action (<see cref="Foretell"/>,
    /// <see cref="TurnFaceUp"/> with the permanent as <c>Activating</c>, <see cref="UnlockDoor"/>).
    /// </summary>
    public sealed record Purpose(GameObject Spell = null, GameObject Activating = null, string Special = null, Effect Ability = null, bool TapsItself = false, ImmutableHashSet<ObjectId> Held = null, ObjectSelector From = null)
    {
        /// <summary>The X a spell is cast for, for "as an additional cost to cast this spell, waterbend {X}": as many may be tapped to help.</summary>
        public int X { get; init; }

        /// <summary>How much of it is a waterbend cost paid as an effect asks ("ward—waterbend {4}").</summary>
        public int Bends { get; init; }
    }

    /// <summary>What paying a cumulative upkeep cost is recorded as, for mana that may only be spent on that.</summary>
    public const string CumulativeUpkeep = "CumulativeUpkeep";

    public const string Morph = "Morph", Foretell = "Foretell", TurnFaceUp = "TurnFaceUp", UnlockDoor = "UnlockDoor", CostWithX = "PayCostWithX", CostWithColorless = "PayCostWithColorless";

    /// <summary>Whether a use a restriction names is one payments tell apart: casting, activating, and the special actions above.</summary>
    public static bool ReadsUse(Playable use) =>
        use.Verb is "Cast" or "Activate" or "GainClassLevel" or TurnFaceUp or UnlockDoor or CostWithX or CostWithColorless || use.Verb == "PayKeywordCost" && KeywordPaid(use) is Foretell or CumulativeUpkeep or Morph;

    /// <summary>
    /// Whether the engine keeps to a mana restriction: "spend this mana only on …" with at least one use it tells apart
    /// (a use it doesn't — "to pay a disturb cost" — is mana it won't spend there, narrower and legal), or "can't be spent
    /// on …" with every use told apart.
    /// </summary>
    public static bool Reads(ManaRestriction restriction) =>
        restriction.Rule == "NotFor" ? restriction.Uses.All(x => x.Verb is "Cast" or "Activate" or PayGeneric) : restriction.Uses.Any(ReadsUse);

    /// <summary>"This mana can't be spent to pay generic mana costs" (Jegantha, the Wellspring): only colored symbols take it, whatever the payment is for.</summary>
    public const string PayGeneric = "PayGeneric";

    static bool ColorsOnly(ManaRestriction restriction) => restriction.Rule == "NotFor" && restriction.Uses.Any(x => x.Verb == PayGeneric);

    /// <summary>The pool without the mana that pays no generic costs, as far as the colored and hybrid symbols of <paramref name="cost"/> don't take it.</summary>
    public static ManaPool ForCost(GameState state, PlayerId player, ManaPool pool, ManaCost cost)
    {
        var strict = state.Player(player).RestrictedList.Where(x => x.Color is not null && ColorsOnly(x.Restriction)).GroupBy(x => x.Color.Value).ToDictionary(x => x.Key, x => x.Sum(y => y.Amount));
        if (strict.Count == 0)
            return pool;
        foreach (var (color, amount) in cost.Colored)
            if (strict.TryGetValue(color, out var has))
                strict[color] = Math.Max(0, has - amount);
        foreach (var option in cost.Hybrid)
            if (option.Where(x => strict.GetValueOrDefault(x) > 0).Select(x => (Color?)x).FirstOrDefault() is { } taken)
                strict[taken]--;
        return pool with { Colored = Colors.All.Select(c => (Color: c, Amount: pool.Of(c) - strict.GetValueOrDefault(c))).Where(x => x.Amount > 0).ToImmutableDictionary(x => x.Color, x => x.Amount) };
    }

    /// <summary>The keyword whose cost a "spend this mana only to pay …" names: the cost's own ("a disturb cost"), or foretell for "to foretell a card".</summary>
    static string KeywordPaid(Playable use) =>
        use.What is ObjectSelector { Filter.Qualifiers: [{ Quality: var keyword }, ..] } ? keyword : Foretell;

    /// <summary>Whether a mana restriction ("spend this mana only to cast creature spells", "can't be spent to cast nonartifact spells") lets its mana pay for <paramref name="purpose"/>.</summary>
    public static bool Allows(ManaRestriction restriction, Purpose purpose, GameState state, GameObject source) =>
        Allows(restriction, purpose, state, source.Controller, source.Id);

    public static bool Allows(ManaRestriction restriction, Purpose purpose, GameState state, PlayerId controller, ObjectId sourceId)
    {
        // "To cast a Dragon spell or an Omen spell" (Maelstrom of the Spirit Dragon): either; a union had counted as any spell.
        bool Spell(Selector what, GameObject spell) => what switch
        {
            // ("Spells from your graveyard", "from exile": a card about to be cast is where it will have been cast from.)
            ObjectSelector { Filter: var filter } => Filters.Matches(state, (filter ?? new ObjectFilter()) with { Zone = null }, BeingCast(spell), controller, sourceId),
            Union { Members: var members } => members.Any(m => Spell(m, spell)),
            _ => true,
        };
        // ("From anywhere other than your hand": what is asked of a spell that was cast, asked of this one as it is cast.)
        GameObject BeingCast(GameObject spell) => Game.AsCast(spell, controller) is var cast ? cast with { CastWith = (cast.CastWith ?? []).Add("Cast") } : null;
        bool Use(Playable use) => use.Verb switch
        {
            "Cast" => purpose?.Spell is { } spell && Spell(use.What, spell),
            // "Activate an ability of an elemental": the ability's source fits.
            // "Pay a morph cost (a megamorph cost is a morph cost)": what turns up a card that has one; a manifested one may turn up for either.
            "PayKeywordCost" when KeywordPaid(use) == Morph => purpose is { Special: TurnFaceUp, Activating: { } turned }
                && turned.Card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Any(x => CardDefinition.Normalize(x.Keyword) is Morph or "Megamorph"),
            "PayKeywordCost" => purpose?.Special is { } special && special == KeywordPaid(use),
            // "To turn creatures face up": the permanent turned up fits.
            TurnFaceUp => purpose is { Special: TurnFaceUp, Activating: { } turning }
                && (use.What is not ObjectSelector { Filter: var turned } || Filters.Matches(state, (turned ?? new ObjectFilter()) with { Zone = null }, turning, controller, sourceId)),
            // "Or to gain a class level".
            "GainClassLevel" => purpose?.Ability is GainClassLevel,
            UnlockDoor => purpose?.Special == UnlockDoor,
            // "Spend this mana only on costs that contain {x}": a spell with {x} in its mana cost, or an ability with {x} in its activation cost.
            CostWithX => purpose is { Special: null } && (purpose.Spell is { } withX ? withX.Card.ManaCost.X > 0
                : purpose.Activating is { } activating && Characteristics.AbilitiesOf(state, activating).OfType<ActivatedAbility>()
                    .Any(a => Equals(a.Effect, purpose.Ability) && a.Costs.OfType<PayMana>().Any(m => m.Symbols.Any(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase))))),
            // "On costs that contain {c}": the same, asked of the colorless symbol.
            CostWithColorless => purpose is { Special: null } && (purpose.Spell is { } withColorless ? withColorless.Card.ManaCost.Colorless > 0
                : purpose.Activating is { } source && Characteristics.AbilitiesOf(state, source).OfType<ActivatedAbility>()
                    .Any(a => Equals(a.Effect, purpose.Ability) && a.Costs.OfType<PayMana>().Any(m => m.Symbols.Any(s => s.Equals("{c}", StringComparison.OrdinalIgnoreCase))))),
            "Activate" => purpose is { Special: null, Activating: { } activating }
                // "Activate equip abilities": the ability attaches its equipment.
                && (use.What is not ObjectSelector { Filter.Qualifiers: { } kinds } || kinds.Where(q => q.Vocabulary == "Keyword").All(q =>
                    q.Quality == "Equip" && purpose.Ability is Attach { Attachment: Self } && Characteristics.Of(state, activating).Subtypes.Contains("Equipment")))
                // "Activate power-up abilities": the ability's own label, on the limits written after it.
                && (use.What is not ObjectSelector { Filter.Qualifiers: { } words } || words.Where(q => q.Vocabulary == "AbilityWord").All(q => Labelled(state, activating, purpose.Ability, q.Quality)))
                && (use.What is not ObjectSelector { Filter.With: { } with } || with.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.AbilityOf) is not { To: ObjectSelector { Filter: { } of } }
                    || Filters.Matches(state, of with { Zone = null }, activating, controller, sourceId)),
            _ => false,
        };
        return restriction.Rule == "NotFor" ? !restriction.Uses.Any(Use) : restriction.Uses.Any(Use);
    }

    /// <summary>Whether the ability of <paramref name="source"/> with this effect is of the kind its limits name ("PowerUp").</summary>
    static bool Labelled(GameState state, GameObject source, Effect effect, string label)
    {
        var abilities = Characteristics.AbilitiesOf(state, source).Concat(source.Card.Abilities).ToList();
        var at = abilities.FindIndex(x => (x is ZoneAbility zoned ? zoned.Ability : x) is ActivatedAbility activated && Equals(activated.Effect, effect));
        return at >= 0 && at + 1 < abilities.Count && abilities[at + 1] is ActivationLimits limits && limits.Timings.Any(x => x.Kind == label);
    }

    /// <summary>The pool's mana that can pay for <paramref name="purpose"/>: the unrestricted, and restricted mana whose restriction allows it.</summary>
    public static ManaPool Usable(GameState state, PlayerId player, Purpose purpose)
    {
        var you = state.Player(player);
        var pool = you.Pool;
        var from = OnlyFrom(purpose);
        if (from is not null)
        {
            // Of the unrestricted mana, only as much of each type as the named sources produced (the origins count restricted
            // mana too, so what of theirs is restricted comes off first).
            var restricted = you.RestrictedList.Where(x => ProducedBy(state, from, state.Object(x.Source) ?? state.LastKnownOf(x.Source), player, purpose)).ToList();
            var origins = you.OriginList.Where(x => ProducedBy(state, from, x.Made, player, purpose)).ToList();
            int Allowed(Color? color, int has) =>
                Math.Clamp(origins.Where(x => x.Color == color).Sum(x => x.Amount) - restricted.Where(x => x.Color == color).Sum(x => x.Amount), 0, has);
            pool = pool with
            {
                Colored = Colors.All.Select(c => (Color: c, Amount: Allowed(c, pool.Of(c)))).Where(x => x.Amount > 0).ToImmutableDictionary(x => x.Color, x => x.Amount),
                Colorless = Allowed(null, pool.Colorless),
            };
        }
        foreach (var mana in you.RestrictedList)
            if (Allows(mana.Restriction, purpose, state, mana.Controller, mana.Source) && (from is null || ProducedBy(state, from, state.Object(mana.Source) ?? state.LastKnownOf(mana.Source), player, purpose)))
                pool = mana.Color is { } color ? pool.Add(color, mana.Amount) : pool.AddColorless(mana.Amount);
        return pool;
    }

    /// <summary>
    /// "Spend only mana produced by basic lands to cast this spell": what the mana paying for <paramref name="purpose"/>
    /// must have been produced by, or null when any mana will do.
    /// </summary>
    static readonly ObjectSelector _lands = new(Quantifier.All, new ObjectFilter(Kinds: [new Term("Land", "CardType")]));

    public static ObjectSelector OnlyFrom(Purpose purpose) =>
        // "The player can activate mana abilities only if they're from lands that player controls" (Game.CommandPlay).
        purpose?.Spell?.Chosen(Game.OnlyLandMana) == "true" ? _lands :
        // "Spend only mana produced by Treasures to cast it this way" (Security Rhox).
        purpose?.From ??
        (purpose?.Spell is { } spell ? CardFacts.Of(spell.Card).OnlyFrom : null);

    /// <summary>Whether <paramref name="producer"/>, as it was when it made some mana, is one of the sources <paramref name="from"/> names.</summary>
    public static bool ProducedBy(GameState state, ObjectSelector from, GameObject producer, PlayerId player, Purpose purpose) =>
        producer is not null && Filters.Matches(state, (from.Filter ?? new ObjectFilter()) with { Zone = null }, producer with { Zone = Zone.Battlefield }, player, purpose.Spell.Id);

    /// <summary>
    /// A permanent that can be tapped for mana now, with the colors it could make (null entry = colorless). Colors made by
    /// an ability that also hurts its controller ("{T}: add {u} or {b}. this land deals 1 damage to you") come after the
    /// others, so the painless ones are used where they'll do, and <see cref="Riders"/> holds what else each does.
    /// </summary>
    /// <summary>
    /// Something a payment can tap for mana: <c>Amount</c> mana of one of its <c>Options</c>, or for a source that makes
    /// different kinds at once ("add {r}{g}") exactly its <c>Mixed</c> mana.
    /// </summary>
    /// <summary>
    /// A permanent that "doesn't untap during your untap step" (Grim Monolith, Basalt Monolith): tapped, it stays so, and paying
    /// {2}{u} with it beside four untapped Mountains spent a turn's three mana for one.
    /// </summary>
    static bool StaysTapped(GameState state, ObjectId id) =>
        state.Object(id) is { } permanent && !permanent.Tapped && Characteristics.AbilitiesOf(state, permanent).OfType<StaticAbility>().Any(a => a.Effect is DoesntUntap { Objects: Self });

    /// <summary>A land with an ability that makes itself a creature (Faerie Conclave, Mishra's Factory): better left untapped to attack or block.</summary>
    static bool CreatureLand(GameState state, ObjectId id) =>
        state.Object(id) is { Card.IsLand: true } land
        && Characteristics.AbilitiesOf(state, land).OfType<ActivatedAbility>().Any(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).OfType<Animate>().Any(x => x.Objects is Self)
            // Or a land with a tap ability besides its mana (Castle Embereth's "{1}{r}{r}, {t}: creatures you control get +1/+0"):
            // tapped for a {r} spell with six Mountains untapped, the pump was gone for the turn.
            || a.Costs.Any(c => c is TapSelf) && !MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).OfType<AddMana>().Any());

    public sealed record Source(ObjectId Id, ImmutableArray<Color?> Options, int Amount = 1, bool Snow = false, bool Delve = false, ImmutableArray<(Color? Color, IReadOnlyList<Effect> Rider)> Riders = default, bool Convoke = false, ImmutableArray<Color?> Mixed = default, int LifeCost = 0, ImmutableArray<Color?> Extra = default, ImmutableArray<Effect> Spends = default, ManaCost Input = null, int AbilityIndex = -1, bool Untapped = false, int TapPain = 0, bool Animated = false, ImmutableArray<ObjectId> Tapping = default, bool Restricted = false, bool CountsObjects = false, bool ColorsOnly = false, ImmutableArray<Color?> Combines = default, int Again = 0, int Any = 0, ImmutableArray<Color> Chosen = default)
    {
        // TapPain: what its own "whenever this land becomes tapped, it deals 1 damage to you" costs (City of Brass); Animated: a creature, a land that's one now (Faerie Conclave) or one given a mana ability (a 3/3 under Enduring Vitality, tapped ahead of two untapped lands): better left to attack or block.
        // Again: how much more of the kind it's tapped for a triggered mana ability adds ("add one mana of any type that artifact token produced", Roxanne, Starfall Savant, of a token that makes any color).
        // Any: how much mana of colors chosen as they resolve the triggered mana abilities add (Fertile Ground); Chosen: those colors, where the source stands for one such choice (AddedColors.cs).
        // Combines: the colors its mana is a combination of, where they may differ ("add two mana in any combination of colors"): Combinations.
        // Untapped: its ability doesn't tap it ("put a -0/-1 counter on this creature: add {g}", Wall of Roots); AbilityIndex is that ability's, for its once-each-turn limit.
        /// <summary>A filter ("{1}, {t}: add {w}{u}", Skycloud Expanse): mana spent to make its mana, paid from the other sources.</summary>
        public bool Filter => Input is not null;

        /// <summary>What tapping it costs besides the tap ("sacrifice this artifact", "remove a mining counter"): payment uses it only when nothing else will do.</summary>
        public bool Costly => !Spends.IsDefaultOrEmpty || !Tapping.IsDefaultOrEmpty;

        /// <summary>The mana tapping this for <paramref name="color"/> makes, with what the triggered mana abilities it sets off add ("whenever enchanted land is tapped for mana, its controller adds an additional {g}").</summary>
        public IEnumerable<Color?> Made(Color? color) => (Extra.IsDefault ? Own(color) : Own(color).Concat(Extra)).Concat(Enumerable.Repeat(color, Again));

        /// <summary>The mana its own ability makes, tapped for <paramref name="color"/>; the triggered mana abilities add theirs as they resolve.</summary>
        public IEnumerable<Color?> Own(Color? color) => Mixed.IsDefault ? Enumerable.Repeat(color, Amount) : Mixed;

        /// <summary>All the mana tapping this makes.</summary>
        public int Total => Amount + Again + Any + (Extra.IsDefault ? 0 : Extra.Length);


        /// <summary>What else tapping this for <paramref name="color"/> does, or null when it only makes mana.</summary>
        public IReadOnlyList<Effect> RiderFor(Color? color) => Riders.IsDefault ? null : Riders.FirstOrDefault(x => x.Color == color).Rider;
    }

    /// <summary>Whether payment taps for this ability's mana as a cost needs it, so activating it alone only floats mana: it only taps, and only adds mana of set kinds (perhaps hurting its controller too).</summary>
    /// <summary>"Add one mana of any color among legendary creatures and planeswalkers you control."</summary>
    public const string AnyColorAmong = "AnyColorAmong";

    /// <summary>"Add one mana of any of the exiled card's colors": the colors of the cards exiled with the permanent as it now is.</summary>
    public const string ExiledCardsColors = "ExiledCardsColors";

    /// <summary>
    /// "Add one mana of any color in your commander's color identity." The engine has no commander, and a player without
    /// one gets no mana from this.
    /// </summary>
    public const string CommanderColorIdentity = "CommanderColorIdentity";

    /// <summary>"Add one mana of any of this creature's colors": the colors the ability's source has now.</summary>
    public const string ItsColors = "ItsColors";

    /// <summary>The colors a mana ability may choose among when they depend on the game: among permanents, of the cards exiled with its source, of a commander, of the source itself.</summary>
    public static IEnumerable<Color> ColorsOf(GameState state, GameObject source, ManaChoice choice) =>
        choice switch
        {
            { Choice: AnyColorAmong, Producer: ObjectSelector among } => ColorsAmong(state, source, among),
            { Choice: CouldProduce or ColorCouldProduce, Producer: ObjectSelector producers } => CouldProduceKinds(state, source, producers).OfType<Color>(),
            { Choice: ItsColors } => Characteristics.Of(state, source).Colors.OrderBy(x => x),
            { Choice: ExiledCardsColors } => ExileLinks.Of(state, source.Id)
                .Select(x => state.Object(x.Card)).Where(x => x is { Zone: Zone.Exile })
                .SelectMany(x => Characteristics.Of(state, x).Colors).Distinct().OrderBy(x => x),
            _ => [],
        };

    /// <summary>The kinds of mana such an ability may choose among: its <see cref="ColorsOf"/>, and colorless (null) where it's any type a land could produce and one makes that (106.7).</summary>
    public static IEnumerable<Color?> KindsOf(GameState state, GameObject source, ManaChoice choice) =>
        choice is { Choice: CouldProduce, Producer: ObjectSelector producers } ? CouldProduceKinds(state, source, producers) : ColorsOf(state, source, choice).Select(x => (Color?)x);

    /// <summary>
    /// A triggered mana ability (605.1b): "whenever a land is tapped for mana, …adds an additional {g}", "… one mana of any type that land
    /// produced". It triggers on a mana ability and only adds mana, so it resolves at once, not on the stack (605.4a).
    /// </summary>
    static readonly string[] _graveyardKeywords = ["Flashback", "Escape", "Unearth", "Embalm", "Eternalize", "Retrace", "JumpStart", "Disturb", "Scavenge", "Dredge", "Encore", "Harmonize", "Aftermath", "Mayhem"];

    /// <summary>Whether a card in a graveyard can be used from there: cast, activated or returned by its own text.</summary>
    static bool WorksFromTheGraveyard(GameState state, ObjectId id) =>
        state.Object(id) is { } card && (card.Card.Keywords.Any(k => _graveyardKeywords.Contains(k)) || card.Card.Abilities.Any(a => a is ZoneAbility { Zone: Zone.Graveyard }));

    public static bool IsManaTrigger(TriggeredAbility ability) =>
        ability is { Trigger: ObjectEvent { Events: var events }, Effect: var effect } && events.Any(x => x is "IsTappedForMana" or Triggers.AddsManaOfTheChosenColor or Triggers.IsTappedForColorlessMana)
        && Game.IsManaEffect(effect) && !TargetSlots.Of([effect]).Any();

    /// <summary>Whether anything in play may trigger as a permanent is tapped for mana, and add more.</summary>
    static bool TriggersOnMana(GameState state) =>
        state.Battlefield.Any(x => Game.IsRoom(x) ? Game.PrintedAbilities(x).Any(a => a is TriggeredAbility t && IsManaTrigger(t)) : CardFacts.Of(x.Card).AddsMana)
        || state.DelayedTriggers.Any(x => IsManaTrigger(new TriggeredAbility(x.When, x.Effect)));

    /// <summary>The mana a triggered mana ability adds, as it says it: "adds one mana …, and this enchantment deals 1 damage to the player" its first part, "its controller adds" what that player adds.</summary>
    static AddMana ManaOf(Effect effect) => effect switch
    {
        AddMana add => add,
        PlayerDoes { Effect: var inner } => ManaOf(inner),
        Sequence { Steps: [var first, ..] } => ManaOf(first),
        _ => null,
    };

    /// <summary>
    /// The mana the triggered mana abilities add when <paramref name="player"/> taps <paramref name="tapped"/> for one of <paramref name="kinds"/>,
    /// where it's known before they resolve: mana of set kinds, of the color chosen for their source, of the kind the permanent made where
    /// it makes only one; how much is of whichever kind it is tapped for where it makes one of several; and how much is of a color chosen as they resolve.
    /// </summary>
    static (ImmutableArray<Color?> Extra, int Again, int Any) TriggeredExtra(GameState state, GameObject tapped, PlayerId player, List<Color?> kinds, bool together, Purpose purpose, ref bool forPurpose)
    {
        var (again, any) = (0, 0);
        var after = Reducer.Apply(state, new Tapped(tapped.Id));
        List<Color?> extra = [];
        // The mana it makes, where it makes one kind ("whenever a basic land is tapped for mana of the chosen color").
        GameEvent[] events = kinds.Count == 1 ? [new TappedForMana(tapped.Id, player), new ManaAdded(player, kinds[0], 1, tapped.Id)] : [new TappedForMana(tapped.Id, player)];
        HashSet<(ObjectId, TriggeredAbility)> fired = [];
        foreach (var trigger in events.SelectMany(x => Triggers.For(x, after, state)))
        {
            if (!fired.Add((trigger.Source.Id, trigger.Ability)))
                continue;
            if (!IsManaTrigger(trigger.Ability))
                continue;
            var ctx = AsItTriggers(after, player, trigger.Source.Id, trigger.Ability, tapped.Id);
            // "Whenever you tap a land for mana while you're the monarch" (Regal Behemoth).
            if (trigger.Ability.If is { } condition && Conditions.Evaluate(condition, ctx) != true)
                continue;
            // "If that island is snow, … instead": which of the two it is.
            var effect = trigger.Ability.Effect is Conditional { Then: { } then, Else: var otherwise } which
                ? Conditions.Evaluate(which.If, ctx) == true ? then : otherwise
                : trigger.Ability.Effect;
            // "An additional {g} for each elf on the battlefield" (Elvish Guidance).
            var times = 1;
            if (effect is ForEachOf { Effect: AddMana forEach, Count: { } each })
                (effect, times) = (forEach, Quantities.Evaluate(each, ctx) ?? 0);
            if (times < 1 || ManaOf(effect) is not { Options: [var option] })
                continue;
            // "Spend this mana only to pay cumulative upkeep costs": counted on for those alone.
            if (effect is Sequence { Steps: [_, ManaRestriction only] })
            {
                forPurpose = true;
                if (!Allows(only, purpose, state, player, trigger.Source.Id))
                    continue;
            }
            switch (option)
            {
                case ManaAmount { Count: null, Symbols: var symbols } when symbols.All(x => x.Length == 3 && "wubrgc".Contains(char.ToLowerInvariant(x[1]))):
                    for (var n = 0; n < times; n++)
                        extra.AddRange(symbols.Select(x => x.Equals("{c}", StringComparison.OrdinalIgnoreCase) ? null : Colors.OfSymbol(x.Trim('{', '}'))));
                    break;
                case ManaChoice { Choice: "TheChosenColor", Count: Fixed { Value: var n } } when Colors.OfName(trigger.Source.Chosen("Color")) is { } chosen:
                    extra.AddRange(Enumerable.Repeat((Color?)chosen, n * times));
                    break;
                case ManaChoice { Choice: "AnyTypeProduced", Count: Fixed { Value: var n } } when kinds.Count == 1:
                    extra.AddRange(Enumerable.Repeat(kinds[0], n * times));
                    break;
                case ManaChoice { Choice: "AnyTypeProduced", Count: Fixed { Value: var n } } when !together:
                    again += n * times;
                    break;
                case ManaChoice { Choice: "AnyColor", Count: Fixed { Value: 1 }, Among: null }:
                    any += times;
                    break;
                case ManaChoice { Choice: "AnyCombination", Count: Fixed { Value: var n }, Among: null, Producer: null }:
                    any += n * times;
                    break;
            }
        }
        return (extra.Count > 0 ? [.. extra] : default, again, any);
    }

    /// <summary>Whether the colors of a mana choice are read from the game as the mana is made (ColorsOf).</summary>
    public static bool ColorsFromTheGame(ManaChoice choice) =>
        choice is { Choice: AnyColorAmong or CouldProduce or ColorCouldProduce, Producer: ObjectSelector } or { Choice: ExiledCardsColors or CommanderColorIdentity or ItsColors };

    /// <summary>"Add one mana of any type that a land you control could produce" (Reflecting Pool), "… any color …" (Exotic Orchard's kin).</summary>
    public const string CouldProduce = "AnyTypeCouldProduce", ColorCouldProduce = "AnyColorCouldProduce";

    /// <summary>
    /// The kinds of mana (null for colorless, last) the permanents a could-produce choice names could make, other than the source. What another such
    /// source could make is asked of it in turn: their Exotic Orchard makes {G} for your Forest, and so yours does for it, while two Reflecting
    /// Pools alone make nothing. Those that look at each other are asked again until none has more to add.
    /// </summary>
    static IEnumerable<Color?> CouldProduceKinds(GameState state, GameObject source, ObjectSelector producers)
    {
        var key = (source.Id, System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(producers));
        if (_producing is { } asked)
        {
            if (asked.InThisPass.Add(key))
                asked.Found[key] = Of();
            else
                asked.Circular = true;
            return asked.Found.GetValueOrDefault(key) ?? [];
        }
        var pass = _producing = new Producing();
        try
        {
            while (true)
            {
                var known = pass.Found.Values.Sum(x => x.Count);
                pass.InThisPass.Clear();
                pass.InThisPass.Add(key);
                pass.Found[key] = Of();
                if (!pass.Circular || pass.Found.Values.Sum(x => x.Count) == known)
                    return pass.Found[key];
            }
        }
        finally
        {
            _producing = null;
        }

        List<Color?> Of() =>
            state.Battlefield.Where(x => x.Id != source.Id && (producers.Filter is null || Filters.Matches(state, producers.Filter with { Zone = null }, x, source.Controller, source.Id)))
                .SelectMany(x => Produces(state, x)).Distinct().OrderBy(x => x is null).ThenBy(x => x).ToList();
    }

    /// <summary>What each could-produce source asked about on the way has been found to make, which of them were asked in this pass, and whether one was come back to.</summary>
    sealed class Producing
    {
        public Dictionary<(ObjectId, int), List<Color?>> Found { get; } = [];
        public HashSet<(ObjectId, int)> InThisPass { get; } = [];
        public bool Circular { get; set; }
    }

    [ThreadStatic]
    static Producing _producing;

    /// <summary>The colors among the permanents <paramref name="among"/> names, from <paramref name="source"/>'s side.</summary>
    public static IEnumerable<Color> ColorsAmong(GameState state, GameObject source, ObjectSelector among) =>
        // "Add one mana of any color among legendary creature cards in your graveyard" (The Grey Havens): the cards in that zone.
        among.Filter?.Zone is { Zone: not "Battlefield" }
            ? Quantities.ColorsAmong(among with { Quantifier = Quantifier.All }, EffectContext.Snapshot(state, source.Controller, source.Id))
            : state.Battlefield.Where(x => among.Filter is null || Filters.Matches(state, among.Filter with { Zone = null }, x, source.Controller, source.Id))
            .SelectMany(x => Characteristics.Of(state, x).Colors).Distinct().OrderBy(x => x);

    /// <summary>What "choose a player. That player adds one mana of any color they choose" (Spectral Searchlight) has the chosen player add; null for any other effect.</summary>
    public static AddMana ForAPlayerChosen(Effect effect) =>
        effect is Sequence { Steps: [ChooseEffect { Kinds: [nameof(ObjectKind.Player)] }, PlayerDoes { Player: Reference, Effect: AddMana theirs }] } ? theirs : null;

    public static bool PaysAutomatically(ActivatedAbility ability)
    {
        if (!ability.Costs.All(x => x is TapSelf))
            return false;
        var effect = ability.Effect is LetVariable { Effect: AddMana inner } ? inner : ability.Effect;
        if (effect is Sequence { Steps: [AddMana restricted, ManaRestriction] })
            effect = restricted;
        if (effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is AddMana first && steps.Skip(1).All(IsPain))
            effect = first;
        return effect is AddMana add && add.Options.All(x => x is ManaAmount { Count: null } or ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" or "TheChosenColor" } or ManaChoice { Choice: AnyColorAmong or CouldProduce or ColorCouldProduce, Producer: ObjectSelector, Count: null or Fixed { Value: 1 } } or ManaChoice { Choice: ExiledCardsColors or CommanderColorIdentity or ItsColors, Count: null or Fixed { Value: 1 } });
    }

    /// <summary>The most life a painful mana ability's harm costs, of those its riders do (1 where it isn't a fixed amount).</summary>
    static int Hurt(ImmutableArray<(Color? Color, IReadOnlyList<Effect> Rider)> riders) =>
        riders.Max(r => r.Rider.Sum(e => e switch
        {
            DealDamage damage => damage.Portions.Sum(x => x.Amount is Fixed { Value: var v } ? v : 1),
            LoseLife { Amount: Fixed { Value: var lost } } => lost,
            LoseLife => 1,
            PutCounters { Objects: PlayerSelector } => 1,
            _ => 0,
        }));

    /// <summary>An effect a mana ability may have besides the mana for payment to use it: harm to its own controller alone, done as it's tapped, or a trigger it sets off.</summary>
    static bool IsPain(Effect effect) =>
        effect switch
        {
            DealDamage damage => damage.Portions.All(x => x.To is PlayerSelector { Kind: PlayerKind.You }),
            LoseLife lose => lose.Player is PlayerSelector { Kind: PlayerKind.You },
            // "{t}: add three mana of any one color. You get two rad counters" (Harold and Bob, First Numens).
            PutCounters { Objects: PlayerSelector { Kind: PlayerKind.You }, Counters.Kind: "rad" or "poison" } => true,
            // "{t}: add {b} or {r}. This land doesn't untap during your next untap step."
            DoesntUntap { Objects: null or Self, Step.Next: true, If: null } => true,
            // "During your next untap step, … return this land to its owner's hand" (Undiscovered Paradise).
            Delayed { Effect: ChangeZone { Objects: Self, To.Zone: "Hand" } } => true,
            // "{t}: add {c}. When you do, mill two cards" (Shaun & Rebecca, Agents): a trigger of its own (Game.WithTheMana).
            WhenDone { If: null } => true,
            _ => false,
        };

    /// <summary>
    /// The standing changes to what <paramref name="tapped"/> produces when <paramref name="tapper"/> taps it for mana:
    /// "if a land is tapped for mana, it produces {b} instead of any other type and amount", "if you tap a permanent for
    /// mana, it produces twice as much of that mana instead".
    /// </summary>
    public static IReadOnlyList<ManaProductionChange> ProductionChanges(GameState state, GameObject tapped, PlayerId tapper)
    {
        if (!AnyProductionChange(state))
            return [];
        List<ManaProductionChange> found = [];
        bool Applies(ManaProductionChange change, GameObject source) =>
            change.Tapped is not null && Characteristics.Covers(state, change.Tapped, source, tapped)
            && (change.By is null || Resolver.Players(state, change.By, source.Controller, source.Id).Contains(tapper));
        // "Until end of turn, if you tap a land you control for mana, it produces {u} instead of any other type": a change an
        // effect holds for a time, judged from the side of the player it was made for, whether or not its card is still around.
        var held = state.Temporary.Where(x => x.Standing && x.Abilities is { Count: > 0 } && x.Abilities.Any(a => a is StaticAbility { Effect: ManaProductionChange })).ToList();
        var heldChanges = held.SelectMany(x => x.Abilities).OfType<StaticAbility>().Select(x => x.Effect).ToHashSet(ReferenceEqualityComparer.Instance);
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is ManaProductionChange change && !heldChanges.Contains(change) && Applies(change, source) && WithChosen(change, source) is { } stated)
                found.Add(stated);
        foreach (var lasting in held)
            if (lasting.ActiveIn(state) && (state.Object(lasting.Target) ?? state.LastKnownOf(lasting.Target)) is { } holder)
                foreach (var ability in lasting.Abilities.OfType<StaticAbility>())
                    if (ability.Effect is ManaProductionChange change && Applies(change, holder with { Controller = lasting.WhileController ?? holder.Controller }) && WithChosen(change, holder) is { } stated)
                        found.Add(stated);
        return found;
    }

    /// <summary>
    /// Mana <paramref name="added"/> as a player's standing rule has it instead ("until end of turn, spells and abilities you control that
    /// would add colored mana instead add that much white mana"): a held change with no permanent tapped, for mana that player adds.
    /// </summary>
    public static ManaAdded AddedInstead(GameState state, ManaAdded added)
    {
        foreach (var lasting in state.Temporary)
        {
            if (!lasting.Standing || lasting.Abilities is not { Count: > 0 } abilities || !lasting.ActiveIn(state))
                continue;
            foreach (var ability in abilities)
            {
                if (ability is not StaticAbility { Effect: ManaProductionChange { Tapped: null, By: { } by, Of: { } of, Instead: { } instead } })
                    continue;
                var whose = lasting.WhileController ?? (state.Object(lasting.Target) ?? state.LastKnownOf(lasting.Target))?.Controller;
                if (whose is not { } holder || !Resolver.Players(state, by, holder, lasting.Target).Contains(added.Player))
                    continue;
                var replaced = of == "Color" ? added.Color is not null : added.Color == Colors.OfSymbol(of.Trim('{', '}'));
                if (replaced)
                    added = added with { Color = instead.Equals("{c}", StringComparison.OrdinalIgnoreCase) ? null : Colors.OfSymbol(instead.Trim('{', '}')) };
            }
        }
        return added;
    }

    /// <summary>
    /// "Produce mana of the chosen color": the change with the color chosen for <paramref name="source"/> in place, or null
    /// when none was chosen; any other change as it is.
    /// </summary>
    public static ManaProductionChange WithChosen(ManaProductionChange change, GameObject source) =>
        change.Instead != "TheChosenColor" ? change
        : Colors.OfName(source?.Chosen("Color")) is { } color ? change with { Instead = "{" + "wubrg"[Array.IndexOf(Colors.All, color)] + "}" } : null;

    /// <summary>Whether any change to what permanents tapped for mana produce is in force: a permanent's static ability, or one an effect gave or holds for a time.</summary>
    static bool AnyProductionChange(GameState state) =>
        state.Battlefield.Any(x => Game.IsRoom(x) ? Game.PrintedAbilities(x).Any(a => a is StaticAbility { Effect: ManaProductionChange }) : CardFacts.Of(x.Card).ChangesMana)
        || state.Temporary.Any(x => x.Abilities is { Count: > 0 } && x.Abilities.Any(a => a is StaticAbility { Effect: ManaProductionChange }));

    /// <summary>
    /// What a permanent makes under <paramref name="changes"/>: the colors it may be tapped for, how much, and the fixed
    /// mix where it makes several kinds at once. A change of type comes first, then the multiples.
    /// </summary>
    public static (List<Color?> Options, int Amount, List<Color?> Mixed) Changed(IReadOnlyList<ManaProductionChange> changes, List<Color?> options, int amount, List<Color?> mixed)
    {
        var typed = changes.Where(x => x.Instead is not null).ToList();
        // "Plains produce {r}, islands produce {g}" on a land that's both: whoever taps it picks the order the changes apply
        // in (rule 616.1), so the one applied last decides; it may make what any of them would, where they agree on amount.
        if (typed.Count > 1)
        {
            var orders = Enumerable.Range(0, typed.Count).Select(last => Typed(typed.Where((_, i) => i != last).Append(typed[last]), options, amount, mixed)).ToList();
            (options, amount, mixed) = orders.All(x => x.Mixed is null) && orders.Select(x => x.Amount).Distinct().Count() == 1
                ? (orders.SelectMany(x => x.Options).Distinct().ToList(), orders[0].Amount, null)
                : Typed(typed, options, amount, mixed);
        }
        else
            (options, amount, mixed) = Typed(typed, options, amount, mixed);
        foreach (var change in changes.Where(x => x.Instead is null && x.Times > 1))
        {
            amount *= change.Times;
            mixed = mixed is null ? null : Enumerable.Repeat(mixed, change.Times).SelectMany(x => x).ToList();
        }
        return (options, amount, mixed);
    }

    /// <summary>What a permanent makes once <paramref name="typed"/>, changes of the type it produces, apply in this order.</summary>
    static (List<Color?> Options, int Amount, List<Color?> Mixed) Typed(IEnumerable<ManaProductionChange> typed, List<Color?> options, int amount, List<Color?> mixed)
    {
        foreach (var change in typed)
        {
            var made = mixed?.Count ?? amount;
            // "Tapped for two or more mana."
            if (change.AtLeast is Fixed { Value: var least } && made < least)
                continue;
            // "Instead of any other color" leaves colorless mana as it is; "instead of white mana", the other types.
            if (change.Of is { } of)
            {
                Color? into = change.Instead == "Colorless" ? null : Colors.OfSymbol(change.Instead.Trim('{', '}'));
                Color? Replaced(Color? kind) => (of == "Color" ? kind is not null : kind == Colors.OfSymbol(of.Trim('{', '}')) && (kind is not null || of.Equals("{c}", StringComparison.OrdinalIgnoreCase))) ? into : kind;
                options = options.Select(Replaced).Distinct().ToList();
                mixed = mixed?.Select(Replaced).ToList();
                continue;
            }
            options = change.Instead switch
            {
                "ChosenColor" => Colors.All.Select(x => (Color?)x).ToList(),
                "Colorless" => [null],
                var symbol => [Colors.OfSymbol(symbol.Trim('{', '}'))],
            };
            amount = change.AndAmount ? 1 : made;
            mixed = null;
        }
        return (options, amount, mixed);
    }

    /// <summary>Whether a production change is one the engine reads: a type it knows, an amount threshold stated as a number.</summary>
    public static bool ProductionRead(ManaProductionChange change) =>
        // "Spells and abilities you control that would add colored mana instead add that much white mana": mana a player adds, by any
        // means (AddedInstead), one kind for another.
        change is { Tapped: null, By: PlayerSelector, AtLeast: null, Times: 1, AndAmount: false, Of: "Color" or ['{', _, '}'], Instead: ['{', _, '}'] } && IsSymbol(change.Of is "Color" ? "{w}" : change.Of) && IsSymbol(change.Instead) ||
        change.Tapped is ObjectSelector or Self && change.AtLeast is null or Fixed && change.By is null or PlayerSelector
        && (change.Instead is null ? change.Times > 1 && change.Of is null : change.Instead is "ChosenColor" or "Colorless" or "TheChosenColor" || IsSymbol(change.Instead))
        // "Instead of any other color", "instead of white mana": into one kind of mana.
        && (change.Of is null || change.Of == "Color" || IsSymbol(change.Of)) && (change.Of is null || change.Instead is not "ChosenColor");

    static bool IsSymbol(string symbol) => symbol.Length == 3 && symbol[0] == '{' && symbol[2] == '}' && "wubrgc".Contains(char.ToLowerInvariant(symbol[1]));

    /// <summary>
    /// Whether a standing rule lets <paramref name="player"/> spend mana from snow sources as though it were mana of any color to
    /// cast <paramref name="spell"/> ("… to cast those spells", the ones it names, judged as cast and where the card is now).
    /// </summary>
    static bool SnowAsAnyColor(GameState state, PlayerId player, GameObject spell)
    {
        foreach (var source in state.Battlefield.Where(x => x.Controller == player && !x.FaceDown && x.Card.Abilities.Count > 0))
            foreach (var ability in Characteristics.Of(state, source) is { Facts.SpendsSnow: true } traits ? traits.Abilities.OfType<StaticAbility>() : [])
                if (ability.Effect is SpendManaAsThough { Spent: "Snow", AsThough: "Color", For: { Count: > 0 } purposes }
                    && purposes.Any(x => x is { Verb: "Cast", What: ObjectSelector { Filter: var filter } } && new[] { spell, state.Object(spell.Id) }.Any(named => named is not null
                        && Filters.Matches(state, (filter ?? new ObjectFilter()) with { Zone = null }, named, source.Controller, source.Id))))
                    return true;
        return false;
    }

    public static ImmutableList<Source> Sources(GameState state, PlayerId player, bool convoke = false, Purpose purpose = null, bool spending = false)
    {
        List<Source> sources = [];
        // "This turn, that player can't cast spells or activate abilities" (Sen Triplets): mana abilities among them.
        if (state.PlayRestrictionList.Any(x => x.Player == player && x.Abilities is AbilitiesOf { Sources: null, NonMana: false }))
            return [];
        var snowAsAny = purpose?.Spell is { } casting && SnowAsAnyColor(state, player, casting);
        var colorlessAsAny = purpose?.Spell is { } colored && state.PermissionList.Any(x => x.ColorlessAsAny && x.Card == colored.Id && x.Player == player);

        // "You may tap lands you don't control for mana. Spend this mana only to cast spells" (Piracy).
        var piracy = purpose?.Spell is not null && state.PlayRestrictionList.Any(x => x.Player == player && x.Verb == Game.TapsOthersLandsRule);

        // What the permanents make, unless what it's for has a say in it, is the same for every cost asked about in this state.
        var special = snowAsAny || colorlessAsAny || piracy;
        var known = special ? null : state.Answers.TappedBy(player);
        var forPurpose = false;
#if VERIFY_QUIET
        var kept = known;
        known = null;
#endif
        if (known is not null)
            sources.AddRange(known);
        var changing = known is null && AnyProductionChange(state);
        // "Until end of turn, whenever a player taps an island for mana, that player adds an additional {u}": a delayed one too.
        var manaTriggers = known is null && TriggersOnMana(state);
        foreach (var obj in known is not null ? [] : state.Battlefield.Where(x => (x.Controller == player || piracy && Characteristics.Of(state, x).Types.Contains("Land")) && !x.Tapped))
        {
            var traits = Characteristics.Of(state, obj);
            if (traits.IsCreature && obj.EnteredThisTurn && !traits.HasKeyword("Haste") && !traits.Cant("ActivateAsThoughHaste"))
                continue;
            if (traits.Cant("Activate") || traits.Cant("ActivateTapCost"))
                continue;

            List<Color?> options = [];
            List<(Color?, IReadOnlyList<Effect>)> painful = [];
            var amount = 1;
            // Mana only some spells may spend, and this one may (Smokebraider's, for an Elemental): spent before mana any spell could,
            // unless that taps a creature for a single mana (Creeping Peeper waits for the lands, to stay free to attack).
            var restrictedFits = false;
            var colorsOnly = false;
            List<Color?> mixed = null, combines = null;
            // The most mana of each color one ability makes: a Forest enchanted by Old-Growth Troll ("{t}: add {g}{g}") with Urborg
            // makes {g}{g} or {b}, never {b}{b} (the larger amount was taken for every color, and Search tapped it for {b}{b}).
            var amountOf = new Dictionary<Color, int>();

            // A basic land type's mana ability, unless it lost all its abilities.
            // (In the colors' order, not the set's, which is another in every process: of two lands of every type, either had been tapped.)
            if (!traits.NoIntrinsicMana)
                foreach (var color in Colors.All)
                    if (traits.Subtypes.Contains(Colors.BasicLandTypeOf(color)))
                        options.Add(color);

            for (var index = 0; index < traits.Abilities.Count; index++)
            {
                if (traits.Abilities[index] is not ActivatedAbility ability)
                    continue;
                // "{t}, pay 1 life: add {b}" beside "{t}: add {c}" (Ifnir Deadlands): the life is paid with the tap, as a pain
                // land's damage is dealt (the land was a plain {c} source only, and Fatal Push was never castable with it).
                // (Quoted, in what a permanent gives, the life is a cost by itself: Lithoform Blight.)
                var lifePaid = ability.Costs is [TapSelf, var besides] && (besides is ActionCost { Action: PayCost { Cost: var inAction } } ? inAction : besides) is PayLife { Amount: Fixed { Value: > 0 and var paidLife } } ? paidLife : 0;
                if (!ability.Costs.All(x => x is TapSelf) && lifePaid == 0)
                    continue;
                if (lifePaid > 0 && (state.Player(player).Life < lifePaid || !CanPayLife(state, player, lifePaid)))
                    continue;
                // "Add x mana of any one color, where x is this creature's power" (Kami of Whispered Hopes, Wirewood Channeler): as many as that is now; none, and it isn't a source.
                var effect = ability.Effect;
                // "Max speed — {t}: add {c}{c}" (Muraganda Raceway, Endrider Catalyzer), "solved — …": its mana, once that is so.
                if (effect is Conditional { If: AtMaxSpeed or IsSolved, Then: var behind, Else: null } gated)
                {
                    if (Conditions.Evaluate(gated.If, EffectContext.Snapshot(state, player, obj.Id)) != true)
                        continue;
                    effect = behind;
                }
                if (effect is LetVariable { Effect: AddMana inner } defined)
                {
                    if (Quantities.Evaluate(defined.Definition, EffectContext.Snapshot(state, player, obj.Id)) is not { } x || x <= 0)
                        continue;
                    effect = inner with { Options = [.. inner.Options.Select(o => o is ManaChoice { Count: Variable { Name: var named } } choosing && named == defined.Name ? choosing with { Count = new Fixed(x) } : o)] };
                }
                // "Add {g} for each creature you control" (Gaea's Cradle): that many, as it is now; none, and it isn't a source.
                if (effect is ForEachOf { Effect: AddMana { Options: [ManaAmount { Count: null } each] } per, Count: var times })
                {
                    if (Quantities.Evaluate(times, EffectContext.Snapshot(state, player, obj.Id)) is not { } n || n <= 0)
                        continue;
                    effect = per with { Options = [each with { Symbols = [.. Enumerable.Repeat(each.Symbols, n).SelectMany(x => x)] }] };
                }
                // "For each color among permanents you control, add one mana of that color" (Bloom Tender, Faeburrow Elder): those colors together.
                if (effect is ForEachOf { Count: DistinctCount { Aspect: "Color" or "Colors", Among: { } among }, Effect: AddMana { Options: [ManaChoice { Choice: "ThatColor", Count: null or Fixed { Value: 1 } }] } ofEach })
                {
                    if (Quantities.ColorsAmong(among, EffectContext.Snapshot(state, player, obj.Id)).ToList() is not { Count: > 0 } there)
                        continue;
                    effect = ofEach with { Options = [new ManaAmount([.. there.Select(x => $"{{{ManaCost.Symbol(x)}}}")])] };
                }
                // "Add {c}. If you control an urza's mine and an urza's power-plant, add {c}{c}{c} instead" (Urza's Tower): the mana
                // the condition gives now.
                if (effect is Sequence { Steps: [AddMana baseMana, Conditional { Then: Instead { Effect: AddMana insteadMana } } cond] })
                    effect = Conditions.Evaluate(cond.If, EffectContext.Snapshot(state, player, obj.Id)) == true ? insteadMana : baseMana;
                if ((effect is Sequence { Steps: [Conditional single] } ? single : effect) is Conditional { Then: AddMana then, Else: AddMana otherwise } choice)
                    effect = Conditions.Evaluate(choice.If, EffectContext.Snapshot(state, player, obj.Id)) == true ? then : otherwise;
                // "Add {u}. Spend this mana only to …" written as one ability: its mana, where the restriction allows.
                if (effect is Sequence { Steps: [AddMana restricted, ManaRestriction within] })
                {
                    forPurpose = true;
                    if (!Allows(within, purpose, state, obj))
                        continue;
                    restrictedFits = purpose is not null;
                    effect = restricted;
                }
                // "A player of your choice adds {c}" (Victory Chimes): its controller, paying with it; for the other player it's activated by hand.
                effect = ForAPlayerChosen(effect) ?? effect;
                IReadOnlyList<Effect> rider = null;
                // (What it does to the spell the mana is spent on, "if that mana is spent on a creature spell, …", goes with it the same way.)
                // (And what it sets up for later, "an opponent gains control of this land at the beginning of the next end step"
                // (Rainbow Vale): a cost of the mana, so it's tapped after the sources without one.)
                // (And what comes with the mana: "you gain 1 life" (Pristine Talisman, The Great Henge), "put a depletion counter on
                // this land" (Land Cap, Lava Tubes), a nest or stash counter: sources payment never tapped.)
                if (effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is AddMana first && steps.Skip(1).All(x => IsPain(x) || x is ManaSpentRider or Delayed
                    or GainLife { Player: PlayerSelector { Kind: PlayerKind.You } } or PutCounters { Objects: Self }))
                    (effect, rider) = (first, steps.Skip(1).ToList());
                if (effect is not AddMana add)
                    continue;
                if (lifePaid > 0)
                    rider = [.. rider ?? Array.Empty<Effect>(), new LoseLife(new PlayerSelector(PlayerKind.You), new Fixed(lifePaid))];
                List<Color?> made = rider is null ? options : [];
                // "Spend this mana only to …" follows the mana ability it restricts; "activate only if …" (Shrine of the
                // Forsaken Gods) may follow that restriction too.
                var after = index + 1;
                if (after < traits.Abilities.Count && traits.Abilities[after] is StaticAbility { Effect: ManaRestriction restriction })
                {
                    forPurpose = true;
                    if (!Allows(restriction, purpose, state, obj))
                        continue;
                    restrictedFits = purpose is not null;
                    colorsOnly = ColorsOnly(restriction);
                    after++;
                }
                if (after < traits.Abilities.Count && traits.Abilities[after] is ActivationLimits { Timings: var manaTimings }
                    && manaTimings.Any(t => t.Kind == "If" && t.If is { } manaIf && Conditions.Evaluate(manaIf, EffectContext.Snapshot(state, obj.Controller, obj.Id)) != true))
                    continue;
                var amountBefore = amount;
                var madeBefore = made.Count;
                amount = 1;
                foreach (var option in add.Options)
                    switch (option)
                    {
                        case ManaAmount { Count: null } mana:
                        {
                            var colors = mana.Symbols.Select(SymbolColor).ToList();
                            if (colors.All(x => x.Known))
                            {
                                var kinds = colors.Select(x => x.Color).Distinct().Count();
                                if (kinds == 1)
                                {
                                    amount = Math.Max(amount, colors.Count);
                                    made.Add(colors[0].Color);
                                }
                                // "Add {r}{g}": both, whichever it's tapped for.
                                else if (rider is null)
                                    mixed ??= colors.Select(x => x.Color).ToList();
                            }
                            break;
                        }
                        // "Add an amount of {g} equal to this creature's power" (Viridian Joiner), "equal to your devotion to green"
                        // (Karametra's Acolyte): as many as that is now.
                        case ManaAmount { Count: { } count, Symbols: [var symbol] } when SymbolColor(symbol) is { Known: true } one
                            && Quantities.Evaluate(count, EffectContext.Snapshot(state, player, obj.Id)) is > 0 and var many:
                            amount = Math.Max(amount, many);
                            made.Add(one.Color);
                            break;
                        case ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" } any:
                            made.AddRange(AmongColors(any).Select(x => (Color?)x));
                            // "Add two mana of any one color."
                            // (And "add two mana in any combination of colors": Shaman of Forgotten Ways paid one.)
                            if (any is { Choice: "AnyOneColor" or "AnyCombination", Count: Fixed { Value: > 1 } several })
                            {
                                amount = Math.Max(amount, several.Value);
                                if (any.Choice == "AnyCombination")
                                    combines = [.. AmongColors(any)];
                            }
                            break;
                        case ManaChoice fromTheGame when ColorsFromTheGame(fromTheGame):
                            made.AddRange(KindsOf(state, obj, fromTheGame));
                            // "Add three mana of that type instead" (Incubation Druid).
                            if (fromTheGame.Count is Fixed { Value: > 1 } ofThatType)
                                amount = Math.Max(amount, ofThatType.Value);
                            break;
                        case ManaChoice { Choice: "TheChosenColor" } when Colors.OfName(obj.Chosen("Color")) is { } chosen:
                            made.Add(chosen);
                            // "Add four mana of the chosen color" (Throne of Eldraine).
                            if (option is ManaChoice { Count: Fixed { Value: > 1 } ofTheChosen })
                                amount = Math.Max(amount, ofTheChosen.Value);
                            break;
                        case ManaChoice { Choice: "TheChosenColor" } when obj.Chosen("Color") == Game.ColorlessNoted:
                            made.Add(null);
                            break;
                    }
                foreach (var color in made.Skip(madeBefore))
                    if (color is { } madeColor)
                        amountOf[madeColor] = Math.Max(amountOf.GetValueOrDefault(madeColor), amount);
                amount = Math.Max(amountBefore, amount);
                if (rider is not null)
                    painful.AddRange(made.Select(c => (c, rider)));
            }

            // Painful colors only where no painless ability makes them, after the painless ones.
            var painless = options.ToHashSet();
            var riders = painful.Where(x => !painless.Contains(x.Item1)).DistinctBy(x => x.Item1).ToImmutableArray();
            // Nor where the pain would kill the payer, as for City of Brass below (Search at 1 life paying {r}{r} with two
            // Shivan Reefs to copy Chain Lightning).
            if (riders.Length > 0 && Hurt(riders) >= state.Player(player).Life)
                riders = [];
            options.AddRange(riders.Select(x => x.Item1));

            // Colors no one ability makes as much of as the most any does are a source of their own, tapped for their smaller
            // amount (never with the larger one: Assign takes one tapping source of a permanent).
            List<Color?> fewer = null;
            var fewerAmount = 1;
            if (amount > 1 && mixed is null && options.Any(x => x is { } c && amountOf.GetValueOrDefault(c, 1) < amount))
            {
                fewer = options.Where(x => x is { } c && amountOf.GetValueOrDefault(c, 1) < amount).Distinct().ToList();
                fewerAmount = fewer.Max(x => amountOf.GetValueOrDefault(x.Value, 1));
                options = options.Where(x => x is not { } c || amountOf.GetValueOrDefault(c, 1) >= amount).ToList();
            }

            // "If a land is tapped for mana, it produces {b} instead of any other type", "… twice as much of that mana instead".
            if (changing && (options.Count > 0 || mixed is not null) && ProductionChanges(state, obj, player) is { Count: > 0 } changes)
            {
                var typed = changes.Any(x => x.Instead is not null);
                var before = options.Distinct().ToList();
                var each = amount;
                (options, amount, mixed) = Changed(changes, options.Count > 0 ? options.Distinct().ToList() : mixed.Distinct().ToList(), options.Count > 0 ? amount : mixed.Count, options.Count > 0 ? null : mixed);
                // The harm an ability does goes with the mana it now makes ("it produces {b} instead" doesn't stop a pain land's
                // damage), unless a painless ability of the permanent makes that mana too.
                if (typed && riders.Length > 0)
                {
                    List<Color?> Into(Color? kind) => Changed(changes, [kind], each, null).Options;
                    var free = before.Where(x => riders.All(r => r.Item1 != x)).SelectMany(Into).ToHashSet();
                    riders = riders.SelectMany(r => Into(r.Item1).Where(x => !free.Contains(x)).Select(x => (x, r.Item2))).DistinctBy(x => x.Item1).ToImmutableArray();
                }
                if (mixed is not null)
                    options = [];
            }

            var extraLife = AdditionalManaAbilityLifeCost(obj, traits);
            if (extraLife > 0 && (state.Player(player).Life < extraLife || !CanPayLife(state, player, 0)))
                continue;
            // City of Brass at 1 life: tapping it kills, so it isn't used.
            var tapPain = TapPainOf(traits);
            if (tapPain > 0 && state.Player(player).Life <= tapPain)
                continue;
            // A source that only makes mana by hurting its controller, with the hurt as much as their life (Cephalid
            // Coliseum at 1 life): it isn't used to pay, which would lose the game.
            if (riders.Length > 0 && options.Count > 0 && options.Distinct().All(o => riders.Any(r => r.Item1 == o)) && state.Player(player).Life <= Hurt(riders))
                continue;

            // "You may spend mana from snow sources as though it were mana of any color to cast those spells."
            if (options.Count > 0 && snowAsAny && traits.Supertypes.Contains("Snow"))
                options.AddRange(Colors.All.Select(x => (Color?)x));
            // "You may spend colorless mana as though it were mana of any color to cast that spell."
            if (colorlessAsAny && options.Contains(null))
                options.AddRange(Colors.All.Select(x => (Color?)x));
            var (extra, again, ofAnyColor) = manaTriggers && (options.Count > 0 || mixed is not null) ? TriggeredExtra(state, obj, player, mixed is null ? options.Distinct().ToList() : mixed.Distinct().ToList(), mixed is not null, purpose, ref forPurpose) : default;
            if (options.Count > 0)
                sources.Add(new Source(obj.Id, options.Distinct().ToImmutableArray(), amount, traits.Supertypes.Contains("Snow"), Riders: riders.Length > 0 ? riders : default, LifeCost: extraLife, Extra: extra, Again: again, Any: ofAnyColor, TapPain: tapPain, Animated: traits.IsCreature, Restricted: restrictedFits,
                    Combines: combines is null || changing ? default : [.. combines.Where(options.Contains)]));
            if (fewer is { Count: > 0 })
                sources.Add(new Source(obj.Id, [.. fewer], fewerAmount, traits.Supertypes.Contains("Snow"), Riders: riders.Where(r => fewer.Contains(r.Item1)).ToImmutableArray() is { Length: > 0 } fewerRiders ? fewerRiders : default,
                    LifeCost: extraLife, Extra: extra, Again: again, Any: ofAnyColor, TapPain: tapPain, Animated: traits.IsCreature, Restricted: restrictedFits));
            else if (mixed is not null)
                sources.Add(new Source(obj.Id, mixed.Distinct().ToImmutableArray(), mixed.Count, traits.Supertypes.Contains("Snow"), Mixed: mixed.ToImmutableArray(), LifeCost: extraLife, Extra: extra, Any: ofAnyColor, TapPain: tapPain, Animated: traits.IsCreature, Restricted: restrictedFits, ColorsOnly: colorsOnly));
        }

#if VERIFY_QUIET
        static string Told(IEnumerable<Source> all) => string.Join("; ", all.Select(x => $"{x.Id} {string.Join(",", x.Options)} {x.Amount} {x.Snow} {x.LifeCost} {x.TapPain} {x.Animated} {x.Restricted} {x.ColorsOnly} {(x.Mixed.IsDefault ? "" : string.Join(",", x.Mixed))} {(x.Extra.IsDefault ? "" : string.Join(",", x.Extra))} {x.Again} {x.Any} {(x.Riders.IsDefault ? 0 : x.Riders.Length)}"));
        if (kept is not null && (forPurpose || Told(kept) != Told(sources)))
            throw new InvalidOperationException($"The mana sources kept aren't those worked out: {Told(kept)} / {Told(sources)}");
#endif
        if (known is null && !special && !forPurpose)
            state.Answers.KeepTapped(player, [.. sources]);

        if (spending)
            sources.AddRange(CostlySources(state, player, sources, purpose).Select(source =>
                // (A Treasure tapped and sacrificed for mana under Roxanne, Starfall Savant.)
                source.Untapped || source.Filter || !source.Mixed.IsDefault || state.Object(source.Id) is not { Zone: Zone.Battlefield } tapped || !TriggersOnMana(state) ? source
                : TriggeredExtra(state, tapped, player, [.. source.Options], false, purpose, ref forPurpose) is var (extra, again, any) ? source with { Extra = extra, Again = again, Any = any } : source));
        // What is given up for the spell another way makes none of its mana.
        if (purpose?.Held is { Count: > 0 } held)
            sources.RemoveAll(x => held.Contains(x.Id));
        // "Players can … activate abilities only during their own turns" (City of Solitude): mana abilities are abilities.
        if (sources.Count > 0 && AbilitiesBarred.ForMana(state, player) is { } barred)
            sources.RemoveAll(x => state.Object(x.Id) is { Zone: Zone.Battlefield } source && barred(source));

        // Prefer painless mana sources over those with an additional life cost.
        if (sources.Any(s => s.LifeCost > 0))
            sources = [.. sources.OrderBy(s => s.LifeCost)];

        // Convoke: each untapped creature (summoning sick or not) can pay for {1} or one mana of its color.
        // The creatures least needed as blockers are tapped first: ones without flying or reach, then the smallest (Markov Baron
        // tapped its controller's only flier, a Bloodletter of Aclazotz, and left a Voldaren Epicure untapped).
        if (convoke)
            foreach (var (creature, traits) in state.Battlefield.Where(x => x.Controller == player && !x.Tapped && sources.All(s => s.Id != x.Id))
                .Select(x => (Creature: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature)
                .OrderBy(x => x.Traits.Keywords.Contains("Flying") || x.Traits.Keywords.Contains("Reach") ? 1 : 0).ThenBy(x => x.Traits.Power + x.Traits.Toughness))
                sources.Add(new Source(creature.Id, [.. traits.Colors.Select(c => (Color?)c), null], Convoke: true));

        // Improvise: each untapped artifact can pay for {1}. Delve: each card exiled from your graveyard pays for {1}.
        if (purpose?.Spell is { } spell)
        {
            if (Game.SpellHas(state, spell, "Improvise", player))
                foreach (var artifact in state.Battlefield.Where(x => x.Controller == player && !x.Tapped && sources.All(s => s.Id != x.Id)))
                    if (Characteristics.Of(state, artifact).Types.Contains("Artifact"))
                        sources.Add(new Source(artifact.Id, [null]));
            if (Game.SpellHas(state, spell, "Delve", player))
                foreach (var card in state.Player(player).Graveyard.Where(x => x != spell.Id))
                    sources.Add(new Source(card, [null], Delve: true));
        }

        // "While paying a waterbend cost, you can tap your artifacts and creatures to help. Each one pays for {1}."
        if (WaterbendIn(purpose) is > 0 and var bends)
            sources.AddRange(state.Battlefield.Where(x => x.Controller == player && !x.Tapped && sources.All(s => s.Id != x.Id))
                .Select(x => (Object: x, Traits: Characteristics.Of(state, x))).Where(x => x.Traits.IsCreature || x.Traits.Types.Contains("Artifact"))
                .OrderBy(x => x.Traits.IsCreature ? 1 : 0).ThenBy(x => x.Traits.Keywords.Contains("Flying") || x.Traits.Keywords.Contains("Reach") ? 1 : 0).ThenBy(x => x.Traits.Power + x.Traits.Toughness)
                .Where(x => !(purpose.TapsItself && purpose.Activating?.Id == x.Object.Id)).Take(bends).Select(x => new Source(x.Object.Id, [null], Convoke: true)));

        // "{1}, {T}: tap target land" (Rishadan Port): a permanent tapped to activate the ability can't also be tapped for
        // its mana.
        if (purpose is { TapsItself: true, Activating: { } tapping })
            sources.RemoveAll(x => x.Id == tapping.Id);
        return sources.ToImmutableList();
    }

    /// <summary>
    /// How much of what is paid for is a waterbend cost, which tapped artifacts and creatures help pay: all of an ability's mana,
    /// and of a spell what "as an additional cost to cast this spell, waterbend {5}" says ("you may waterbend {6}", where it does), or the X
    /// it is cast for; and all of what it is cast for "by waterbending {x} rather than paying its mana cost".
    /// </summary>
    static int WaterbendIn(Purpose purpose)
    {
        if (purpose is { Bends: > 0 })
            return purpose.Bends;
        if (purpose is { Activating: { } holder, Ability: { } effect })
            return holder.Card.Abilities.Select(CardDefinition.Unwrap).OfType<ActivatedAbility>().Any(a => ReferenceEquals(a.Effect, effect) && a.Costs.SelectMany(Bent).Any()) ? int.MaxValue : 0;
        return purpose?.Spell is { } spell && CardFacts.Of(spell.Card) is var facts
            ? facts.Waterbent + facts.WaterbentX * purpose.X + (spell.CastWith?.Contains(Game.WaterbentOption) == true ? facts.MayWaterbend : 0)
                + (spell.CastWith?.FirstOrDefault(x => x.StartsWith(Game.WaterbentInstead, StringComparison.Ordinal)) is { } instead ? int.Parse(instead.AsSpan(Game.WaterbentInstead.Length)) : 0) : 0;
    }

    static IEnumerable<PayMana> Bent(Cost cost) => cost switch
    {
        KeywordCost { Keyword: { Keyword: "Waterbend", Cost: PayMana mana } } => [mana],
        CompoundCost { Parts: { } parts } => parts.SelectMany(Bent),
        _ => [],
    };

    internal static int WaterbentBy(CardDefinition card) => Game.AdditionalCostsOf(card).SelectMany(Bent).Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).WithX(0).Generic);

    internal static int WaterbentXBy(CardDefinition card) => Game.AdditionalCostsOf(card).SelectMany(Bent).Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).X);

    /// <summary>"You may waterbend {6}": what it asks for where it is paid.</summary>
    internal static int MayWaterbendBy(CardDefinition card) => Game.AdditionalCostsOf(card).OfType<ActionCost>().Select(x => x.Action).OfType<Optional>()
        .Sum(x => x.Effect is KeywordAction { Actions: [{ Keyword: "Waterbend", Cost: PayMana mana }] } ? ManaCost.Parse(string.Concat(mana.Symbols)).Generic : 0);

    /// <summary>The damage a permanent's "whenever this becomes tapped, it deals n damage to you" deals (City of Brass).</summary>
    static int TapPainOf(Characteristics traits) =>
        traits.Abilities.OfType<TriggeredAbility>()
            .Where(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("BecomesTapped"))
            .Sum(t => t.Effect is DealDamage { Portions: var portions } ? portions.Where(p => p.To is PlayerSelector { Kind: PlayerKind.You }).Sum(p => p.Amount is Fixed { Value: var v } ? v : 1) : 0);

    /// <summary>How much tapping a source can hurt: 0 never, 1 for some of its mana (a pain land's colors), 2 for all of it (City of Brass).</summary>
    static int Hurts(Source source) =>
        source.LifeCost > 0 || source.TapPain > 0 ? 2
        : source.Riders.IsDefaultOrEmpty ? 0
        : source.Options.Any(o => source.RiderFor(o) is null) ? 1 : 2;

    /// <summary>
    /// The mana abilities that cost more than a tap, of a kind payment may spend: "{t}, sacrifice this artifact: add one
    /// mana of any color" (Lotus Petal), "{t}, remove a mining counter from this land: add one mana of any color. if there
    /// are no mining counters on this land, sacrifice it" (Gemstone Mine). They count for what can be cast, and payment
    /// spends them after everything else. Costs that take other cards (discarding a hand) aren't spent for the player.
    /// </summary>
    static IEnumerable<Source> CostlySources(GameState state, PlayerId player, List<Source> plain, Purpose purpose = null)
    {
        var paying = purpose?.Spell?.Id;
        // "Exile this card from your hand: add {r}" (Simian Spirit Guide): a card in hand, spent only when nothing else pays
        // (not the card being cast).
        foreach (var card in state.InZone(Zone.Hand, player).Where(x => x.Id != paying))
            for (var index = 0; index < card.Card.Abilities.Count; index++)
                if (card.Card.Abilities[index] is ZoneAbility { Zone: Zone.Hand, Ability: { Costs: [ActionCost { Action: Exile exile }],
                        Effect: AddMana { Options: [ManaAmount { Count: null, Symbols: var symbols }] } } }
                    && symbols.Select(SymbolColor).ToList() is { Count: > 0 } kinds && kinds.All(x => x.Known) && kinds.Select(x => x.Color).Distinct().Count() == 1)
                {
                    yield return new Source(card.Id, [kinds[0].Color], kinds.Count, Spends: [exile], AbilityIndex: index, Untapped: true);
                    break;
                }

        // "{t}, sacrifice a food: add one mana of any color" (Gilded Goose): a permanent of the player's to sacrifice, each one
        // counted for one source only.
        var reserved = new HashSet<ObjectId>();
        // (Energy a "{t}, pay {e}" source spends, counted down so two of them don't count on the same energy.)
        var energyLeft = state.Player(player).Energy;
        foreach (var obj in state.Battlefield.Where(x => x.Controller == player))
        {
            var traits = Characteristics.Of(state, obj);
            if (!traits.Facts.Activates || traits.Cant("Activate"))
                continue;
            var isPlain = plain.Any(s => s.Id == obj.Id);
            var tappable = !obj.Tapped && !(traits.IsCreature && obj.EnteredThisTurn && !traits.HasKeyword("Haste") && !traits.Cant("ActivateAsThoughHaste")) && !traits.Cant("ActivateTapCost");
            for (var index = 0; index < traits.Abilities.Count; index++)
            {
                if (traits.Abilities[index] is not ActivatedAbility ability || traits.Cant("ActivateNonMana") && !Game.IsManaAbility(ability))
                    continue;
                // "{t}, sacrifice this artifact: add three mana … spend this mana only to cast your commander" (Jeweled Lotus), "remove
                // a +1/+1 counter …: add {c}{c}. spend this mana only to activate abilities" (Cryptic Trilobite): not for anything else.
                if (index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is StaticAbility { Effect: ManaRestriction only } && !Allows(only, purpose, state, obj))
                    continue;
                if (!isPlain)
                {
                    // "Pay 1 life: add {c}. Activate only once each turn" (Kozilek's Translator).
                    // The ability has no tap cost, so it also pays while tapped or summoning sick.
                    if (ability.Costs is [ActionCost { Action: PayCost { Cost: PayLife { Amount: Fixed { Value: > 0 and var payment } } } }]
                        && ability.Effect is AddMana { Options: [var lifeOption] }
                        && index + 1 < traits.Abilities.Count
                        && traits.Abilities[index + 1] is ActivationLimits { Timings: [{ Kind: nameof(TimingKind.OnceEachTurn) }] }
                        && !(index + 2 < traits.Abilities.Count && traits.Abilities[index + 2] is StaticAbility { Effect: ManaRestriction })
                        && state.Activations.GetValueOrDefault($"{obj.Id}:{index}") == 0
                        && CanPayLife(state, player, payment)
                        && StaticMana(lifeOption) is { Colors: not null } lifeMade)
                    {
                        yield return new Source(obj.Id, [.. lifeMade.Colors], lifeMade.Amount, traits.Supertypes.Contains("Snow"),
                            Mixed: lifeMade.Mixed, LifeCost: payment, AbilityIndex: index, Untapped: true, Animated: traits.IsCreature);
                        break;
                    }
                    // "Put a -0/-1 counter on this creature: add {g}. Activate only once each turn" (Wall of Roots): tapped or not,
                    // once a turn, and not the counter that would leave it no toughness.
                    if (ability.Costs is [ActionCost { Action: PutCounters { Objects: Self, Counters: { Kind: "-0/-1", Count: Fixed { Value: 1 } } } counter }])
                    {
                        if (traits.Toughness is not > 1 || index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is ActivationLimits { Timings: var once }
                            && (once.Any(t => t.Kind is not (nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.InstantSpeed)))
                                || state.Activations.GetValueOrDefault($"{obj.Id}:{index}") > 0))
                            continue;
                        if (ability.Effect is AddMana { Options: [ManaAmount { Count: null, Symbols: var own }] } && own.Select(SymbolColor).ToList() is { } kinds
                            && kinds.All(x => x.Known) && kinds.Select(x => x.Color).Distinct().Count() == 1)
                        {
                            yield return new Source(obj.Id, [kinds[0].Color], kinds.Count, traits.Supertypes.Contains("Snow"), Spends: [counter], AbilityIndex: index, Untapped: true);
                            break;
                        }
                        continue;
                    }
                    // "Remove a charge counter from this artifact: add one mana of any color" (Pentad Prism), "remove an ice counter
                    // from this enchantment: add {c}" (Iceberg, Workhorse, Rasputin Dreamweaver): no tap, once per counter held.
                    if (ability.Costs is [ActionCost { Action: RemoveCounters { Objects: Self, Counters: { Kind: { } kind, Count: Fixed { Value: > 0 and var countersNeeded } } } remove }]
                        && ability.Effect is AddMana { Options: [var removeOption] }
                        && StaticMana(removeOption) is { Colors: not null } removedMade
                        && (obj.Counters?.GetValueOrDefault(kind) ?? 0) is var held && held >= countersNeeded
                        && !(index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is ActivationLimits))
                    {
                        for (var i = 0; i < Math.Min(held / countersNeeded, 5); i++)
                            yield return new Source(obj.Id, [.. removedMade.Colors], removedMade.Amount, traits.Supertypes.Contains("Snow"), Mixed: removedMade.Mixed, Spends: [remove], AbilityIndex: index, Untapped: true);
                        break;
                    }
                    // "Sacrifice this creature: add {c}" (Eldrazi Scion), "sacrifice this creature: add one mana of any color" (Wild
                    // Cantor, Gold tokens): no tap, so summoning sick or tapped alike; spent only when nothing else pays.
                    if (ability.Costs is [ActionCost { Action: Sacrifice { Objects: null or Self } bare }]
                        && !Game.CantSacrificeAsCost(state, player, obj)
                        && ability.Effect is AddMana { Options: [var sacOption] }
                        && StaticMana(sacOption) is { Colors: not null } sacMade
                        && !(index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is ActivationLimits))
                    {
                        yield return new Source(obj.Id, [.. sacMade.Colors], sacMade.Amount, traits.Supertypes.Contains("Snow"), Mixed: sacMade.Mixed, Spends: [bare], AbilityIndex: index, Untapped: true);
                        break;
                    }
                    // "Tap two untapped elves you control: add one mana of any color" (Birchlore Rangers), "tap three untapped elves you
                    // control: add {g}{g}{g}" (Heritage Druid), "tap an untapped druid you control: add {g}" (Seton): no tap of its own,
                    // so summoning sick creatures (itself among them) count; as often as there are creatures for it.
                    if (ability.Costs is [ActionCost { Action: Tap { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter: { } crew, Count: null or Fixed { Value: > 0 } } group } }]
                        && ability.Effect is AddMana { Options: [var crewOption] }
                        && !(index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is ActivationLimits))
                    {
                        var needed = group.Count is Fixed { Value: var n } ? n : 1;
                        var crewMade = StaticMana(crewOption);
                        if (crewMade.Colors is null || !crewMade.Mixed.IsDefault)
                            continue;
                        for (var times = 0; times < 3; times++)
                        {
                            // (Not a creature tapped for its own mana in the same payment: summoning sick elves, Heritage Druid's point.)
                            var crewed = state.Battlefield.Where(x => x.Controller == player && !x.Tapped && !reserved.Contains(x.Id) && plain.All(s => s.Id != x.Id)
                                && Filters.Matches(state, crew, x, player, obj.Id)).Take(needed).Select(x => x.Id).ToList();
                            if (crewed.Count < needed)
                                break;
                            reserved.UnionWith(crewed);
                            yield return new Source(obj.Id, [.. crewMade.Colors], crewMade.Amount, traits.Supertypes.Contains("Snow"), AbilityIndex: index, Untapped: true, Tapping: [.. crewed]);
                        }
                        break;
                    }
                }
                if (!tappable || ability.Costs is not [TapSelf, ActionCost { Action: var spent }])
                    continue;
                if (index + 1 < traits.Abilities.Count && traits.Abilities[index + 1] is ActivationLimits)
                    continue;
                // A permanent that already has a free tap-for-mana ability (Vivid Crag, Crystal Vein, Sulfur Vent) also offers its
                // own-counter or self-sacrifice mana ability, used only when plain sources aren't enough; never a sacrifice of another
                // permanent (Phyrexian Tower, Lake of the Dead).
                if (isPlain && !Spendable(obj, spent))
                    continue;
                ObjectId? fodder = null;
                ObjectId? tapped = null;
                var life = 0;
                // "{t}, pay 1 life: add one mana of any color" (Mana Confluence): the life, paid with the tap.
                if (spent is PayCost { Cost: PayLife { Amount: Fixed { Value: > 0 and var paid } } })
                {
                    if (state.Player(player).Life < paid || !CanPayLife(state, player, paid))
                        continue;
                    life = paid;
                }
                // "{t}, tap an untapped creature you control: add one mana of any color" (Springleaf Drum, Citanul Stalwart, Loam
                // Dryad): a creature of the player's to tap, summoning sick or not, one that isn't itself a mana source first.
                else if (spent is Tap { Objects: ObjectSelector { Quantifier: Quantifier.Any, Filter: { } toTap, Count: null or Fixed { Value: 1 } } })
                {
                    var candidates = state.Battlefield.Where(x => x.Controller == player && x.Id != obj.Id && !x.Tapped && !reserved.Contains(x.Id)
                        && Filters.Matches(state, toTap, x, player, obj.Id)).ToList();
                    tapped = (candidates.FirstOrDefault(x => plain.All(s => s.Id != x.Id)) ?? candidates.FirstOrDefault())?.Id;
                    if (tapped is null)
                        continue;
                    fodder = tapped;
                }
                else if (spent is Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Any, Filter: { } wanted, Count: null or Fixed { Value: 1 } } })
                {
                    fodder = state.Battlefield.FirstOrDefault(x => x.Controller == player && x.Id != obj.Id && !reserved.Contains(x.Id)
                        && Filters.Matches(state, wanted, x, player, obj.Id) && !Game.CantSacrificeAsCost(state, player, x))?.Id;
                    if (fodder is null)
                        continue;
                }
                // "{t}, pay {e}: add one mana of any color" (Servant of the Conduit, whose mana castability never counted).
                else if (spent is PayCost { Cost: PayMana { Symbols: { Count: > 0 } energy } } && energy.All(x => x.Equals("{e}", StringComparison.OrdinalIgnoreCase)))
                {
                    if (energyLeft < energy.Count)
                        continue;
                    energyLeft -= energy.Count;
                }
                else if (!Spendable(obj, spent))
                    continue;
                AddMana add = null;
                List<Effect> rest = null;
                if (ability.Effect is AddMana alone)
                    add = alone;
                // "{t}, sacrifice this artifact: add x mana of any one color, where x is the number of petal counters on this artifact" (Lotus Blossom): as many as that is now.
                else if (ability.Effect is LetVariable { Effect: AddMana { Options: [ManaChoice { Count: Variable { Name: var named } } counted] } sized, Definition: { } size } defined
                    && named == defined.Name && Quantities.Evaluate(size, EffectContext.Snapshot(state, player, obj.Id)) is { } x and > 0)
                    add = sized with { Options = [counted with { Count = new Fixed(x) }] };
                else if (ability.Effect is Sequence { Steps: { Count: > 1 } steps } && steps[0] is AddMana first && steps.Skip(1).All(x => x is Conditional or Sacrifice or DealDamage or LoseLife))
                    (add, rest) = (first, steps.Skip(1).ToList());
                if (add?.Options is not [var option])
                    continue;
                var made = StaticMana(option);
                if (made.Colors is null)
                    continue;
                // "Treasures you control have '{t}, sacrifice this artifact: add two mana of any one color'" (Alchemist's Talent, Goldspan
                // Dragon) beside a Treasure's own: sacrificed for the more.
                if (spent is Sacrifice { Objects: null or Self } && made.Mixed.IsDefault && traits.Abilities.Skip(index + 1).Any(x =>
                        x is ActivatedAbility { Costs: [TapSelf, ActionCost { Action: Sacrifice { Objects: null or Self } }], Effect: AddMana { Options: [var given] } }
                        && StaticMana(given) is { Colors: { } more, Mixed.IsDefault: true, Amount: var most } && most > made.Amount && made.Colors.All(more.Contains)))
                    continue;
                if (fodder is { } kept)
                    reserved.Add(kept);
                yield return new Source(obj.Id, [.. made.Colors], made.Amount, traits.Supertypes.Contains("Snow"),
                    Riders: rest is { Count: > 0 } ? [.. made.Colors.Select(c => (c, rest))] : default, Mixed: made.Mixed, Spends: life > 0 || tapped is not null ? default : [spent], LifeCost: life, AbilityIndex: index, Tapping: tapped is { } one ? [one] : default);
                break;
            }
        }

        static (List<Color?> Colors, int Amount, ImmutableArray<Color?> Mixed) StaticMana(ManaOption option) => option switch
        {
            ManaChoice { Choice: "AnyColor" or "AnyOneColor", Count: Fixed { Value: > 0 and var n } } => (Colors.All.Select(x => (Color?)x).ToList(), n, default),
            ManaAmount { Count: null, Symbols: { Count: > 0 } symbols } when symbols.Select(SymbolColor).ToList() is var known && known.All(x => x.Known)
                => known.Select(x => x.Color).Distinct().Count() == 1
                    ? ([known[0].Color], known.Count, default)
                    : (known.Select(x => x.Color).Distinct().ToList(), known.Count, [.. known.Select(x => x.Color)]),
            _ => (null, 0, default),
        };

        // "Players can't pay life or sacrifice nonland permanents to cast spells or activate abilities": not for mana either.
        bool Spendable(GameObject obj, Effect spent) => spent switch
        {
            Sacrifice { Objects: Self } => !Game.CantSacrificeAsCost(state, player, obj),
            RemoveCounters { Objects: Self, Counters: { Kind: { } kind, Count: Fixed { Value: var n } } } => (obj.Counters?.GetValueOrDefault(kind) ?? 0) >= n,
            _ => false,
        };
    }

    /// <summary>Additional life cost to activate mana abilities of <paramref name="obj"/> (e.g. "mana abilities of this land cost an additional 1 life to activate").</summary>
    public static int AdditionalManaAbilityLifeCost(GameObject obj, Characteristics traits)
    {
        var life = 0;
        foreach (var ability in traits.Abilities.OfType<StaticAbility>())
            if (ability.Effect is CostModification { Action: "Activate", Change: "More", ExtraCost: PayLife { Amount: Fixed { Value: > 0 } amount }, Spells: ObjectSelector { Filter: { } filter } }
                && filter.Qualifiers?.Any(q => q is { Vocabulary: "AbilityCategory" or "AbilityKindWord", Quality: "Mana", Negated: false }) == true
                && filter.With?.OfType<Related>().Any(r => r.Relation == Relation.AbilityOf && r.To is Self) == true)
                life += amount.Value;
        return life;
    }

    /// <summary>The kinds of mana a permanent's mana abilities could produce (a basic land type's color, the symbols it adds; null for colorless), tapped or not.</summary>
    public static ImmutableHashSet<Color?> Produces(GameState state, GameObject obj)
    {
        var traits = Characteristics.Of(state, obj);
        var kinds = ImmutableHashSet.CreateBuilder<Color?>();
        foreach (var subtype in traits.NoIntrinsicMana ? [] : traits.Subtypes)
            if (Colors.OfBasicLandType(subtype) is { } basic)
                kinds.Add(basic);
        foreach (var ability in traits.Abilities.OfType<ActivatedAbility>())
            foreach (var add in ManaIn(ability.Effect))
                foreach (var option in add.Options)
                    switch (option)
                    {
                        case ManaAmount mana:
                            foreach (var symbol in mana.Symbols)
                                if (SymbolColor(symbol) is { Known: true } known)
                                    kinds.Add(known.Color);
                            break;
                        case ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination" } any:
                            kinds.UnionWith(AmongColors(any).Select(x => (Color?)x));
                            break;
                        case ManaChoice fromTheGame when ColorsFromTheGame(fromTheGame):
                            kinds.UnionWith(KindsOf(state, obj, fromTheGame));
                            break;
                    }
        return kinds.ToImmutable();
    }

    /// <summary>What an ability adds, whatever else it does: "add {w} or {u}. This land deals 1 damage to you" (Adarkar Wastes), "if you control …, add {c}{c}{c} instead".</summary>
    static IEnumerable<AddMana> ManaIn(Effect effect) => effect switch
    {
        AddMana add => [add],
        LetVariable { Effect: var inner } => ManaIn(inner),
        ForEachOf { Effect: var inner } => ManaIn(inner),
        Sequence { Steps: { } steps } => steps.SelectMany(ManaIn),
        Conditional { Then: var then, Else: var otherwise } => ManaIn(then).Concat(ManaIn(otherwise)),
        _ => [],
    };

    /// <summary>The kinds of mana a permanent made as it was last tapped for mana: "any type that land produced" is one of those, and not all it could make. Null where it wasn't.</summary>
    internal static List<Color?> JustProduced(Game game, ObjectId tapped)
    {
        List<Color?> made = [];
        for (var at = game.Log.Count - 1; at >= 0; at--)
            if (game.Log[at] is ManaAdded { Amount: > 0 } added && added.Source == tapped)
                made.Insert(0, added.Color);
            else if (game.Log[at] is TappedForMana tap && tap.Object == tapped)
                return made.Distinct().ToList();
        return null;
    }

    /// <summary>The colors a choice of mana is among: "any combination of {u}, {b}, and/or {r}" (Relic of Sauron, which made green too), else all of them.</summary>
    internal static IEnumerable<Color> AmongColors(ManaChoice choice) =>
        choice.Among is { Count: > 0 } among ? Colors.All.Where(x => among.Any(symbol => SymbolColor(symbol) is { Known: true } known && known.Color == x)) : Colors.All;

    static (bool Known, Color? Color) SymbolColor(string symbol)
    {
        var inner = symbol.Trim('{', '}');
        if (inner.Equals("C", StringComparison.OrdinalIgnoreCase))
            return (true, null);
        var color = Colors.OfSymbol(inner);
        return (color is not null, color);
    }

    /// <summary>
    /// Whether <paramref name="player"/> pays <paramref name="life"/> for Phyrexian symbols: they keep at least 1 life (the
    /// engine pays life only where the mana isn't there, and never the last of it), and nothing says they can't pay life.
    /// </summary>
    public static bool CanPayLife(GameState state, PlayerId player, int life) =>
        state.Player(player).Life > life
        && !state.LifeGainBanList.Any(x => x.Action is "PayLifeOrSacrificeCreaturesAsCosts" or "PayLifeOrSacrificeNonlandPermanentsAsCosts" or "PayLifeAsCostsExceptManaAbilities" or "ChangeLifeTotal" or Game.LosingLife && x.Players.Contains(player))
        && !Characteristics.ActiveStatics(state).Any(x => x.Effect is PlayerCant { Duration: null, Action: "PayLifeOrSacrificeCreaturesAsCosts" or "PayLifeOrSacrificeNonlandPermanentsAsCosts" or "PayLifeAsCostsExceptManaAbilities" or "ChangeLifeTotal" or Game.LosingLife } cant
            && Resolver.Players(state, cant.Player ?? new PlayerSelector(PlayerKind.EachPlayer), x.Source.Controller, x.Source.Id).Contains(player));

    /// <summary>The way of paying <paramref name="cost"/> a pool can pay now, the ways with the least life first; null when none.</summary>
    public static ManaCost WayPaid(GameState state, PlayerId player, ManaCost cost, ManaPool pool) =>
        !cost.HasAlternatives ? cost : cost.WaysToPay().FirstOrDefault(way => (way.Life == 0 || CanPayLife(state, player, way.Life)) && ForCost(state, player, pool, way).Pay(way.SnowAsGeneric) is not null);

    /// <summary>The colors a card's own abilities need spent to cast it ("unless {w} was spent to cast it", "if {b}{b} was spent to cast it"), and how much of each.</summary>
    internal static (Color Color, int Amount)[] SpentWanted(CardDefinition card) =>
        card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ManaSpent>()
            .Where(x => x is { For: Self, Color: { } named, Exactly: false, Amount: Fixed { Value: > 0 } } && Enum.TryParse<Color>(named, out _))
            .Select(x => (Color: Enum.Parse<Color>(x.Color), ((Fixed)x.Amount).Value)).GroupBy(x => x.Color).Select(x => (x.Key, x.Max(y => y.Value))).ToArray();

    /// <summary>The cost with its hybrid symbols, then its generic mana, paid in a color until so much of it is spent; null when it hasn't the symbols for that.</summary>
    static ManaCost SpendingOn(ManaCost cost, (Color Color, int Amount) wanted)
    {
        while (cost.Colored.GetValueOrDefault(wanted.Color) < wanted.Amount)
        {
            var hybrid = cost.Hybrid.FindIndex(x => x.Contains(wanted.Color));
            if (hybrid < 0 && cost.Generic == 0)
                return null;
            cost = (hybrid >= 0 ? cost with { Hybrid = cost.Hybrid.RemoveAt(hybrid) } : cost with { Generic = cost.Generic - 1 })
                with { Colored = cost.Colored.SetItem(wanted.Color, cost.Colored.GetValueOrDefault(wanted.Color) + 1) };
        }
        return cost;
    }

    /// <summary>The sources to tap, and the color each makes, to pay <paramref name="cost"/> together with the pool; null when it can't be paid.</summary>
    public static ImmutableList<(Source Source, Color? Color)> Plan(GameState state, PlayerId player, ManaCost cost, bool convoke = false, Purpose purpose = null, bool fromSources = false) =>
        PlanFor(state, player, AsPayable(state, player, cost), convoke, purpose, fromSources);

    /// <summary>
    /// A cost with what <paramref name="player"/> may pay its symbols with: "for each {b} in a cost, you may pay 2 life rather than pay that
    /// mana" makes each black symbol, a hybrid one that could be paid with black among them, a Phyrexian one.
    /// </summary>
    public static ManaCost AsPayable(GameState state, PlayerId player, ManaCost cost)
    {
        if (cost is null || cost.Colored.GetValueOrDefault(Color.Black) == 0 && !cost.Hybrid.Any(x => x.Contains(Color.Black)) && !cost.TwoOrColors.Contains(Color.Black)
            || !state.Battlefield.Any(x => x.Controller == player && Game.PrintedAbilities(x).Any(a => a is StaticAbility { Effect: PayLifeForMana }) && !x.PhasedOut && !Characteristics.Of(state, x).LostAbilities))
            return cost;
        // {2/B}: taken as {B}, its mana or the life, before as two generic mana, which the life never costs more than.
        var either = cost.TwoOrColors.Count(x => x == Color.Black);
        return cost with
        {
            TwoOrColor = cost.TwoOrColors.RemoveAll(x => x == Color.Black),
            Colored = cost.Colored.Remove(Color.Black),
            Hybrid = cost.Hybrid.RemoveAll(x => x.Contains(Color.Black)),
            Phyrexian = [.. cost.Phyrexians, .. Enumerable.Repeat(ImmutableArray.Create(Color.Black), cost.Colored.GetValueOrDefault(Color.Black) + either), .. cost.Hybrid.Where(x => x.Contains(Color.Black))],
        };
    }

    /// <summary>"You can't spend mana to cast this spell": convoke and delve alone pay for it.</summary>
    public static bool CantSpendMana(Purpose purpose) => purpose?.Spell is { } spell && CardFacts.Of(spell.Card).TakesNoMana;

    /// <param name="whether">Only whether it can be paid is asked, not how: the plan returned may be any.</param>
    static ImmutableList<(Source Source, Color? Color)> PlanFor(GameState state, PlayerId player, ManaCost cost, bool convoke, Purpose purpose, bool fromSources, bool whether = false, bool favored = false)
    {
        // "Double the amount of each type of unspent mana you have": the pool is what the ability works on, so its cost is
        // paid from untapped sources where they'll do.
        if (!fromSources && PaysFromSources(purpose) && PlanFor(state, player, cost, convoke, purpose, fromSources: true, whether) is { } tapped)
            return tapped;
        // "Sacrifice it unless {w} was spent to cast it" (Court Hussar): that color pays the generic where it can (Search paid
        // {u}{r}{r} with a Plains untapped, and the Hussar was sacrificed), and the hybrid symbols (Deceit evoked for {u}{b} did neither what
        // {u}{u} nor what {b}{b} gives): for all it wants at once, else for the first it can.
        if (!favored && !whether && purpose?.Spell is { } wanting && (cost.Generic > 0 || cost.Hybrid.Count > 0) && CardFacts.Of(wanting.Card).SpentWanted is { Length: > 0 } wanted)
        {
            var all = wanted.Aggregate(cost, (so, x) => so is null ? null : SpendingOn(so, x));
            foreach (var strict in wanted.Length == 1 ? [all] : wanted.Select(x => SpendingOn(cost, x)).Prepend(all))
                if (strict is not null && PlanFor(state, player, strict, convoke, purpose, fromSources, favored: true) is { } spent)
                    return spent;
        }
        // {2/U}, {B/P}: each way the symbols may be taken, the colors first.
        if (cost.HasAlternatives)
            return cost.WaysToPay().Select(way => PlanFor(state, player, way, convoke, purpose, fromSources, whether)).FirstOrDefault(x => x is not null);
        // (Before its symbols are listed one by one, a million of them.)
        if (cost.Generic >= Unpayable)
            return null;
        // 2 life for a Phyrexian symbol: only with life to spare, and not under "players can't pay life".
        if (cost.Life > 0 && !CanPayLife(state, player, cost.Life))
            return null;
        var noMana = CantSpendMana(purpose);
        var pool = fromSources || noMana ? ManaPool.Empty : ForCost(state, player, Usable(state, player, purpose), cost);
        if (pool.Pay(cost) is not null)
            return [];

        var sources = Sources(state, player, convoke, purpose, spending: true);
        if (noMana)
            sources = sources.Where(x => x.Convoke || x.Delve).ToImmutableList();
        // "Spend only mana produced by creatures to cast this spell": only the sources named, tapped for their mana.
        if (OnlyFrom(purpose) is { } from)
            sources = sources.Where(x => !x.Convoke && !x.Delve && state.Object(x.Id) is { } producer && ProducedBy(state, from, producer, player, purpose)).ToImmutableList();
        sources = [.. sources.SelectMany(x => Combinations(x, cost).Prepend(x)).SelectMany(x => WithAddedColors(x, cost))];
        // Requirements: colored symbols, hybrid symbols, then generic (any color or colorless) and colorless-only.
        List<ImmutableArray<Color?>> requirements = [];
        foreach (var (color, amount) in cost.Colored)
            for (var i = 0; i < amount; i++)
                requirements.Add([color]);
        foreach (var option in cost.Hybrid)
            requirements.Add(option.Select(x => (Color?)x).ToImmutableArray());
        for (var i = 0; i < cost.Colorless; i++)
            requirements.Add(cost.ForColorless);
        for (var i = 0; i < cost.Generic; i++)
            requirements.Add([..Colors.All.Select(x => (Color?)x), null]);

        // Use the pool first: remove requirements the pool can satisfy.
        var poolColored = pool.Colored.ToBuilder();
        var poolColorless = pool.Colorless;
        List<ImmutableArray<Color?>> remaining = [];
        Queue<Color?> hybrids = null;
        foreach (var requirement in requirements.OrderBy(x => x.Length))
        {
            // (Several hybrid symbols: as many of them as the pool can pay together, not one after another.)
            // (They come first among the requirements that two kinds of mana can pay.)
            if (requirement.Length == 2 && cost.Hybrid.Count > 1 && (hybrids ??= new(ManaPool.ForHybrids(poolColored.ToImmutable(), [.. cost.Hybrid.Where(x => x.Length == 2)]))).Count > 0)
            {
                if (hybrids.Dequeue() is { } taken)
                    poolColored[taken] = poolColored[taken] - 1;
                else
                    remaining.Add(requirement);
                continue;
            }
            var paid = false;
            foreach (var option in requirement)
            {
                if (option is { } color && poolColored.GetValueOrDefault(color) > 0)
                {
                    poolColored[color] = poolColored[color] - 1;
                    paid = true;
                    break;
                }
                if (option is null && poolColorless > 0)
                {
                    poolColorless--;
                    paid = true;
                    break;
                }
            }
            if (!paid)
                remaining.Add(requirement);
        }

        if (remaining.Count == 0 && cost.Snow == 0)
            return [];

        // Too little, whatever is tapped for what: the filters have a say only if there are any.
        if (whether && remaining.Count + cost.Snow > sources.Sum(x => x.Total) && (cost.Snow > 0 || !FilterSources(state, player).Any()))
            return null;

        // Snow symbols need snow sources, so the others are paid from non-snow sources where they can be. The permanent
        // whose ability is being paid for goes last: a creature land animating itself would rather stay untapped to attack.
        // Painless sources before those that hurt (Islands before City of Brass for a {u}), and a pain land's painless mana
        // before its painful (Yavimaya Coast's {c} for a generic). The permanent being activated goes after even those (Faerie
        // Conclave paying for its own animation would be a tapped creature: Adarkar Wastes' 1 damage is better), and a creature
        // land not yet animated after the painless lands (a Conclave whose animation is on the stack, kept to attack).
        // Delve exiles the graveyard before lands are tapped (Murderous Cut with a full graveyard leaves the lands up), but
        // cards that do something from there (flashback, escape, unearth) are kept behind the lands.
        // Mana creatures (Creeping Peeper, Llanowar Elves) go after painless lands so they stay untapped to attack or block.
        // A sacrifice or a creature before snow, though: a Treasure was spent on Negate with two Snow-Covered Islands untapped.
        sources = sources.OrderBy(x => !(x.Restricted && (!x.Animated || x.Total > 1))).ThenBy(x => x.Costly).ThenBy(x => StaysTapped(state, x.Id)).ThenBy(x => x.Animated).ThenBy(x => x.Snow).ThenBy(x => !x.Delve ? 1 : WorksFromTheGraveyard(state, x.Id) ? 2 : 0).ThenBy(x => purpose?.Activating?.Id == x.Id)
            .ThenBy(Hurts).ThenBy(x => state.Object(x.Id) is { } obj && Characteristics.Of(state, obj).IsCreature).ThenBy(x => CreatureLand(state, x.Id)).ToImmutableList();
        if (remaining.Count + cost.Snow > sources.Sum(x => x.Total))
            return cost.Snow == 0 ? WithFilters(state, player, cost, pool, sources.Where(x => !x.ColorsOnly).ToImmutableList(), purpose) : null;
        var used = new bool[sources.Count];
        var plan = new List<(Source, Color?)>();
        var ordered = remaining.OrderBy(x => x.Length).ToList();
        List<Color?> left = [];
        var lifeBudget = Math.Max(0, state.Player(player).Life - cost.Life - 1);
        if (!Assign(ordered, 0, sources, used, plan, new int[ordered.Count], left, lifeBudget))
        {
            if (cost.Snow > 0)
                return null;
            // Which hybrid symbols the floating mana pays may hang on what the sources make: with {u} floating and a Plains, the blue pays
            // the {u/b} of {w/u}{u/b}.
            var all = requirements.OrderBy(x => x.Length).ToList();
            List<(Source, Color?)> together = [];
            if (cost.Hybrid.Count > 0 && remaining.Count < requirements.Count && Floating(pool).AddRange(sources) is var everything
                && Assign(all, 0, everything, new bool[everything.Count], together, new int[all.Count], [], lifeBudget))
                return Tapped(together);
            return WithFilters(state, player, cost, pool, sources.Where(x => !x.ColorsOnly).ToImmutableList(), purpose);
        }
        if (whether && cost.Snow == 0)
            return [];
        // Mana left over from a source that makes more than one (Ancient Tomb's second {c}) where a source tapped before it
        // paid what the spare could have (a Plains for a generic): that source stays untapped. Only among the sources already
        // chosen, so nothing that hurts more is tapped.
        if (left.Count > 0 && cost.Snow == 0)
        {
            var dropped = new bool[sources.Count];
            foreach (var (single, _) in plan.ToList())
            {
                var skip = sources.IndexOf(single);
                if (single.Total != 1 || skip < 0)
                    continue;
                dropped[skip] = true;
                var fewer = new List<(Source, Color?)>();
                if (Assign(ordered, 0, sources, (bool[])dropped.Clone(), fewer, new int[ordered.Count], [], lifeBudget) && fewer.Count < plan.Count && fewer.All(x => plan.Any(p => p.Item1.Id == x.Item1.Id)))
                    plan = fewer;
                else
                    dropped[skip] = false;
            }
        }
        for (var snow = 0; snow < cost.Snow; snow++)
        {
            var lifeLeft = lifeBudget - plan.Sum(x => x.Item1.LifeCost);
            var index = Enumerable.Range(0, sources.Count).FirstOrDefault(i => !used[i] && sources[i].Snow && sources[i].LifeCost <= lifeLeft, -1);
            if (index < 0)
                return null;
            used[index] = true;
            plan.Add((sources[index], sources[index].Options[0]));
        }
        if (cost.Snow == 0 && !plan.Any(x => x.Item1.ColorsOnly))
            Diversify(plan, sources, pool, cost, purpose, Wanted(state, player, purpose?.Spell?.Id, Within(state, player, sources, plan)), HandCosts(state, player, purpose?.Spell?.Id), state);
        return plan.ToImmutableList();
    }

    /// <summary>
    /// "Add two mana in any combination of colors" (Smokebraider, Rivaz of the Claw): the source as it's tapped for different colors the
    /// cost asks for, one for each such combination (it made two of one color alone, and a {u}{g} spell wasn't offered).
    /// </summary>
    static IEnumerable<Source> Combinations(Source source, ManaCost cost)
    {
        if (source.Combines.IsDefaultOrEmpty || source.Amount is < 2 or > 5)
            return [];
        List<Color?> asked = [.. source.Combines.Where(x => x is { } color && (cost.Colored.GetValueOrDefault(color) > 0 || cost.Hybrid.Any(h => h.Contains(color))))];
        IEnumerable<ImmutableList<Color?>> Of(int count, int from) =>
            count == 0 ? [[]] : Enumerable.Range(from, asked.Count - from).SelectMany(i => Of(count - 1, i).Select(rest => rest.Insert(0, asked[i])));
        return Of(source.Amount, 0).Where(x => x.Distinct().Count() > 1).Select(x => source with { Mixed = [.. x], Options = [.. x.Distinct()], Combines = default, Again = 0 });
    }

    /// <summary>The colored, hybrid, colorless and generic requirements of a cost, one each.</summary>
    static List<ImmutableArray<Color?>> Requirements(ManaCost cost)
    {
        List<ImmutableArray<Color?>> requirements = [];
        foreach (var (color, amount) in cost.Colored)
            for (var i = 0; i < amount; i++)
                requirements.Add([color]);
        foreach (var option in cost.Hybrid)
            requirements.Add(option.Select(x => (Color?)x).ToImmutableArray());
        for (var i = 0; i < cost.Colorless; i++)
            requirements.Add(cost.ForColorless);
        for (var i = 0; i < cost.Generic; i++)
            requirements.Add([.. Colors.All.Select(x => (Color?)x), null]);
        return requirements;
    }

    /// <summary>
    /// A plan that also runs mana through filters ("{1}, {t}: add {w}{u}", Skycloud Expanse), for when the sources alone
    /// can't pay: each filter used counts its mana as made, and its own cost joins what the other sources pay (never itself,
    /// nor another filter's mana). Fewest filters first. The filters come last in the plan, run as it's paid (Game.Pay).
    /// </summary>
    static ImmutableList<(Source Source, Color? Color)> WithFilters(GameState state, PlayerId player, ManaCost cost, ManaPool pool, ImmutableList<Source> sources, Purpose purpose)
    {
        // (Mystic Gate taps for {c} too: used as a filter, it isn't also one of the sources; each of its mixes is a filter of its own, one at a time.)
        // (Those that make more than they cost, or a color the cost asks for, before converters to colors it doesn't.)
        var wanted = cost.Colored.Keys.Concat(cost.Hybrid.SelectMany(x => x)).ToHashSet();
        var filters = FilterSources(state, player, purpose, forPurpose: true)
            .OrderByDescending(f => f.Total > f.Input.ManaValue || (f.Mixed.IsDefault ? f.Combines : f.Mixed).Any(m => m is { } c && wanted.Contains(c)))
            .ThenBy(f => f.Input.ManaValue - f.Total).Take(6).ToList();
        if (filters.Count == 0)
            return null;
        // What is due, each kind of symbol once with how many of it there are.
        List<(ImmutableArray<Color?> Pays, int Count)> due = [.. Requirements(cost).GroupBy(x => string.Join(",", x)).Select(x => (x.First(), x.Count())).OrderBy(x => x.Item1.Length)];
        // Mana floating pays for the spell or for a filter; mana only for the spell (or not for it) might not pay for a filter's ability.
        var floating = Floating(pool);
        var held = state.Player(player).RestrictedList.Count > 0;
        foreach (var mask in Enumerable.Range(1, (1 << filters.Count) - 1).OrderBy(m => System.Numerics.BitOperations.PopCount((uint)m)))
        {
            var chosen = filters.Where((_, i) => (mask & (1 << i)) != 0).ToList();
            if (chosen.Select(f => f.Id).Distinct().Count() < chosen.Count)
                continue;
            // A counted filter was sized on the current board and graveyard. Pay its input and the rest of the cost
            // without sacrificing a counted permanent or exiling a counted graveyard card (Crypt of Agadeem).
            var countsObjects = chosen.Any(f => f.CountsObjects);
            if (countsObjects && chosen.Any(f => f.Costly))
                continue;
            List<Source> others = [.. held ? [] : floating, .. sources.Where(s => chosen.All(f => f.Id != s.Id) && (!countsObjects || !s.Costly && !s.Delve))];
            // Each mana the filters make, and what it may be.
            List<(int Filter, ImmutableArray<Color?> May)> made = [.. chosen.SelectMany((f, i) => f.Mixed.IsDefault ? Enumerable.Repeat((i, f.Combines), f.Amount) : f.Mixed.Select(m => (i, ImmutableArray.Create(m))))];
            if (held)
                made.AddRange(floating.Select(x => (-1, x.Options)));
            // The filters' own costs, from the sources.
            List<ImmutableArray<Color?>> inputs = [.. chosen.SelectMany(f => Requirements(f.Input))];
            if (due.Sum(x => x.Count) + inputs.Count > made.Count + others.Sum(x => x.Total))
                continue;
            if (Filtered(due, made, inputs, [.. others], Math.Max(0, state.Player(player).Life - cost.Life - 1)) is not var (plan, kinds))
                continue;
            return [.. plan, .. chosen.Select((f, i) => (f.Mixed.IsDefault ? f with { Mixed = [.. kinds.Where((_, at) => made[at].Filter == i)], Combines = default } : f, (Color?)null))];
        }
        return null;
    }

    /// <summary>Each mana of a pool as a source of its own, for what is paid partly with it; taken out of the plan again (<see cref="Tapped"/>).</summary>
    static ImmutableList<Source> Floating(ManaPool pool) =>
        [.. Colors.All.SelectMany(c => Enumerable.Repeat((Color?)c, pool.Of(c))).Concat(Enumerable.Repeat((Color?)null, pool.Colorless)).Select(x => new Source(_inThePool, [x], Untapped: true))];

    static readonly ObjectId _inThePool = new(-1);

    /// <summary>What is left of a pool after paying <paramref name="cost"/>, for each way there is to pay it, colorless mana spent first.</summary>
    internal static IEnumerable<ManaPool> WaysToSpend(ManaPool pool, ManaCost cost)
    {
        IEnumerable<ManaPool> ways = [pool];
        foreach (var symbol in Requirements(cost).OrderBy(x => x.Length))
            ways = [.. ways.SelectMany(left => symbol.OrderBy(x => x is null ? 0 : 1).Where(x => x is { } c ? left.Of(c) > 0 : left.Colorless > 0)
                .Select(x => x is { } c ? left with { Colored = left.Colored.SetItem(c, left.Of(c) - 1) } : left with { Colorless = left.Colorless - 1 }))
                .DistinctBy(x => (string.Join(",", Colors.All.Select(x.Of)), x.Colorless))];
        return ways;
    }

    static ImmutableList<(Source Source, Color? Color)> Tapped(IEnumerable<(Source Source, Color? Color)> plan) => [.. plan.Where(x => x.Source.Id != _inThePool)];

    /// <summary>
    /// What to tap so that it, with the mana the filters make (each of a kind it <paramref name="made"/> may be), pays what is <paramref name="due"/>
    /// and the filters' own costs, and the kind each of that mana is; null where nothing does. The filters' mana never pays for a filter.
    /// </summary>
    static (ImmutableList<(Source Source, Color? Color)> Plan, Color?[] Kinds)? Filtered(List<(ImmutableArray<Color?> Pays, int Count)> due, List<(int Filter, ImmutableArray<Color?> May)> made, List<ImmutableArray<Color?>> inputs, ImmutableList<Source> others, int life)
    {
        var left = due.Select(x => x.Count).ToArray();
        var kinds = new Color?[made.Count];
        var tried = new HashSet<string>();
        ImmutableList<(Source, Color?)> Rest()
        {
            if (!tried.Add(string.Join(",", left)))
                return null;
            List<ImmutableArray<Color?>> rest = [.. due.SelectMany((x, i) => Enumerable.Repeat(x.Pays, left[i])).Concat(inputs).OrderBy(x => x.Length)];
            var plan = new List<(Source, Color?)>();
            return rest.Count <= others.Sum(x => x.Total) && Assign(rest, 0, others, new bool[others.Count], plan, new int[rest.Count], [], life) ? Tapped(plan) : null;
        }
        // (Mana alike of one filter goes to the symbols in their order: one way of those that come to the same.)
        ImmutableList<(Source, Color?)> Put(int at, int from)
        {
            if (at == made.Count)
                return Rest();
            var (filter, may) = made[at];
            kinds[at] = may[0];
            var placed = false;
            for (var i = at > 0 && made[at - 1].Filter == filter && made[at - 1].May.SequenceEqual(may) ? from : 0; i < left.Length; i++)
            {
                if (left[i] == 0 || may.FirstOrDefault(due[i].Pays.Contains, _noKind) is var kind && kind == _noKind)
                    continue;
                placed = true;
                left[i]--;
                kinds[at] = kind;
                if (Put(at + 1, i) is { } plan)
                    return plan;
                left[i]++;
            }
            return placed ? null : Put(at + 1, from);
        }
        return Put(0, 0) is { } found ? (found, kinds) : null;
    }

    /// <summary>No kind of mana at all (null is colorless).</summary>
    static readonly Color? _noKind = (Color)(-1);

    /// <summary>
    /// Filters a player controls: an ability whose cost includes mana, and that adds a mix of mana
    /// ("{1}, {t}: add {w}{u}"), at least as much as it costs: a converter ("{1}, {t}: add {u}, {b}, or {r}", Crypt of the
    /// Eternals) turns another land's mana into a color. One that gives a choice for each mana has it in <see cref="Source.Combines"/>.
    /// </summary>
    /// <param name="forPurpose">Only those whose mana may be spent on <paramref name="purpose"/>.</param>
    public static IEnumerable<Source> FilterSources(GameState state, PlayerId player, Purpose purpose = null, bool forPurpose = false)
    {
        foreach (var obj in state.Battlefield.Where(x => x.Controller == player))
        {
            var traits = Characteristics.Of(state, obj);
            if (!traits.Facts.Activates || traits.Cant("Activate"))
                continue;
            var tappable = !obj.Tapped && !(traits.IsCreature && obj.EnteredThisTurn && !traits.HasKeyword("Haste") && !traits.Cant("ActivateAsThoughHaste"))
                && !traits.Cant("ActivateTapCost");
            for (var index = 0; index < traits.Abilities.Count; index++)
            {
                if (traits.Abilities[index] is not ActivatedAbility ability || !ability.Costs.Any(x => x is PayMana) || traits.Cant("ActivateNonMana") && !Game.IsManaAbility(ability))
                    continue;
                var (effect, after) = (ability.Effect, index + 1);
                // "… Spend this mana only to cast legendary spells" (Great Hall of the Citadel), written after the ability or in it.
                var restriction = effect is Sequence { Steps: [AddMana within, ManaRestriction inside] } && (effect = within) is not null ? inside
                    : after < traits.Abilities.Count && traits.Abilities[after] is StaticAbility { Effect: ManaRestriction following } && after++ > 0 ? following : null;
                if (forPurpose && restriction is not null && (ColorsOnly(restriction) || !Allows(restriction, purpose, state, obj)))
                    continue;
                // "{1}: add {g}, {u}, or {r}. activate only once each turn" (Temur Devotee): no tap, so tapped or summoning sick
                // alike, and not a second time in a turn.
                var untapped = ability.Costs is [PayMana];
                if (untapped)
                {
                    if (after < traits.Abilities.Count && traits.Abilities[after] is ActivationLimits { Timings: var limits }
                        && (limits.Any(t => t.Kind is not (nameof(TimingKind.OnceEachTurn) or nameof(TimingKind.InstantSpeed)))
                            || state.Activations.GetValueOrDefault($"{obj.Id}:{index}") > 0))
                        continue;
                }
                // "{1}, {t}, sacrifice this artifact: add one mana of any color. Draw a card." (Chromatic Sphere): a filter to any
                // one color that goes with its use, the rest of what it does done with it (spells needing that color were
                // never castable with it).
                else if (tappable && ability.Costs is [PayMana { } sphereCost, TapSelf, ActionCost { Action: Sacrifice { Objects: null or Self } sacrifice }]
                    && (effect is Sequence { Steps: { Count: > 0 } steps } && steps[0] is AddMana first ? (first, steps.Skip(1).ToList()) : (effect as AddMana, new List<Effect>())) is ({ Options: [ManaChoice { Choice: "AnyColor" or "AnyOneColor", Count: null or Fixed { Value: 1 } }] }, var besides)
                    && besides.All(x => x is Draw or GainLife)
                    && ManaCost.Parse(string.Concat(sphereCost.Symbols)) is { HasAlternatives: false, Snow: 0, ManaValue: <= 1 } sphereInput)
                {
                    foreach (var color in Colors.All)
                        yield return new Source(obj.Id, [color], 1, Mixed: [color], Input: sphereInput, AbilityIndex: index, Spends: [sacrifice, .. besides]);
                    break;
                }
                else if (!tappable || ability.Costs.Count != 2 || ability.Costs.OfType<TapSelf>().Count() != 1)
                    continue;
                if (ability.Costs.OfType<PayMana>().FirstOrDefault() is not { } pay)
                    continue;
                // "{1}, {t}: add one mana of any color" (Prophetic Prism, Shimmering Grotto): filters colorless/off-color
                // mana into any single color.
                // ("{2}, {t}: add one mana of any color" (Celestial Prism) costs more than it makes, and is spent where nothing less pays;
                // "{4}, {t}: add four mana in any combination of colors" (Baxter Building): a color for each.)
                var input = ManaCost.Parse(string.Concat(pay.Symbols));
                if (input.HasAlternatives || input.Snow > 0 || input.X > 0)
                    continue;
                if (effect is AddMana { Options: [ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyCombination", Count: null or Fixed { Value: > 0 } } any] })
                {
                    var (count, colors) = ((any.Count as Fixed)?.Value ?? 1, AmongColors(any).Select(x => (Color?)x).ToImmutableArray());
                    if (count == 1 || any.Choice == "AnyCombination")
                        yield return new Source(obj.Id, colors, count, Input: input, AbilityIndex: index, Untapped: untapped, Combines: colors);
                    else
                        foreach (var color in colors)
                            yield return new Source(obj.Id, [color], count, Mixed: [.. Enumerable.Repeat(color, count)], Input: input, AbilityIndex: index, Untapped: untapped);
                    continue;
                }
                var outputs = FilterOutputs(effect, state, player, obj.Id)
                    .Where(made => made.Length > 0).ToList();
                foreach (var made in outputs)
                    yield return new Source(obj.Id, [made[0]], made.Length, Mixed: made, Input: input, AbilityIndex: index, Untapped: untapped,
                        CountsObjects: effect is ForEachOf);
            }
        }
    }

    // Mystic Gate can make any one of three mixes. Cabal Coffers makes a mix sized by its Swamps, and
    // Tarnation Vista makes one mana for each distinct color among its controller's monocolored permanents.
    static IEnumerable<ImmutableArray<Color?>> FilterOutputs(Effect effect, GameState state, PlayerId player, ObjectId source)
    {
        if (effect is ForEachOf { Effect: AddMana { Options: [ManaAmount { Count: null } each] }, Count: CountOf count }
            && Quantities.Evaluate(count, EffectContext.Snapshot(state, player, source)) is > 0 and var times)
        {
            var made = each.Symbols.Select(SymbolColor).ToList();
            if (made.All(x => x.Known))
                yield return [.. Enumerable.Repeat(made, times).SelectMany(x => x).Select(x => x.Color)];
        }
        else if (effect is ForEachOf { Count: DistinctCount { Aspect: "Color" or "Colors", Among: { } among },
            Effect: AddMana { Options: [ManaChoice { Choice: "ThatColor", Count: null or Fixed { Value: 1 } }] } })
        {
            yield return [.. Quantities.ColorsAmong(among, EffectContext.Snapshot(state, player, source)).Select(c => (Color?)c)];
        }
        else if (effect is AddMana { Options: { Count: > 0 } options } && options.All(x => x is ManaAmount { Count: null }))
        {
            foreach (var option in options.Cast<ManaAmount>())
            {
                var made = option.Symbols.Select(SymbolColor).ToList();
                if (made.All(x => x.Known))
                    yield return [.. made.Select(x => x.Color)];
            }
        }
    }

    /// <summary>
    /// Leaves the most colors available: with two Mountains and two Plains, {1}{r} taps a Mountain and a Plains, not both
    /// Mountains. A plain source in the plan (one mana, nothing else it does) is swapped for a plain untapped one while the cost
    /// is still paid and the untapped sources left can make more colors (or the same colors more evenly). Where what's left is as
    /// good either way, what's left keeps the colors the cards in hand ask for (two Islands and a Mountain pay {1}{u} with the
    /// Islands while a red card waits in hand); and then the mana spent is spread across colors: three Plains and an Island pay
    /// {2}{w} with two Plains and the Island, leaving a Plains, rather than leaving the Island for the same one color untapped. Sources that cost life,
    /// set something off, convoke or delve, and the permanent whose ability is being paid for, aren't swapped in.
    /// </summary>
    static void Diversify(List<(Source Source, Color? Color)> plan, ImmutableList<Source> sources, ManaPool pool, ManaCost cost, Purpose purpose, IReadOnlyList<(Color? Key, (int Most, int Total) Value)> wanted, IReadOnlyList<ManaCost> hand = null, GameState state = null)
    {
        // (Not one that costs a card or a permanent: Simian Spirit Guide was exiled to keep a Steam Vents untapped for its colors.)
        bool Plain(Source x) => x.Total == 1 && !x.Snow && !x.Delve && !x.Convoke && x.LifeCost == 0 && x.Mixed.IsDefault && x.Extra.IsDefault && x.Again == 0 && x.Any == 0
            && (x.Riders.IsDefault || x.Riders.Length == 0) && !x.Costly
            // (Nor a creature: a Forest animated by Wind Zendikon was swapped in to keep Thornwood Falls' two colors, and the 2/2
            // flier didn't attack.)
            && !x.Animated
            // (Nor a land with a tap ability of its own: Azcanta, the Sunken Ruin was swapped in for an Island, and its
            // "{2}{u}, {t}: look at the top four" was gone for the turn.)
            && (state is null || !CreatureLand(state, x.Id));
        bool Pays(List<(Source Source, Color? Color)> candidate)
        {
            var made = pool;
            foreach (var (source, color) in candidate)
                foreach (var mana in source.Made(color))
                    made = mana is { } c ? made.Add(c) : made.AddColorless();
            return made.Pay(cost) is not null;
        }
        (int Castable, int Wanted, int Colors, int Reach, int Spread, int WantedAll, int Spent, int SpentSpread) Left(List<(Source Source, Color? Color)> candidate)
        {
            var tapped = candidate.Select(x => x.Source.Id).ToHashSet();
            var left = sources.Where(x => !tapped.Contains(x.Id) && !x.Convoke && !x.Delve).ToList();
            var counts = Colors.All.Select(c => left.Count(x => x.Options.Contains(c))).ToList();
            // Then, only between plans that leave as much: the colors spent, more of them and more evenly.
            var spent = Colors.All.Select(c => candidate.Count(x => x.Color == c)).ToList();
            // More colors first; then the counts more even (fewer of the most common).
            var kept = wanted.Sum(w => Math.Min(w.Value.Most, left.Count(x => x.Options.Contains(w.Key))));
            // Then for every card in hand together: two cards that each want {U} keep two blue sources (Impulse and Mana Leak
            // with two Islands and two Mountains: a Mountain pays the generic).
            var keptAll = wanted.Sum(w => Math.Min(w.Value.Total, left.Count(x => x.Options.Contains(w.Key))));
            // A source that makes more colors kept over one that makes fewer (a Plains taps before Neglected Manor's {w} or
            // {b}): what's left reaches the colors more often, before the counts are compared for evenness.
            // First of all, the cards in hand what's left could cast now: Carrier Thrall's {1}{b} paid with two Swamps, leaving
            // the Forest for Blisterpod's {g}, not with a Swamp and the Forest, leaving a Swamp for nothing.
            var castable = hand?.Count(c => Covers(left, c)) ?? 0;
            return (castable, kept, counts.Count(x => x > 0), counts.Sum(), -counts.Sum(x => x * x), keptAll, spent.Count(x => x > 0), -spent.Sum(x => x * x));
        }
        if (!Pays(plan))
            return;
        // A spell that counts the colors spent on it (converge, sunburst: Bring to Light paid with three colors of five
        // lands that made five) spends as many as it can before anything else is weighed.
        var converge = purpose?.Spell is { } paying && paying.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)
            .Any(x => x is ColorsSpentToCast or ManaSpent { Color: "ColorsOfMana" } or DistinctCount { Among: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.ManaSpent) }] } });
        int Better((int Castable, int Wanted, int Colors, int Reach, int Spread, int WantedAll, int Spent, int SpentSpread) a,
            (int Castable, int Wanted, int Colors, int Reach, int Spread, int WantedAll, int Spent, int SpentSpread) b) =>
            converge && a.Spent != b.Spent ? a.Spent.CompareTo(b.Spent) : a.CompareTo(b);
        for (var round = 0; round < 8; round++)
        {
            var best = Left(plan);
            List<(Source, Color?)> better = null;
            var tapped = plan.Select(x => x.Source.Id).ToHashSet();
            for (var i = 0; i < plan.Count && better is null; i++)
            {
                if (!Plain(plan[i].Source))
                    continue;
                // (Or the same source tapped for another of its colors, for a converge spell paid with every land it has.)
                foreach (var other in sources.Where(x => (!tapped.Contains(x.Id) || converge && x.Id == plan[i].Source.Id) && Plain(x) && purpose?.Activating?.Id != x.Id))
                    foreach (var color in other.Options)
                    {
                        var candidate = plan.ToList();
                        candidate[i] = (other, color);
                        if (Better(Left(candidate), best) > 0 && Pays(candidate))
                        {
                            better = candidate;
                            break;
                        }
                    }
            }
            // A converge spell's colors may need two sources recolored at once (Taiga from {g} to {r} only helps once Badlands
            // goes from {r} to {b}).
            for (var i = 0; i < plan.Count && better is null && converge; i++)
                for (var j = i + 1; j < plan.Count && better is null; j++)
                {
                    if (!Plain(plan[i].Source) || !Plain(plan[j].Source))
                        continue;
                    foreach (var first in plan[i].Source.Options)
                        foreach (var second in plan[j].Source.Options)
                        {
                            var candidate = plan.ToList();
                            candidate[i] = (plan[i].Source, first);
                            candidate[j] = (plan[j].Source, second);
                            if (better is null && Better(Left(candidate), best) > 0 && Pays(candidate))
                                better = candidate;
                        }
                }
            if (better is null)
                return;
            plan.Clear();
            plan.AddRange(better);
        }
    }

    /// <summary>The mana costs of the cards in <paramref name="player"/>'s hand but the one being paid for, but lands' and X costs.</summary>
    static IReadOnlyList<ManaCost> HandCosts(GameState state, PlayerId player, ObjectId? paying) =>
        [.. state.InZone(Zone.Hand, player).Where(x => x.Id != paying && !x.Card.IsLand && x.Card.ManaCost is { X: 0 }).Select(x => x.Card.ManaCost)];

    /// <summary>The most mana <paramref name="player"/> could still spend this turn once <paramref name="plan"/> is paid: what each other source makes, and one more for a land in hand they may still play.</summary>
    static int Within(GameState state, PlayerId player, ImmutableList<Source> sources, List<(Source Source, Color? Color)> plan)
    {
        var tapped = plan.Select(x => x.Source.Id).ToHashSet();
        return sources.Where(x => !tapped.Contains(x.Id)).GroupBy(x => x.Id).Sum(x => x.Max(y => Math.Max(1, y.Total)))
            + (state.Player(player).LandsPlayedThisTurn == 0 && state.InZone(Zone.Hand, player).Any(x => x.Card.IsLand) ? 1 : 0);
    }

    /// <summary>Whether one mana from each of <paramref name="left"/> pays <paramref name="cost"/>'s colored and colorless ({C}) symbols and its value (hybrid as generic).</summary>
    static bool Covers(List<Source> left, ManaCost cost)
    {
        if (left.Count < cost.ManaValue || cost.ManaValue == 0)
            return false;
        // Colorless ({C}, Warping Wail) needs a source that makes colorless, not just any land.
        var needs = cost.Colored.SelectMany(x => Enumerable.Repeat((Color?)x.Key, x.Value))
            .Concat(Enumerable.Repeat((Color?)null, cost.Colorless)).ToList();
        var used = new bool[left.Count];
        bool Assign(int i)
        {
            if (i == needs.Count)
                return true;
            for (var j = 0; j < left.Count; j++)
                if (!used[j] && left[j].Options.Contains(needs[i]))
                {
                    used[j] = true;
                    if (Assign(i + 1))
                        return true;
                    used[j] = false;
                }
            return false;
        }
        return needs.Count <= left.Count && Assign(0);
    }

    /// <summary>
    /// The colored and colorless ({C}) mana the cards in <paramref name="player"/>'s hand ask for, but the one being paid for:
    /// for each kind, the most of it one card's cost has ({1}{u}{u}: two blue; {1}{c}: one colorless) and the total over them all,
    /// hybrid symbols counting for each of their colors. Only of cards that <paramref name="within"/> mana could still cast this
    /// turn: with two Mountains and two Forests, Flesh Burrower's {1}{g} was paid with both Forests to keep {r}{r} for a Fear of
    /// Burning Alive that costs six.
    /// </summary>
    static IReadOnlyList<(Color? Key, (int Most, int Total) Value)> Wanted(GameState state, PlayerId player, ObjectId? paying, int within)
    {
        var wanted = new Dictionary<Color, (int Most, int Total)>();
        var colorless = (Most: 0, Total: 0);
        foreach (var card in state.InZone(Zone.Hand, player).Where(x => x.Id != paying))
        {
            if (card.Card.ManaCost is not { } cost || cost.ManaValue > within)
                continue;
            var each = cost.Colored.ToDictionary(x => x.Key, x => x.Value);
            foreach (var color in cost.Hybrid.SelectMany(h => h))
                each[color] = each.GetValueOrDefault(color) + 1;
            foreach (var (color, count) in each)
            {
                var (most, total) = wanted.GetValueOrDefault(color);
                wanted[color] = (Math.Max(most, count), total + count);
            }
            if (cost.Colorless > 0)
                colorless = (Math.Max(colorless.Most, cost.Colorless), colorless.Total + cost.Colorless);
        }
        var result = wanted.Select(x => ((Color?)x.Key, x.Value)).ToList();
        if (colorless.Total > 0)
            result.Add((null, colorless));
        return result;
    }

    /// <summary>
    /// Sources for the requirements from <paramref name="index"/> on, by backtracking. Requirements that are the same
    /// (three generic symbols) take sources in increasing order, so the search doesn't try every ordering of the same
    /// sources among them, which made a cost that can't be paid take exponentially long to rule out. A source that makes
    /// more than one mana ("add {c}{c}", "add {r}{g}") leaves the rest as <paramref name="spare"/>, which later
    /// requirements take before another source is tapped.
    /// </summary>
    static bool Assign(List<ImmutableArray<Color?>> requirements, int index, ImmutableList<Source> sources, bool[] used, List<(Source, Color?)> plan, int[] chosen, List<Color?> spare, int lifeLeft)
    {
        if (index == requirements.Count)
            return true;

        var requirement = requirements[index];
        var same = index > 0 && requirement.SequenceEqual(requirements[index - 1]);
        // "This mana can't be spent to pay generic mana costs": what the colored symbols, which come first, left of it pays nothing.
        var generic = requirement.Length > Colors.All.Length;
        if (generic && !same && plan.Any(x => x.Item1.ColorsOnly))
        {
            spare = [.. spare];
            foreach (var strict in plan.Where(x => x.Item1.ColorsOnly).SelectMany(x => x.Item1.Made(x.Item2)))
                spare.Remove(strict);
        }
        var extra = spare.FindIndex(x => requirement.Contains(x));
        if (extra >= 0)
        {
            var kept = spare[extra];
            spare.RemoveAt(extra);
            chosen[index] = same ? chosen[index - 1] : -1;
            if (Assign(requirements, index + 1, sources, used, plan, chosen, spare, lifeLeft))
                return true;
            spare.Insert(extra, kept);
            return false;
        }
        var start = same ? chosen[index - 1] + 1 : 0;
        for (var i = start; i < sources.Count; i++)
        {
            if (used[i] || sources[i].LifeCost > lifeLeft || generic && sources[i].ColorsOnly)
                continue;
            // One tap of a permanent: a Forest that makes {g}{g} or {b} is two sources, only one of them used.
            if (!sources[i].Untapped && Enumerable.Range(0, sources.Count).Any(j => used[j] && j != i && !sources[j].Untapped && sources[j].Id == sources[i].Id))
                continue;
            foreach (var option in sources[i].Options)
            {
                // What tapping it for this kind makes; one of them, if any, meets this requirement ("whenever enchanted forest is
                // tapped for mana, its controller adds an additional one mana of the chosen color": its blue pays a {u}).
                var beyond = sources[i].Made(option).ToList();
                var taken = requirement.Contains(option) ? beyond.IndexOf(option) : beyond.FindIndex(requirement.Contains);
                if (taken < 0)
                    continue;
                beyond.RemoveAt(taken);
                used[i] = true;
                chosen[index] = i;
                plan.Add((sources[i], option));
                spare.AddRange(beyond);
                if (Assign(requirements, index + 1, sources, used, plan, chosen, spare, lifeLeft - sources[i].LifeCost))
                    return true;
                spare.RemoveRange(spare.Count - beyond.Count, beyond.Count);
                plan.RemoveAt(plan.Count - 1);
                used[i] = false;
                // (Where it is the mana a trigger adds that paid, what is left over is another for each kind the source is tapped for.)
                if (requirement.Contains(option))
                    break;
            }
        }
        return false;
    }

    public static bool CanPay(GameState state, PlayerId player, ManaCost cost, bool convoke = false, Purpose purpose = null) =>
        PlanFor(state, player, AsPayable(state, player, cost), convoke, purpose, fromSources: false, whether: true) is not null;

    /// <summary>
    /// The life paying <paramref name="cost"/> the way payment would costs the player: each source's life cost and "whenever this
    /// becomes tapped, it deals 1 damage to you" once, and the rider of each painful color it makes (0 when it can't be paid).
    /// </summary>
    public static int LeastPain(GameState state, PlayerId player, ManaCost cost)
    {
        if (Plan(state, player, cost) is not { } plan)
            return 0;
        var once = plan.Select(x => x.Source).DistinctBy(x => x.Id).Sum(x => x.LifeCost + x.TapPain);
        var riders = plan.Sum(x => x.Source.RiderFor(x.Color) is { } rider ? Hurt([(x.Color, rider)]) : 0);
        return once + riders;
    }

    /// <summary>Whether the cost of what <paramref name="purpose"/> is for is better paid from untapped sources than from the pool: an ability that works on the pool ("double the amount of each type of unspent mana you have").</summary>
    public static bool PaysFromSources(Purpose purpose) => purpose?.Ability is DoubleMana;

    /// <summary>More mana than anyone has: such a cost stands for one that can't be paid (a card without a mana cost, an X that is the mana value of no card).</summary>
    const int Unpayable = 1000000;

    /// <summary>The largest X looked for: far more than a game makes, but an end where mana has none.</summary>
    const int LargestX = 1000;

    /// <summary>The largest X for which <paramref name="cost"/> is payable.</summary>
    public static int MaxX(GameState state, PlayerId player, ManaCost cost, Purpose purpose = null, bool convoke = false)
    {
        var x = 0;
        while (x < 30 && CanPay(state, player, cost.WithX(x + 1), convoke, purpose))
            x++;
        if (x < 30 || cost.X == 0)
            return x;
        // Beyond that not one by one: twice as much each time, then halving between what can be paid and what can't.
        var (can, cant) = (x, 2 * x);
        while (cant <= LargestX && CanPay(state, player, cost.WithX(cant), convoke, purpose))
            (can, cant) = (cant, 2 * cant);
        cant = Math.Min(cant, LargestX + 1);
        while (cant - can > 1)
            if ((can + cant) / 2 is var middle && CanPay(state, player, cost.WithX(middle), convoke, purpose))
                can = middle;
            else
                cant = middle;
        return can;
    }
}

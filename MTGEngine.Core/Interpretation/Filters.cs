namespace MTGEngine.Core;

/// <summary>Matching game objects against the IR's object filters: kinds, qualifier words, controller, zone and the predicates the engine understands.</summary>
public static class Filters
{
    static readonly ImmutableHashSet<string> _permanentTypes = ["Artifact", "Battle", "Creature", "Enchantment", "Land", "Planeswalker"];

    const string FaceSeparator = " // ";

    /// <summary>
    /// The names <paramref name="obj"/> has now. A split card or room has both halves' names, except as a spell cast as one
    /// half (fused, it has both); a card with another face (transforming, modal, adventurer, omen) has its front face's,
    /// or the other face's while that face is up or is what was cast; a face-down permanent or spell has none. A token has
    /// the name it was given.
    /// </summary>
    public static IReadOnlyList<string> NamesOf(GameObject obj)
    {
        if (obj is null || obj.FaceDown && obj.Zone is Zone.Battlefield or Zone.Stack)
            return [];
        // A room's names are those of its open doors (709.5).
        if (obj.Zone == Zone.Battlefield && Game.IsRoom(obj) && obj.Chosen(Game.GivenNames) is null)
            return Game.UnlockedDoorNames(obj).ToList();
        var name = obj.Card.Name;
        // "Its name is the last chosen name"; "has all names of nonlegendary creature cards in addition to its name" (Game.GiveNames).
        if (obj.Zone == Zone.Battlefield && obj.Chosen(Game.GivenNames) is { Length: > 0 } given)
            return given[0] == '+' ? given[1..].Split('|').Prepend(name).Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : [given];
        if (string.IsNullOrEmpty(name))
            return [];
        if (!name.Contains(FaceSeparator))
            return [name];
        var faces = name.Split(FaceSeparator);
        var halves = obj.Card.Layout is CardLayout.Split or CardLayout.Room;
        return halves && (obj.Zone != Zone.Stack || obj.WasCastWith("Fused")) ? faces : [faces[0]];
    }

    /// <summary>"With the same name as": two objects have the same name when they have a name in common (rule 201.2a); a nameless one shares none.</summary>
    public static bool SameName(GameObject one, GameObject two) =>
        NamesOf(one) is { Count: > 0 } ones && NamesOf(two).Any(x => ones.Contains(x, StringComparer.OrdinalIgnoreCase));

    /// <summary>"Spells with the chosen name", "a card named X": whether one of the object's names is <paramref name="name"/>.</summary>
    /// <summary>
    /// For a permanent that has left the battlefield, those that left together with it, as they last were: of two attackers
    /// that die at once, neither was attacking alone.
    /// </summary>
    static IEnumerable<GameObject> LeftAlongside(GameState state, GameObject obj)
    {
        if (state.Object(obj.Id) is { Zone: Zone.Battlefield })
            return [];
        var events = state.ThisTurnEventList.ToList();
        var at = events.FindLastIndex(x => x is ZoneMoved { From: Zone.Battlefield } moved && moved.Object == obj.Id);
        if (at < 0)
            return [];
        static bool Leaving(GameEvent x) => x is Destroyed or ZoneMoved { From: Zone.Battlefield };
        var (first, last) = (at, at);
        while (first > 0 && Leaving(events[first - 1]))
            first--;
        while (last < events.Count - 1 && Leaving(events[last + 1]))
            last++;
        return events.GetRange(first, last - first + 1).OfType<ZoneMoved>().Where(x => x.Object != obj.Id).Select(x => state.LastKnownOf(x.Object)).Where(x => x is not null);
    }

    public static bool HasName(GameObject obj, string name) =>
        name is not null && NamesOf(obj).Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// "If this card is in a graveyard, effects from spells named flame burst count it as a card named flame burst": a
    /// card in a graveyard that says so, for a spell with that name.
    /// </summary>
    static bool CountsAsNamedFor(GameObject card, GameObject spell) =>
        card.Zone == Zone.Graveyard && spell.Zone == Zone.Stack
        && card.Card.Abilities.Any(x => x is StaticAbility { Effect: CountsAsNamed { Name: var name } } && HasName(spell, name));

    /// <summary>The card names a card gives a player to name: each half of a split card or room, each face of a card with two.</summary>
    public static IEnumerable<string> NameableNames(CardDefinition card) =>
        string.IsNullOrEmpty(card?.Name) ? [] : card.Name.Split(FaceSeparator);

    /// <summary>A shared characteristic that is one of some card types only: "CardType:Artifact,Creature" ("shares one of those types with it").</summary>
    public const string SharedTypePrefix = "CardType:";

    /// <summary>Of an object's abilities (vocabulary "AbilityPresence"): "with an activated ability that isn't a mana ability", "with mana abilities".</summary>
    public const string NonManaActivatedAbility = "NonManaActivatedAbility", ManaAbility = "ManaAbility", TapActivatedAbility = "TapActivatedAbility", AnyActivatedAbility = "ActivatedAbility";

    /// <summary>A shared characteristic: "that could produce any type of mana that land could produce".</summary>
    public const string ManaType = "ManaType";

    /// <summary>Whether <paramref name="obj"/> satisfies <paramref name="filter"/>, read from the point of view of <paramref name="you"/> (the controller of the ability) and <paramref name="source"/> (the object it's on).</summary>
    public static bool Matches(GameState state, ObjectFilter filter, GameObject obj, PlayerId you, ObjectId? source, ObjectId? other = null, bool withStatics = true, EffectContext ctx = null, Characteristics known = null)
    {
        if (other is { } excluded && obj.Id == excluded)
            return false;

        if (filter is null)
            return true;

        // "Target artifact creature or black creature", "creatures and nonbasic lands": a list of kinds read as alternatives.
        if (Alternatives(filter) is { } alternatives)
        {
            foreach (var alternative in alternatives)
                if (Matches(state, alternative, obj, you, source, other, withStatics, ctx, known))
                    return true;
            return false;
        }

        var traits = known ?? Characteristics.Of(state, obj, withStatics);

        // "Enchant creature card in a graveyard", "a copy of any land card in a graveyard": a card, and of one of those types (not
        // either); other lists are alternatives ("target spell or permanent").
        if (filter.Kinds is { Count: > 1 } typed && typed.FirstOrDefault(x => x is { Vocabulary: nameof(ObjectKind), Value: nameof(ObjectKind.Card) }) is { } card
            && typed.Any(x => x.Vocabulary == "CardType"))
        {
            if (!KindMatches(card, obj, traits, state) || !typed.Where(x => x != card).Any(kind => KindMatches(kind, obj, traits, state)))
                return false;
        }
        else if (filter.Kinds is { Count: > 0 } kinds && !kinds.Any(kind => KindMatches(kind, obj, traits, state)))
            return false;

        // "The second spell you cast each turn": count what its controller cast before it this turn that fits the rest of the filter.
        if (filter.Qualifiers?.FirstOrDefault(q => q.Vocabulary == "SpellOrdinal") is { } ordinal)
        {
            var wanted = ordinal.Quality switch { "First" => 1, "Second" => 2, "Third" => 3, "Fourth" => 4, _ => 0 };
            var rest = filter with { Qualifiers = filter.Qualifiers.Where(q => q != ordinal).ToList() };
            if (!Matches(state, rest, obj, you, source, other, withStatics, ctx))
                return false;
            if (wanted == 0)
                return true;
            // "If it was the second spell you cast this turn", of a permanent: it was cast this turn at all.
            if (obj.Zone != Zone.Stack && !state.ThisTurnEventList.OfType<SpellCast>().Any(x => x.Item.Spell == obj.Id))
                return ordinal.Negated;
            // "The second spell cast this turn": counted among every player's.
            var anyone = filter.Qualifiers.Any(q => q is { Vocabulary: "SpellTurnScope", Quality: "ThisTurnByAnyone" });
            // Before its latest casting: a card cast twice this turn (Cut, countered, then Ribbons from the graveyard by aftermath)
            // was its controller's first spell only the first time.
            var casts = state.ThisTurnEventList.OfType<SpellCast>().ToList();
            var latest = casts.FindLastIndex(x => x.Item.Spell == obj.Id);
            // ("The first spell you cast from your graveyard each turn" (Sevinne): how each was cast, forgotten once it left the stack.)
            var before = casts.Take(latest < 0 ? casts.Count : latest)
                .Count(x => (anyone || x.Item.Controller == obj.Controller) && state.AsCast(x) is { } spell
                    // Of a permanent that was a spell, every spell before it counts; of a spell, those the rest of the filter fits.
                    && (obj.Zone != Zone.Stack || Matches(state, rest with { Zone = null }, spell with { Zone = Zone.Stack, Controller = x.Item.Controller, CastWith = OptionsOf(state, x) ?? spell.CastWith }, you, source,
                        // ("The first otter spell other than {this} you've cast this turn" (Alania): this one isn't counted.)
                        other, withStatics, ctx)));
            return before + 1 == wanted != ordinal.Negated;
        }

        // "Instant and sorcery cards" names two types no card has both of: either will do.
        var qualifiers = filter.Qualifiers ?? [];
        var eitherSpellType = qualifiers.Count(q => q.Vocabulary == "CardType" && !q.Negated && q.Quality is "Instant" or "Sorcery") == 2;
        foreach (var qualifier in qualifiers)
            if (eitherSpellType && qualifier.Vocabulary == "CardType" && !qualifier.Negated && qualifier.Quality is "Instant" or "Sorcery")
            {
                if (!traits.Types.Contains("Instant") && !traits.Types.Contains("Sorcery"))
                    return false;
            }
            // "Cast a spell from among them": one of the cards the previous step left; "from among cards exiled with this".
            else if (qualifier.Vocabulary == "FromAmongCards")
            {
                var among = qualifier.Quality switch
                {
                    "AmongThem" => ctx?.Last?.Any(x => x.IsObject && x.Object == obj.Id) == true,
                    "AmongExiledWithThis" => obj.Zone == Zone.Exile && ExileLinks.Of(state, source, ctx).Any(x => x.Card == obj.Id && x.CardZoneChanges == obj.ZoneChangeCount),
                    // "That player exiles it. They may cast a spell from among other cards exiled with this artifact" (Knowledge Pool): not the spell just exiled.
                    "AmongOtherExiledWithThis" => obj.Zone == Zone.Exile && ctx?.TriggerSubject?.Object != obj.Id && ExileLinks.Of(state, source, ctx).Any(x => x.Card == obj.Id && x.CardZoneChanges == obj.ZoneChangeCount),
                    // "Spend this mana only to cast the last card exiled with this artifact": the card it last exiled, where it went since (a spell now).
                    "LastExiledWithThis" => ExileLinks.Of(state, source, ctx).LastOrDefault()?.Card == obj.Id,
                    // "That player returns the cards they exiled this way": those of them the acting player exiled.
                    "AmongExiledWithThisByThem" => obj.Zone == Zone.Exile && ExileLinks.Of(state, source, ctx).Any(x => x.Card == obj.Id && x.CardZoneChanges == obj.ZoneChangeCount && x.By == ctx?.Acting),
                    _ => false,
                };
                if (among == qualifier.Negated)
                    return false;
            }
            else if (!QualifierMatches(qualifier, obj, traits, source, state, ctx))
                return false;

        if (filter.Controller is { } controlled)
        {
            // "Target creature of an opponent's choice they control": "they" is the player who chooses.
            var whose = controlled.Player is Reference { Binding: null, Text: "they" or "their" or "them" } && filter.With?.OfType<ChosenBy>().FirstOrDefault() is { } chosenBy
                ? chosenBy.Player : controlled.Player;
            var players = ctx is not null ? Resolver.Players(whose, ctx) : Resolver.Players(state, whose, you, source);
            var owner = controlled.Relation == "Own" ? obj.Owner : obj.Controller;
            var holds = controlled.Relation switch
            {
                // "Target permanent you both own and control", "target permanent you own or control", "each battle they protect".
                "BothOwnAndControl" => players.Contains(obj.Owner) && players.Contains(obj.Controller),
                "OwnOrControl" => players.Contains(obj.Owner) || players.Contains(obj.Controller),
                // "Each creature you control but don't own".
                "ControlButDontOwn" => players.Contains(obj.Controller) && !players.Contains(obj.Owner),
                "Protect" => Game.ProtectorOf(obj) is { } protector && players.Contains(protector),
                _ => players.Contains(owner),
            };
            if (holds == controlled.Negated)
                return false;
        }

        if (filter.Zone is { } zone)
        {
            if (!ZoneMatches(state, zone, obj, you, ctx))
                return false;
        }
        else if (filter.Kinds is null || filter.Kinds.All(x => x.Vocabulary != nameof(ObjectKind) || x.Value is nameof(ObjectKind.Permanent) or nameof(ObjectKind.Any)))
        {
            // A filter with no zone describes permanents, unless it names cards or spells, or says it isn't one ("a creature card not on the battlefield").
            if (obj.Zone != Zone.Battlefield && !(filter.Kinds?.Any(x => x.Value is nameof(ObjectKind.Spell) or nameof(ObjectKind.Card) or nameof(ObjectKind.Source) || x.Vocabulary == "StackAbilityKind" && obj.Zone == Zone.Stack) ?? false)
                && filter.Qualifiers?.Any(x => x is { Quality: nameof(Distinction.NotOnTheBattlefield), Negated: false }) != true)
                return false;
        }

        foreach (var predicate in filter.With ?? [])
            if (predicate is HasExtreme extreme)
            {
                if (!IsExtreme(state, filter, extreme, obj, traits, you, source, ctx))
                    return false;
            }
            // "The number of creatures you control that share a creature type with it" (Mana Echoes), "creatures that share a color with
            // equipped creature" (Konda's Banner): it does with itself, unless they are "other" ones.
            else if (!PredicateMatches(state, predicate, obj, traits, you, source, ctx, withStatics,
                sharesWithItself: other is null && filter.Qualifiers?.Any(x => x is { Quality: nameof(Distinction.Other), Vocabulary: nameof(Distinction) }) != true))
                return false;

        return true;
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ObjectFilter, List<ObjectFilter>> _alternatives = new();

    /// <summary>
    /// A filter whose predicates list kinds (<see cref="QualifiedKind"/>) as the filters it is one of; null when it lists none.
    /// The lowering hoists the first item's qualifiers into the filter's own: "artifact creature or black creature" is
    /// [artifact] with (creature | black creature); "enchantment, tapped artifact, or tapped creature" is [enchantment, tapped]
    /// with (artifact | tapped creature), the qualifier the last two share hoisted along with the first item; "a basic land card
    /// or gate card" is [basic land] with (gate); "creatures and nonbasic lands" is creature with (nonbasic land), and "spell or
    /// nonland permanent" is spell/permanent with (nonland permanent), the kind an alternative narrows dropped from the rest.
    /// </summary>
    public static List<ObjectFilter> Alternatives(ObjectFilter filter)
    {
        if (filter.With is not { Count: > 0 } with || !with.Any(x => x is QualifiedKind))
            return null;
        return _alternatives.GetValue(filter, Split);

        static List<ObjectFilter> Split(ObjectFilter filter)
        {
            var kinds = filter.With.OfType<QualifiedKind>().ToList();
            var others = filter.With.Where(x => x is not QualifiedKind).ToList();
            var rest = filter with { With = others.Count == 0 ? null : others };
            ObjectFilter Of(Term kind, IEnumerable<Qualifier> qualifiers, IReadOnlyList<Predicate> with = null) =>
                rest with { Kinds = [kind], Qualifiers = qualifiers.ToList(), With = with is null ? rest.With : [.. others, .. with] };
            var top = filter.Qualifiers ?? [];
            // "A knight, aura, equipment, or legendary artifact card" (Acclaimed Contender): "card" is the noun of the list, and not one of its kinds.
            if (filter.Kinds is [{ Value: nameof(ObjectKind.Card) }] && top.Count == 0 && kinds.Count > 1)
                return kinds.Select(x => rest with { Qualifiers = [new Qualifier(x.Kind.Value, Vocabulary: x.Kind.Vocabulary), .. x.Qualifiers] }).ToList();
            if (filter.Kinds is { Count: > 0 } || kinds.Count == 1)
            {
                var narrowed = filter.Kinds?.Where(k => !kinds.Any(x => x.Kind.Value == k.Value)).ToList();
                var first = filter.Kinds is { Count: > 0 } && narrowed.Count == 0 ? [] : new List<ObjectFilter> { rest with { Kinds = filter.Kinds is null ? null : narrowed } };
                return [.. first, .. kinds.Select(x => Of(x.Kind, x.Qualifiers, x.With))];
            }
            static bool Same(Qualifier a, Qualifier b) => a.Quality == b.Quality && a.Negated == b.Negated;
            var shared = kinds[^1].Qualifiers;
            if (shared.Count > 0 && shared.All(s => top.Any(t => Same(s, t))) && top.Count > shared.Count)
                return
                [
                    rest with { Qualifiers = top.Where(t => !shared.Any(s => Same(s, t))).ToList() },
                    Of(kinds[0].Kind, [.. kinds[0].Qualifiers, .. shared]),
                    .. kinds.Skip(1).Select(x => Of(x.Kind, x.Qualifiers)),
                ];
            return [Of(kinds[0].Kind, [.. top, .. kinds[0].Qualifiers]), .. kinds.Skip(1).Select(x => Of(x.Kind, x.Qualifiers))];
        }
    }

    /// <summary>"The creature with the greatest power among creatures you control", "each creature with the least toughness": the most (or least) among the filter's other matches, ties included.</summary>
    static bool IsExtreme(GameState state, ObjectFilter filter, HasExtreme extreme, GameObject obj, Characteristics traits, PlayerId you, ObjectId? source, EffectContext ctx)
    {
        if (_comparing > 2)
            return false;
        // A mana value is the card's own: no other "greatest" effect changes it, so none is judged again while the others'
        // are measured (Favor of the Mighty: each creature measured every other three deep, and a dozen of them took minutes).
        var deeper = extreme.Characteristic == "ManaValue" ? 3 : 1;
        _comparing += deeper;
        try
        {
            var rest = filter with { With = filter.With.Where(x => x is not HasExtreme).ToList() };
            var among = extreme.Among is ObjectSelector { Filter: var amongFilter } ? amongFilter : rest;
            // "The creature card in your graveyard with the greatest power": measured among the cards where it is.
            var pool = obj.Zone == Zone.Battlefield ? state.Battlefield : state.All.Where(x => x.Zone == obj.Zone);
            // "With the greatest power among creatures that player controls" (Kraven the Hunter): the player who controls the one judged.
            if (among.Controller is { Player: Reference { Binding: null }, Relation: "Control", Negated: false })
                (among, pool) = (among with { Controller = null }, pool.Where(x => x.Controller == obj.Controller));
            var values = pool.Where(x => Matches(state, among, x, you, source, ctx: ctx)).Select(x => CharacteristicValue(extreme.Characteristic, x, Characteristics.Of(state, x))).ToList();
            var mine = CharacteristicValue(extreme.Characteristic, obj, traits);
            if (values.Count == 0)
                return true;
            // "A creature with the greatest power among creatures target opponent controls" (Fall of the Impostor): one of those, not
            // another that is as strong. (What has left the battlefield isn't there any more to be one.)
            if (extreme.Among is ObjectSelector && obj.Zone == Zone.Battlefield && state.Object(obj.Id) is { Zone: Zone.Battlefield } && !Matches(state, among, obj, you, source, ctx: ctx))
                return false;
            return extreme.Which is "Least" or "Lowest" or "Smallest" ? mine <= values.Min() : mine >= values.Max();
        }
        finally { _comparing -= deeper; }
    }

    public static bool KindMatches(Term kind, GameObject obj, Characteristics traits, GameState state = null) =>
        kind.Vocabulary switch
        {
            "TokenWord" => obj.IsToken,
            // "That spell or ability": what's on the stack.
            "StackObjectKind" => obj.Zone == Zone.Stack,
            // "Outlaws": assassins, mercenaries, pirates, rogues and warlocks.
            "CreatureTypeGroup" => kind.Value == "Outlaw" && traits.Subtypes.Any(_outlaws.Contains),
            // "If it was historic": an artifact, a legendary or a saga.
            "CardGroup" => QualifierMatches(new Qualifier(kind.Value, Vocabulary: "CardGroup"), obj, traits, null, state),
            // "If that land was nonbasic".
            "CardAspectWord" => kind.Value switch { "Nonbasic" => traits.Supertypes?.Contains("Basic") != true,
                // "Unless that land had a nonbasic land type": a desert, a gate, one of urza's.
                "NonbasicLandType" => traits.Subtypes.Any(x => Characteristics.IsLandType(x) && x is not ("Plains" or "Island" or "Swamp" or "Mountain" or "Forest")), "Token" => obj.IsToken, _ => false },
            "PlayerIdentity" => false,
            nameof(ObjectKind) => kind.Value switch
            {
                nameof(ObjectKind.Any) => true,
                // (A copy of a card made to be cast is one, until it's cast: "you may cast any number of the copies".)
                nameof(ObjectKind.Card) => obj.Zone != Zone.Battlefield && obj.Zone != Zone.Stack && (!obj.IsToken || Game.IsCardCopy(obj)),
                // "The copy", "the copies": what a copying step made, a copy of a spell or of a card (both tokens).
                nameof(ObjectKind.Copy) => obj.IsToken,
                nameof(ObjectKind.Permanent) => obj.Zone == Zone.Battlefield,
                nameof(ObjectKind.Spell) => obj.Zone == Zone.Stack,
                nameof(ObjectKind.Token) => obj.IsToken,
                nameof(ObjectKind.Source) => true,
                nameof(ObjectKind.Player) => false,
                _ => false,
            },
            "CardType" when kind.Value == nameof(ObjectKind.Permanent) => obj.Zone == Zone.Battlefield,
            "CardType" => traits.Types.Contains(kind.Value),
            "CreatureType" => traits.IsOfNamedType(kind.Value),
            "LandType" or "PermanentSubtype" or "PlaneswalkerType" or "ArtifactType" or "EnchantmentType" or "SpellSubtype" => traits.Subtypes.Contains(kind.Value),
            "Supertype" => (traits.Supertypes ?? obj.Card.Supertypes).Contains(kind.Value),
            "PermanentKind" => traits.Types.Contains(kind.Value) || traits.Subtypes.Contains(kind.Value),
            "PermanentDesignation" => Designated(state, obj, kind.Value),
            "ManaColor" => Colors.OfName(kind.Value) is { } color ? traits.Colors.Contains(color) : kind.Value == "Colorless" && traits.Colors.Count == 0,
            "TapState" => kind.Value == "Tapped" ? obj.Tapped : !obj.Tapped,
            // "The copy", "the copies", "that spell": a pool the resolver supplies (what the copying step made).
            "RetargetedObject" or "CopiedSpell" => true,
            // "Target spell or ability": the spells; abilities on the stack are candidates of their own (Game.StackAbilities).
            "StackAbilityKind" => kind.Value.Contains("Spell") && obj.Zone == Zone.Stack,
            "SourceNoun" => kind.Value != nameof(ObjectKind.Spell) || obj.Zone == Zone.Stack,
            "CombatState" => kind.Value switch { "Attacking" => obj.Attacking, "Blocking" => obj.Blocking is not null, _ => false },
            _ => false,
        };

    /// <summary>The designations the engine tracks: equipped, enchanted, face down, monstrous, modified.</summary>
    /// <summary>The places a "cast from …" may name beyond one zone.</summary>
    public static readonly ImmutableHashSet<string> CastFromPlaces = ["Graveyard", "Exile", "Hand", "Library", "GraveyardOrExile", "GraveyardsOrExile", "AnywhereButHand"];

    /// <summary>The options a spell cast this turn was cast with, as that casting chose them.</summary>
    static ImmutableHashSet<string> OptionsOf(GameState state, SpellCast cast)
    {
        var events = state.ThisTurnEventList;
        for (var i = events.FindIndex(x => ReferenceEquals(x, cast)) - 1; i >= 0; i--)
            if (events[i] is CastOptionsChosen chosen && chosen.Spell == cast.Item.Spell)
                return chosen.Options;
        return null;
    }

    /// <summary>Whether a spell was cast from where <paramref name="from"/> names: one zone, "graveyards or exile", "anywhere other than your hand".</summary>
    static bool SpellCastFrom(GameObject spell, string from) =>
        from switch
        {
            "GraveyardOrExile" or "GraveyardsOrExile" => spell.WasCastWith("FromGraveyard") || spell.WasCastWith("FromExile"),
            "AnywhereButHand" => spell.CastWith?.Any(x => x.StartsWith("From", StringComparison.Ordinal) && x != "FromHand") == true,
            _ => spell.WasCastWith("From" + from),
        };

    /// <summary>
    /// Whether something attached is there as an aura: printed as one, or made one by an effect, as a bestowed creature is
    /// (Kestia, the Cultivator). Whatever is attached is an aura, an equipment or a fortification, and the other two are told by the card.
    /// </summary>
    internal static bool IsAuraOnIt(GameObject attached) =>
        attached.Card.IsAura || !attached.Card.IsEquipment && !attached.Card.IsFortification && !attached.Card.IsArtifact;

    public static readonly ImmutableHashSet<string> Designations = ["Haunted", "RingBearer", "Equipped", "Fortified", "Enchanted", "Commander", "FaceDown", "Manifested", "FaceUp", "Transformed", "Monstrous", "Modified", "Saddled", "Harnessed", "Prepared", "Bargained", "Renowned", "Suspected", "Goaded", "Solved", "Warped", "Plotted"];

    public static bool Designated(GameState state, GameObject obj, string designation)
    {
        bool Attached(Func<GameObject, bool> kind) => state?.Battlefield.Any(x => x.AttachedTo == obj.Id && kind(x)) == true;
        return designation switch
        {
            // An artifact attached to it that isn't an aura or a fortification is one an effect made an equipment ("each noncreature,
            // non-equipment artifact is an equipment with equip {x}"), read so without its layered types, which could depend on this.
            "Equipped" => Attached(x => x.Card.IsEquipment || x.Card.IsArtifact && !x.Card.IsAura && !x.Card.IsFortification),
            // "Your commander": a two-player game without commanders has none.
            "Commander" => false,
            // A card in exile haunts it, as it is now.
            "Haunted" => state is not null && state.All.Any(x => x.Zone == Zone.Exile && x.Chosen("Haunting") == $"{obj.Id.Value}:{obj.ZoneChangeCount}"),
            "Fortified" => Attached(x => x.Card.IsFortification),
            "Enchanted" => Attached(IsAuraOnIt),
            "FaceDown" => obj.FaceDown,
            "Manifested" => obj.Chosen("Manifested") is not null,
            "FaceUp" => !obj.FaceDown,
            // "If this spell was bargained": the cast recorded the sacrifice.
            "Bargained" => obj.WasCastWith("Bargained"),
            "Transformed" => obj.Transformed,
            "Saddled" => state is not null && obj.Chosen("SaddledTurn") == state.Turn.ToString(),
            "Prepared" => Game.IsPrepared(obj),
            // Its controller's Ring-bearer (Game.TemptWithRing).
            "RingBearer" => state is not null && Game.RingLevel(state, obj) > 0,
            "Renowned" => obj.CountersOf("renowned") > 0 || obj.Chosen("Renowned") == "true",
            // A Case that has been solved: recorded on the permanent as it's solved.
            "Solved" => obj.Chosen("Solved") == "true",
            // A harnessed permanent: recorded as it's harnessed ("once harnessed, its ∞ ability is active").
            "Harnessed" => obj.Chosen("Harnessed") == "true",
            // A plotted card: in exile, with the turn it was plotted recorded.
            "Plotted" => obj.Zone == Zone.Exile && obj.Chosen("PlottedTurn") is not null,
            // A warped card: exiled by warp's end-step trigger, castable from exile on a later turn (Game.ExileForLater).
            "Warped" => obj.Zone == Zone.Exile && obj.Chosen("CastableFromExileAfter") is not null,
            "Suspected" => state is not null && state.Temporary.Any(x => x.Target == obj.Id && x.Restrictions?.Contains("Suspected") == true && x.ActiveIn(state)),
            "Goaded" => state is not null && state.Temporary.Any(x => x.Target == obj.Id && x.Restrictions?.Contains("Goaded") == true && x.ActiveIn(state))
                || state is not null && Characteristics.ActiveStatics(state).Any(x => x.Effect is MustCombat { Goaded: true, Objects: ObjectSelector { Filter: { } goaded } named } && !(named.Other && x.Source.Id == obj.Id)
                    // "Enchanted creature … is goaded": the one this aura is on, not whatever is enchanted.
                    && (named.Quantifier != Quantifier.Attached || x.Source.AttachedTo == obj.Id)
                    && Matches(state, goaded, obj, x.Source.Controller, x.Source.Id, ctx: EffectContext.Snapshot(state, x.Source.Controller, x.Source.Id))),
            "Monstrous" => obj.CountersOf("monstrous") > 0,
            // One that has left the battlefield: as it last was there, what was attached to it since fallen off.
            "Modified" => obj.Chosen(ModifiedAsItLeft) == "true" || obj.CountersInAll > 0 || Attached(x => x.Card.IsEquipment || IsAuraOnIt(x) && x.Controller == obj.Controller),
            _ => false,
        };
    }

    /// <summary>
    /// The creatures being declared as attackers or blockers while their taxes are paid (Game.AfterAttackTaxes): "an untapped creature
    /// you control not declared as an attacking or blocking creature this combat" isn't one of them.
    /// </summary>
    [ThreadStatic] internal static HashSet<ObjectId> DeclaringAttackers;
    [ThreadStatic] internal static HashSet<ObjectId> DeclaringBlockers;

    /// <summary>
    /// Whether a spell would destroy a land <paramref name="you"/> control: a Destroy among its effects that targets one, or whose
    /// objects, untargeted, include one.
    /// </summary>
    public static bool WouldDestroyLandOf(GameState state, GameObject spell, PlayerId you)
    {
        if (spell.Zone != Zone.Stack)
            return false;
        var lands = state.Battlefield.Where(x => x.Controller == you && Characteristics.Of(state, x).Types.Contains("Land")).ToList();
        if (lands.Count == 0)
            return false;
        var item = state.Stack.FirstOrDefault(x => x.Source == spell.Id || x.Spell == spell.Id);
        foreach (var destroy in (item?.Effects ?? [.. spell.Card.SpellEffects]).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Destroy>())
            switch (destroy.Objects)
            {
                case ObjectSelector { Quantifier: Quantifier.Target }:
                    if (item?.Targets.Any(t => t.IsObject && lands.Any(l => l.Id == t.Object)) == true)
                        return true;
                    break;
                case ObjectSelector { Filter: { } wanted }:
                    if (lands.Any(l => Matches(state, wanted with { Zone = null }, l, spell.Controller, spell.Id)))
                        return true;
                    break;
            }
        return false;
    }

    public static bool QualifierMatches(Qualifier qualifier, GameObject obj, Characteristics traits, ObjectId? source, GameState state = null, EffectContext ctx = null)
    {
        var holds = qualifier.Vocabulary switch
        {
            // "Permanent card": an artifact, battle, creature, enchantment, land or planeswalker card (not a sorcery or instant,
            // even when a library search checks the card as though on the battlefield: Search for Glory).
            "CardType" when qualifier.Quality == nameof(ObjectKind.Permanent) => traits.Types.Overlaps(_permanentTypes),
            "CardType" => traits.Types.Contains(qualifier.Quality),
            "CreatureType" => traits.IsOfNamedType(qualifier.Quality),
            // "A card that has an adventure", whichever half of it is looked at.
            "PermanentSubtype" when qualifier.Quality == "Adventure" && obj.Zone != Zone.Stack => obj.Card.Layout == CardLayout.Adventure,
            "LandType" or "PermanentSubtype" or "PlaneswalkerType" or "ArtifactType" or "EnchantmentType" or "SpellSubtype" => traits.Subtypes.Contains(qualifier.Quality),
            // A subtype as the card has it, before any effect adds one: "non-equipment" in a static that makes such artifacts equipment, read
            // where the count can't see the static's own effect undone (Bludgeon Brawl's pump).
            "PrintedSubtype" => obj.Card.Subtypes.Contains(qualifier.Quality),
            "Supertype" => (traits.Supertypes ?? obj.Card.Supertypes).Contains(qualifier.Quality),
            // "Colorless creature", "permanents that are one or more colors" (not colorless): no color at all.
            "ManaColor" => Colors.OfName(qualifier.Quality) is { } color ? traits.Colors.Contains(color) : qualifier.Quality == "Colorless" && traits.Colors.Count == 0,
            "ColorCount" or "Colorfulness" => qualifier.Quality switch
            {
                "Colorless" => traits.Colors.Count == 0,
                "Monocolored" => traits.Colors.Count == 1,
                "ExactlyTwo" => traits.Colors.Count == 2,
                "ExactlyThree" => traits.Colors.Count == 3,
                "Multicolored" => traits.Colors.Count > 1,
                "OneOrMoreColors" => traits.Colors.Count > 0,
                _ => false,
            },
            // "A kicked spell": cast with its kicker paid. "Each turn", of "the first spell you cast each turn", scopes the ordinal.
            // "A modal spell": one cast with its modes chosen (Game.ModesChosenPrefix).
            "SpellStatus" => qualifier.Quality switch
            {
                "Kicked" => obj.WasCastWith("Kicked"),
                // "A spell using teamwork".
                "Teamwork" => obj.WasCastWith("Teamwork"),
                // "That mana from a treasure was spent to cast."
                "ManaFromTreasure" or "ManaFromArtifact" => obj.WasCastWith(qualifier.Quality),
                "Modal" => obj.CastWith?.Any(x => x.StartsWith(Game.ModesChosenPrefix, StringComparison.Ordinal)) == true,
                _ => false,
            },
            "SpellTurnScope" => true,
            // "A land that could produce {c}": tapped or not.
            "LandProduction" => qualifier.Quality == "CouldProduceColorless" && state is not null && ManaPayment.Produces(state, obj).Contains(null),
            "TapState" => qualifier.Quality == "Tapped" ? obj.Tapped : !obj.Tapped,
            "CardHistory" => qualifier.Quality == "LastDrawnThisTurn" && state is not null && state.ThisTurnEventList.OfType<Drew>().LastOrDefault(x => x.Player == (ctx?.Controller ?? obj.Owner) && x.Card is not null)?.Card == obj.Id,
            "CardState" => qualifier.Quality switch { "FaceDown" => obj.FaceDown, "FaceUp" => !obj.FaceDown, "Foretold" => obj.Chosen("ForetoldTurn") is not null, "DoubleFaced" => obj.Card is { Back: not null, Layout: CardLayout.Transform or CardLayout.Modal }, _ => false },
            "CombatState" => qualifier.Quality switch
            {
                "Attacking" => obj.Attacking || DeclaringAttackers?.Contains(obj.Id) == true,
                "Blocking" => obj.Blocking is not null || DeclaringBlockers?.Contains(obj.Id) == true,
                "Blocked" => state is not null && History.WasBlocked(state, obj.Id),
                // No attacker is blocked or unblocked before blockers are declared (509.1h).
                "Unblocked" => obj.Attacking && (state is null || state.Step >= Step.DeclareBlockers && !History.WasBlocked(state, obj.Id)),
                // "As long as it's attacking alone": attacking, and no other creature is.
                // "Another target creature attacking the same player or planeswalker": as the ability's source is.
                "AttackingTheSame" => obj.Attacking && state is not null && source is { } alongside && (state.Object(alongside) is { Zone: Zone.Battlefield } beside ? beside : state.LastKnownOf(alongside)) is { Attacking: true } attacker
                    && Game.AttackTargetOf(state, obj) is { } attacked && attacked == Game.AttackTargetOf(state, attacker),
                "AttackingAlone" => obj.Attacking && (state is null || !state.Battlefield.Concat(LeftAlongside(state, obj)).Any(x => x.Attacking && x.Id != obj.Id)),
                "BlockingAlone" => obj.Blocking is not null && (state is null || !state.Battlefield.Concat(LeftAlongside(state, obj)).Any(x => x.Blocking is not null && x.Id != obj.Id)),
                _ => false,
            },
            nameof(ObjectKind) => qualifier.Quality switch
            {
                nameof(ObjectKind.Token) => obj.IsToken,
                nameof(ObjectKind.Permanent) => obj.Zone == Zone.Battlefield,
                _ => false,
            },
            "Distinction" => qualifier.Quality switch
            {
                nameof(Distinction.Other) => obj.Id != (ctx?.OtherThan ?? source),
                // "Cards named {this}" (a token that has died, Gruff Triplets, among them: as it last was).
                nameof(Distinction.NamedThis) => source is { } named && (state?.Object(named) ?? state?.LastKnownOf(named)) is { } self && (SameName(obj, self) || CountsAsNamedFor(obj, self)),
                // "The creature with the greatest toughness or tied for it": ties count already (see IsExtreme).
                nameof(Distinction.OrTied) => true,
                nameof(Distinction.NotOnTheBattlefield) => obj.Zone != Zone.Battlefield,
                // "Counter target spell if it would destroy a land you control" (you: the source's controller).
                nameof(Distinction.WouldDestroyLandYouControl) => state?.Object(source ?? default)?.Controller is { } you && WouldDestroyLandOf(state, obj, you),
                _ => false,
            },
            "Keyword" => qualifier.Quality switch
            {
                "ProtectionFromAnyColor" => traits.Keywords.Any(k => k.StartsWith("Protection", StringComparison.OrdinalIgnoreCase)),
                "ChosenKeyword" => ctx?.Source is { } kwSrc && state?.Object(kwSrc)?.Chosen("Option") is { } chosenKw
                    && chosenKw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Any(traits.HasKeyword),
                _ => traits.HasKeyword(qualifier.Quality),
            },
            // "Historic" (artifacts, legendaries and sagas), "outlaw" (assassins, mercenaries, pirates, rogues and warlocks).
            "CardGroup" => qualifier.Quality switch
            {
                "Historic" => traits.Types.Contains("Artifact") || obj.Card.Supertypes.Contains("Legendary") || traits.Subtypes.Contains("Saga"),
                "Outlaw" => traits.Subtypes.Overlaps(_outlaws),
                _ => false,
            },
            // "Up to one other target creature"; "one or more target creatures" (how many is the selector's).
            "CountSuffix" => qualifier.Quality switch
            {
                "Other" => obj.Id != source,
                "OrMore" => true,
                _ => false,
            },
            // "A card at random": how it's picked (Resolver), not which cards qualify.
            "Manner" => true,
            // "Abilities", "an ability": the kind of thing, read with what it's an ability of.
            "AbilitiesWord" => true,
            // "Creatures with no abilities": neither abilities nor keywords, as they are now.
            "AbilityPresence" when qualifier.Quality == "NoAbilities" => traits is { } now
                ? now.Abilities.Count == 0 && now.Keywords.Count == 0
                : obj.Card.Abilities.Count == 0,
            // "Each land with an activated ability that isn't a mana ability" (one that works only from another zone, as
            // cycling does, is had all the same); "lands with mana abilities", the one a basic land type gives among them.
            "AbilityPresence" when qualifier.Quality == NonManaActivatedAbility =>
                (traits?.Abilities ?? obj.Card.Abilities).Any(x => (x is ZoneAbility zoned ? zoned.Ability : x) switch
                {
                    LoyaltyAbility => true,
                    ActivatedAbility activated => !Game.IsManaAbility(activated),
                    _ => false,
                }),
            // "Nonlands with activated abilities": any, mana abilities too, the one a basic land type gives among them.
            "AbilityPresence" when qualifier.Quality == AnyActivatedAbility =>
                traits is { NoIntrinsicMana: false } && traits.Subtypes.Any(x => Colors.OfBasicLandType(x) is not null)
                || (traits?.Abilities ?? obj.Card.Abilities).Any(x => (x is ZoneAbility zoned ? zoned.Ability : x) is ActivatedAbility or LoyaltyAbility),
            // "Activate only if this creature has another activated ability": two or more of them, the one asking among them.
            "AbilityPresence" when qualifier.Quality == "AnotherActivatedAbility" =>
                (traits?.Abilities ?? obj.Card.Abilities).Count(x => (x is ZoneAbility zoned ? zoned.Ability : x) is ActivatedAbility or LoyaltyAbility) >= 2,
            "AbilityPresence" when qualifier.Quality == ManaAbility =>
                traits is { NoIntrinsicMana: false } && traits.Subtypes.Any(x => Colors.OfBasicLandType(x) is not null)
                || (traits?.Abilities ?? obj.Card.Abilities).Any(x => x is ActivatedAbility made && Game.IsManaAbility(made)
                    // A triggered mana ability is one too (605.1b: Gauntlet of Power).
                    || x is TriggeredAbility triggered && ManaPayment.IsManaTrigger(triggered)),
            "AbilityPresence" when qualifier.Quality == TapActivatedAbility =>
                (traits?.Abilities ?? obj.Card.Abilities).Any(x => (x is ZoneAbility zoned ? zoned.Ability : x) is ActivatedAbility activated && activated.Costs.Any(c => c is TapSelf)),
            // Where in its zone a card is, Resolver picks (negated, "all but the bottom card": everything else); every card passes here.
            "Position" => !qualifier.Negated,
            // "The chosen creatures" (pool-supplied when positive); "other creatures" / not-chosen (negated) checks ctx.Chosen.
            "Provenance" => !qualifier.Negated || qualifier.Quality == "Chosen" && ctx?.Chosen?.Contains(TargetRef.Of(obj.Id)) == true,
            // "A source of your choice that shares a color with the mana spent on this activation cost" (colorless mana: none).
            "ManaSpentColor" => ctx?.SpentColors is { } spentOn && (traits?.Colors ?? obj.Card.Colors).Any(spentOn.Contains),
            // "A card exiled with this creature's delve ability": among those its spell's delve exiled (Game.Pay).
            "DelvedBy" => source is { } delver && state.Object(delver)?.Chosen(GameObject.Delved) is { } delved
                && delved.Split(',').Contains(obj.Id.Value.ToString()) && obj.Zone == Zone.Exile,
            // "Enchanted creature": what the selector is attached to. "That isn't enchanted": no aura on it.
            "AttachedBy" => !qualifier.Negated || Designated(state, obj, qualifier.Quality),
            "Kind" => qualifier.Quality == "Token" ? obj.IsToken : qualifier.Quality == "Nontoken" ? !obj.IsToken : false,
            "TokenWord" => qualifier.Quality == "Token" ? obj.IsToken : false,
            "ManaValueParity" => qualifier.Quality switch
            {
                "Even" => obj.ManaValue % 2 == 0,
                "Odd" => obj.ManaValue % 2 != 0,
                "Chosen" => source is { } paritySource && state.Object(paritySource)?.Chosen("OddOrEven") is { } parity && (obj.ManaValue % 2 == 0) == (parity == "Even"),
                _ => false,
            },
            "CounterKind" => true,
            // "Among creatures on the battlefield."
            "BattlefieldScope" => obj.Zone == Zone.Battlefield,
            "PermanentDesignation" => Designated(state, obj, qualifier.Quality),
            // Leftovers and "… this way" name a pool the resolver supplies; within it they hold.
            "CastFrom" => CastFrom(obj, qualifier.Quality),
            // "Each creature you control that you've put one or more +1/+1 counters on this turn" (as the turn's count does,
            // counters put with no one named count as yours).
            "History" when qualifier.Quality == "PlusOneCountersPutOnThisTurn" => state is not null && state.ThisTurnEventList.OfType<CountersChanged>()
                .Any(x => x.Object == obj.Id && x.Kind == "+1/+1" && x.Delta > 0 && (x.By is null || source is { } putter && x.By == state.Object(putter)?.Controller)),
            // "Two cards in your hand drawn this turn": in hand by a draw this turn, not moved anywhere since.
            // "Cards in your graveyard you've surveilled this turn": put there as they were, and not moved since. (The card may be judged as the spell it would be.)
            "History" when qualifier.Quality == "SurveilledThisTurn" => state is not null
                && state.ThisTurnEventList.OfType<Scryed>().Any(x => x.Surveil && x.Player == obj.Owner && x.Bottom.Contains(obj.Id))
                && state.ThisTurnEventList.SkipWhile(x => x is not Scryed { Surveil: true } looked || !looked.Bottom.Contains(obj.Id)).OfType<ZoneMoved>().Count(x => x.Object == obj.Id) == 1,
            "History" when qualifier.Quality == "DrawnThisTurn" => state is not null && obj.Zone == Zone.Hand
                && state.ThisTurnEventList.LastOrDefault(x => x is Drew { Card: { } drawn } && drawn == obj.Id || x is ZoneMoved { Object: var moved } && moved == obj.Id) is Drew,
            // "All merfolk tapped this turn to pay for this creature's abilities": what the costs of its abilities activated this turn took.
            "History" when qualifier.Quality == "PaidForItsAbilitiesThisTurn" => state is not null && source is { } payee
                && state.ThisTurnEventList.OfType<AbilityActivated>().Any(x => x.Item.Source == payee && x.Item.Bindings?.TryGetValue("#cost", out var paid) == true && paid.Contains(TargetRef.Of(obj.Id))),
            // "A creature of their choice that they controlled since the beginning of the turn".
            "History" when qualifier.Quality == "ControlledSinceBeginningOfTurn" => state is not null && History.ControlledSinceTurnBegan(state, obj),
            // "If you've controlled this artifact continuously since the beginning of your most recent turn".
            "History" when qualifier.Quality == "ControlledSinceYourLastTurnBegan" => !obj.EnteredThisTurn,
            // "Each creature dealt damage this turn".
            "DamageHistory" when qualifier.Quality == "DealtDamageThisTurn" => state is null || state.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Target.IsObject && x.Target.Object == obj.Id),
            // "A creature dealt damage this turn by a source you controlled": the damage's source controlled by whoever controls the
            // ability's source (read from the source as it is now; the event keeps no controller).
            "DamageHistory" when qualifier.Quality == "DealtDamageThisTurnByYou" => state is null || source is { } holder && state.Object(holder) is { } you
                && state.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Target.IsObject && x.Target.Object == obj.Id && x.Source is { } dealer && state.Object(dealer) is { } by && by.Controller == you.Controller),
            // "When a creature dealt damage this way dies this turn" (Skeletonize): one the spell that says so has dealt damage.
            "AffectedThisWay" or "DamageHistory" when qualifier.Quality == "DealtDamageThisWay" && source is { } struckBy && state?.Object(struckBy) is { Card.IsPermanentCard: false } =>
                state.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Amount > 0 && x.Source == struckBy && x.Target.IsObject && x.Target.Object == obj.Id) != qualifier.Negated,
            "AffectedThisWay" => !qualifier.Negated,
            "LeftoverCards" or "DamageHistory" or "ThisWayAction" or "Payable" => true,
            // "Each turn" in "your second spell each turn" is the period the ordinal counts over; "activated" in "activated abilities of …" is read where abilities are.
            // "Your first spell during each opponent's turn": cast during a turn that isn't the source's controller's.
            "SpellCountPeriod" when qualifier.Quality == "EachOpponentsTurn" => state is null || source is not { } counter || state.Object(counter) is not { } holder
                || state.ActivePlayer != holder.Controller,
            "SpellCountPeriod" or "AbilityCategory" => true,
            _ => false,
        };

        return holds != qualifier.Negated;
    }

    static bool ZoneMatches(GameState state, ZoneRef zone, GameObject obj, PlayerId you, EffectContext ctx)
    {
        if (!ZonesOf(zone).Contains(obj.Zone))
            return false;
        // "Suspended card": in exile, with suspend and a time counter on it (702.62b).
        if (zone.State == "Suspended" && !(state is not null && Game.IsSuspended(state, obj)))
            return false;
        if (zone.Owner is null)
            return true;
        var owners = ctx is not null ? Resolver.Players(zone.Owner, ctx) : Resolver.Players(state, zone.Owner, you, null);
        return owners.Contains(obj.Zone == Zone.Battlefield ? obj.Controller : obj.Owner);
    }

    /// <summary>The zones a reference names: one, or several ("that player's graveyard or hand" is "Graveyard/Hand").</summary>
    public static IReadOnlyList<Zone> ZonesOf(ZoneRef zone) =>
        zone?.Zone is null ? [] : zone.Zone.Split('/').Select(x => x == "OutsideTheGame" ? Zone.Outside : Enum.TryParse<Zone>(x, out var parsed) ? parsed : (Zone?)null).Where(x => x is not null).Select(x => x.Value).ToList();

    /// <summary>
    /// "A spell cast from your hand", "spells cast from graveyards", "cast from anywhere other than your hand": for a
    /// spell or the permanent it became, where it was cast from; for a card elsewhere, that it's in that zone.
    /// </summary>
    static bool CastFrom(GameObject obj, string zones)
    {
        if (zones is null)
            return false;
        var cast = obj.Zone is Zone.Stack or Zone.Battlefield;
        bool From(string zone) => cast ? obj.WasCastWith("From" + zone) : obj.Zone.ToString() == zone;
        return zones switch
        {
            "Hand" => From("Hand"),
            "Graveyard" or "Graveyards" => From("Graveyard"),
            "Exile" => From("Exile"),
            "Library" or "Libraries" => From("Library"),
            "GraveyardsOrExile" => From("Graveyard") || From("Exile"),
            "GraveyardsOrLibraries" => From("Graveyard") || From("Library"),
            "AnywhereButHand" => cast && obj.WasCastWith("Cast") && !From("Hand"),
            _ => false,
        };
    }

    [ThreadStatic] static int _comparing;

    /// <summary>
    /// Whether a "with the highest/lowest …" comparison is under way: its nested answers are cut off past a depth, so what's
    /// computed meanwhile isn't kept (Characteristics.Of) — it would depend on what was asked first.
    /// </summary>
    internal static int Comparing { get => _comparing; set => _comparing = value; }

    /// <summary>
    /// The filter for offering what's to be picked "with different powers": every one that fits, two alike as well, since which of
    /// them is the player's to say (Rip, Spawn Hunter; ChooseTargets.Unlike). Those with one name are the same card, and stay one.
    /// </summary>
    public static ObjectFilter AlikeToo(ObjectFilter filter) =>
        filter?.With?.Any(x => x is Distinct { Characteristic: not "Name" }) == true ? filter with { With = filter.With.Where(x => x is not Distinct).ToList() } : filter;

    /// <summary>"Creatures with different powers", "cards with different names": one of each value, when the filter asks for it.</summary>
    public static IEnumerable<T> DistinctBy<T>(IEnumerable<T> items, ObjectFilter filter, GameState state, Func<T, GameObject> objectOf)
    {
        if (filter?.With?.OfType<Distinct>().FirstOrDefault() is not { } distinct)
            return items;
        // "Cards with different names": none shares a name with one kept before it (a split card has two).
        if (distinct.Characteristic == "Name")
        {
            List<GameObject> keptObjects = [];
            List<T> kept = [];
            foreach (var item in items)
                if (objectOf(item) is { } obj && !keptObjects.Any(k => SameName(k, obj)))
                {
                    keptObjects.Add(obj);
                    kept.Add(item);
                }
            return kept;
        }
        // "For each card type, you may exile a card of that type": each kept card stands for a card type of its own, no two for the
        // same one (an artifact creature for either); a card kept only while every kept card can still have a type of its own.
        if (distinct.Characteristic == "EachCardType")
        {
            List<List<string>> keptTypes = [];
            List<T> kept = [];
            foreach (var item in items)
                if (objectOf(item) is { } obj && Characteristics.Of(state, obj).Types.Where(_eachCardType.Contains).ToList() is { Count: > 0 } types
                    && OwnTypes([.. keptTypes, types]))
                {
                    keptTypes.Add(types);
                    kept.Add(item);
                }
            return kept;
        }
        return items.Where(x => objectOf(x) is not null).DistinctBy(x =>
        {
            var obj = objectOf(x);
            return distinct.Characteristic == "Name" ? obj.Card.Name : CharacteristicValue(distinct.Characteristic, obj, Characteristics.Of(state, obj)).ToString();
        });
    }

    static readonly ImmutableHashSet<string> _eachCardType = ["Artifact", "Battle", "Creature", "Enchantment", "Instant", "Kindred", "Land", "Planeswalker", "Sorcery"];

    /// <summary>Whether each of these cards (given by their card types) can stand for a card type no other of them stands for.</summary>
    static bool OwnTypes(List<List<string>> cards)
    {
        var owner = new Dictionary<string, int>();
        bool Assign(int card, HashSet<string> seen)
        {
            foreach (var type in cards[card])
                if (seen.Add(type) && (!owner.TryGetValue(type, out var other) || Assign(other, seen)))
                {
                    owner[type] = card;
                    return true;
                }
            return false;
        }
        return Enumerable.Range(0, cards.Count).All(card => Assign(card, []));
    }

    static readonly ImmutableHashSet<string> _outlaws = ["Assassin", "Mercenary", "Pirate", "Rogue", "Warlock"];

    /// <summary>"Power or toughness 1 or less": any of the characteristics named; "total power and toughness", all.</summary>
    static bool Either(CharacteristicBound bound, Func<string, bool> holds) =>
        bound.Total ? bound.Characteristics.All(holds) : bound.Characteristics.Any(holds);

    /// <summary>
    /// "Total power and toughness 5 or less" (Cut Down): the characteristics summed, then compared; otherwise as <see cref="Either"/>.
    /// Cut Down destroyed a 5/4 Steel Leaf Champion, each of its numbers being 5 or less.
    /// </summary>
    static bool Bounded(CharacteristicBound bound, GameObject obj, Characteristics traits, Func<int, bool> compare) =>
        bound.Total && bound.Characteristics.Count > 1
            ? compare(bound.Characteristics.Sum(characteristic => CharacteristicValue(characteristic, obj, traits)))
            : Either(bound, characteristic => compare(CharacteristicValue(characteristic, obj, traits)));

    /// <summary>Kept on what an object last was: that an equipment, or an aura its controller controlled, was attached to it.</summary>
    public const string ModifiedAsItLeft = "ModifiedAsItLeft";

    static bool PredicateMatches(GameState state, Predicate predicate, GameObject obj, Characteristics traits, PlayerId you, ObjectId? source, EffectContext ctx, bool withStatics = true, bool sharesWithItself = false)
    {
        if (withStatics && predicate is CharacteristicBound { Characteristics: var weighed } && weighed.Contains("ManaValue"))
            obj = Characteristics.AsCopied(state, obj);
        switch (predicate)
        {
            // "A spell with {x} in its mana cost".
            case ManaCostHas { Symbol: "{x}" } has:
                return obj.Card.ManaCost is { X: > 0 } != has.Negated;
            // "A spell with {h} in its mana cost": a phyrexian mana symbol.
            case ManaCostHas { Symbol: "{h}" } has:
                return obj.Card.ManaCost is { Phyrexian.Count: > 0 } != has.Negated;
            // "A creature spell that has an adventure": a feature of the card, not a keyword.
            case HasKeywords { Keywords: ["Adventure"] } adventure:
                return (obj.Card.Layout == CardLayout.Adventure) != adventure.Negated;
            // "With flying or reach", "with deathtouch, hexproof, reach, or trample": any of them; "without flying or
            // islandwalk": none of them. No card asks for all of several.
            // "An aura card with enchant creature": its enchant ability, and that one exactly ("enchant creature you control" is another).
            case HasKeywords { Keywords: ["Enchant creature"] } enchants:
                return obj.Card.Abilities.Any(x => x is EnchantAbility { Target: ObjectSelector { Filter: { Kinds: [{ Value: "Creature" }], Controller: null, Zone: null, Qualifiers: null or { Count: 0 }, With: null or { Count: 0 } } } }) != enchants.Negated;
            case HasKeywords has:
                // "A morph ability": megamorph is one too (702.37b). "A cycling ability": so are basic landcycling and the like (702.29e).
                return has.Keywords.Any(x => traits.HasKeyword(x) || x == "Morph" && traits.HasKeyword("Megamorph") || x == "Cycling" && traits.HasKeyword("Typecycling")) != has.Negated;
            // "A spell cast during an opponent's turn", "a blue spell cast during your turn": judged from the caster's own-turn record,
            // relative to whoever "you" is here (with two players, the other's turn is an opponent's).
            case CastDuring { Phase: { Phase: "Turn", Whose: PlayerSelector { Kind: var whose } } }:
            {
                var yourTurn = obj.Controller == you ? obj.WasCastWith("DuringYourTurn") : obj.WasCastWith("DuringOpponentsTurn");
                return whose == PlayerKind.You ? yourTurn : !yourTurn;
            }
            case CastDuring during:
                return Conditions.CastDuringHolds(obj, during.Phase);
            case HasStats stats:
                return (stats.Power is not Fixed p || traits.Power == p.Value) && (stats.Toughness is not Fixed t || traits.Toughness == t.Value);
            // "With mana value 4 or 5", "with power 4, 5, or 6": any one of the numbers.
            // "With power or toughness 1 or less": either will do (each bound in the corpus with two says "or").
            case CharacteristicBound { Value: AnyOf several } bound:
                return Bounded(bound, obj, traits, value => several.Values.OfType<Fixed>().Any(x => Compare(value, bound.Comparison, x.Value)));
            case CharacteristicBound bound when ctx is not null:
            {
                // "Target creature with mana value less than or equal to the number of cards in its controller's graveyard"
                // (Drown in the Loch): "its" is the creature weighed, not the spell's controller (it was never castable).
                var value = bound.Value;
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(value).Any(n => n is Reference { Binding: null, Text: "its" }))
                    value = (Quantity)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(value,
                        n => n is Reference { Binding: null, Text: "its" } ? new PinnedTargets([TargetRef.Of(obj.Id)]) : n);
                var threshold = Quantities.Evaluate(value, ctx);
                if (threshold is null)
                    return false;
                return Bounded(bound, obj, traits, value => Compare(value, bound.Comparison, threshold.Value));
            }
            // "With different names / powers": a property of the set, applied where the set is resolved (DistinctBy).
            case Distinct:
                return true;
            // "With power less than this creature's power", "with toughness greater than its power".
            case CharacteristicCompared compared:
            {
                var other = compared.Other switch
                {
                    // "With mana value less than or equal to this creature's power" as it dies (Gurgling Anointer) or once it is gone: its last power there.
                    Self => source is { } own ? SourceAsItLeft(state, own) ?? state.Object(own) : null,
                    Reference { Text: "its" } => obj,
                    // "With toughness less than the exploited creature's toughness" (Profaner of the Dead), "less than or equal to that creature's
                    // power" of one that has died, a token too (Minn, Wily Illusionist): one that has just left, as it last was.
                    Reference when ctx is not null => Resolver.Objects(compared.Other, ctx).Select(id => AsItLeft(state, compared.Other, id) ?? state.Object(id)).FirstOrDefault(x => x is not null),
                    _ when ctx is not null => Resolver.Objects(compared.Other, ctx).Select(state.Object).FirstOrDefault(x => x is not null),
                    _ => null,
                };
                if (other is null || _comparing > 2)
                    return false;
                _comparing++;
                try
                {
                    var otherTraits = compared.Other is Self && SourceAsItLeft(state, other.Id) is not null ? state.LastKnownTraitsOf(other.Id) ?? Characteristics.Of(state, other)
                        : other.Id == obj.Id ? traits : TraitsAsItLeft(state, compared.Other, other.Id) ?? Characteristics.Of(state, other);
                    return Compare(CharacteristicValue(compared.Characteristic, obj, traits), compared.Comparison, CharacteristicValue(compared.OtherCharacteristic ?? compared.Characteristic, other, otherTraits));
                }
                finally { _comparing--; }
            }
            // "With protection from black", "with toxic 1".
            case WithKeyword with:
                return KeywordAbilities.NamesOf(with.Keyword).All(traits.HasKeyword);
            // "With lesser power", "with greater mana value": compared with what the clause is about - the trigger's subject, else the ability's source.
            case RelativeCharacteristic relative:
            {
                // "Whenever you cast a spell, … with lesser mana value": that spell as it last was on the stack, should it have
                // resolved or been countered since (EffectContext.AsItWas).
                // "When this creature dies, return … with equal or lesser power" (Body Launderer): as it last was on the battlefield (608.2h).
                var dead = ctx?.TriggerSubject is { IsObject: true } gone ? SubjectAsItLeft(ctx, gone.Object.Value) : null;
                var anchor = dead ?? (ctx?.TriggerSubject is { IsObject: true } about ? ctx.AsItWas(about.Object.Value) : source is { } own ? state.Object(own) : null);
                if (anchor is null || anchor.Id == obj.Id || _comparing > 2)
                    return false;
                _comparing++;
                try
                {
                    return Compare(CharacteristicValue(relative.Characteristic, obj, traits), relative.Comparison, CharacteristicValue(relative.Characteristic, anchor, (dead is null ? null : state.LastKnownTraitsOf(anchor.Id)) ?? Characteristics.Of(state, anchor)));
                }
                finally { _comparing--; }
            }
            case CharacteristicBound bound:
            {
                var threshold = bound.Value switch
                {
                    Fixed fixedValue => (int?)fixedValue.Value,
                    Special { Kind: "ChosenNumber" } when source is { } numSrc && int.TryParse(state.Object(numSrc)?.Chosen("Number"), out var chosenNum) => chosenNum,
                    // "A spell with mana value less than or equal to the number of elves and faeries you control": counted as its source sees it.
                    // "Creatures with power greater than the number of cards in your hand can't attack" (Ensnaring Bridge): "your" is
                    // the source's controller, not the creature's.
                    // (Counting cards in a hand needs no characteristics, so it's done while statics are being applied too.)
                    CountOf { Of: var counted } when source is { } counting && (withStatics || counted is ObjectSelector { Filter.Zone.Zone: { } zone } && zone != "Battlefield")
                        => Quantities.Evaluate(bound.Value, EffectContext.Snapshot(state, state.Object(counting)?.Controller ?? you, counting)),
                    // "Whenever you cast a creature spell with mana value equal to Jackal's power" (Jackal, Genius Geneticist).
                    CharacteristicOf { Of: Self } when source is { } measured && withStatics
                        => Quantities.Evaluate(bound.Value, EffectContext.Snapshot(state, state.Object(measured)?.Controller ?? you, measured)),
                    _ => null,
                };
                bool Statted(string characteristic) => characteristic is not ("Power" or "Toughness") || traits.Types.Contains("Creature") || obj.Card.Power is not null;
                return threshold is not null && (bound.Total && bound.Characteristics.Count > 1
                    ? bound.Characteristics.All(Statted) && Bounded(bound, obj, traits, value => Compare(value, bound.Comparison, threshold.Value))
                    : Either(bound, characteristic => Statted(characteristic) && Compare(CharacteristicValue(characteristic, obj, traits), bound.Comparison, threshold.Value)));
            }
            // "That shares at least one creature type with it", "that shares a creature type with a creature you control": as the predicate that says the same.
            case Related { Relation: Relation.SharesCreatureTypeWith or Relation.SharesColorWith or Relation.SharesNameWith } sharing:
                return PredicateMatches(state, new SharesCharacteristic(sharing.Relation switch { Relation.SharesColorWith => "Color", Relation.SharesNameWith => "Name", _ => "CreatureType" }, sharing.To), obj, traits, you, source, ctx, withStatics);
            case Related { Relation: Relation.OtherThan } related:
                // (Those a shield was made about are pinned: "creatures other than target creature", Prevention's Fix.)
                if (related.To is PinnedTargets exempt)
                    return exempt.Refs.All(x => x.Object != obj.Id);
                // ("Other than enchanted creature", in a rule that stands: what the source is attached to.)
                return ctx is null ? obj.Id != (related.To is ObjectSelector { Quantifier: Quantifier.Attached } && source is { } attached ? state?.Object(attached)?.AttachedTo : source) : !Resolver.Objects(related.To, ctx).Contains(obj.Id);
            // "All curses attached to you": attached to that player.
            case Related { Relation: Relation.AttachedTo, To: PlayerSelector cursed }:
                return obj.AttachedToPlayer is { } enchanted && (ctx is not null ? Resolver.Players(cursed, ctx) : Resolver.Players(state, cursed, you, source)).Contains(enchanted);
            // "Auras attached to permanents you control have umbra armor" (Umbra Mystic): a standing rule, with nothing resolving.
            case Related { Relation: Relation.AttachedTo, To: ObjectSelector { Quantifier: not Quantifier.Attached, Binding: null, Filter: { } holding } } when ctx is null && state is not null:
                return obj.AttachedTo is { } itsHost && state.Object(itsHost) is { Zone: Zone.Battlefield } hostNow && Matches(state, holding, hostNow, you, source);
            case Related { Relation: Relation.AttachedTo } related:
                return obj.AttachedTo is { } host && (ctx is null ? host == source : Resolver.Objects(related.To, ctx).Contains(host));
            // "If that equipment was attached to a creature, … that creature": what it's attached to, or was as it left the battlefield.
            // Of a trigger's own creature, judged with nothing resolving ("creatures enchanted by an aura you control attack").
            case Related { Relation: Relation.HostOf, To: ObjectSelector { Filter: { } wear } } when ctx is null && state is not null:
                return state.Battlefield.Any(x => x.AttachedTo == obj.Id && Matches(state, wear, x, you, source));
            case Related { Relation: Relation.HostOf } worn:
                return ctx is not null && Resolver.Objects(worn.To, ctx).Any(id => (state.Object(id) is { Zone: Zone.Battlefield } attached ? attached.AttachedTo : state.LastKnownOf(id)?.AttachedTo) == obj.Id);
            // "Search your library for an aura card that could enchant that creature": the aura as it would be on the battlefield
            // under the searcher's control (Game.CouldEnchant). A creature that has left is judged as it last was there ("search
            // your library for an aura card that could enchant it" once it's gone).
            case Related { Relation: Relation.CouldEnchant } enchanting:
                return ctx?.Game is { } enchanter
                    && (obj.Card.IsAura
                        ? (enchanting.To is Self ? (source is { } enchantee ? [enchantee] : []) : Resolver.Objects(enchanting.To, ctx))
                            .Select(id => state.Object(id) is { Zone: Zone.Battlefield } live ? live : state.LastKnownOf(id) is { } last ? last with { Zone = Zone.Battlefield } : null)
                            .Any(host => host is not null && enchanter.CouldEnchant(obj, host, you))
                        : (enchanting.To is Self ? (source is { } auraId ? [auraId] : []) : Resolver.Objects(enchanting.To, ctx))
                            .Select(state.Object).Any(aura => aura is { Card.IsAura: true } && enchanter.CouldEnchant(aura, obj, you)));
            // "Tokens created with this enchantment": what an effect of the source made (noted on the token as it's created).
            case Related { Relation: Relation.CreatedWith }:
                return source is { } maker && obj.Chosen("CreatedWith") is { } made && (made == maker.Value.ToString() || made == Interpreter.MakerNote(state, maker, ctx?.BlinkedSource == maker));
            // "Two target permanents that share a card type": judged as the targets are chosen (Game.ChooseTargetsFor).
            case ShareAspect:
                return true;
            // "Each creature that convoked it": tapped to help pay for the source as it was cast.
            case Related { Relation: Relation.Convoked }:
                return source is { } convoked && state.Object(convoked)?.WasCastWith($"ConvokedBy:{obj.Id.Value}") == true;
            // "A vehicle crewed by this creature this turn": one it tapped to crew this turn.
            case Related { Relation: Relation.CrewedBy } crewedBy:
            {
                var crew = crewedBy.To is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(crewedBy.To, ctx) : [];
                return state.ThisTurnEventList.OfType<Crewed>().Any(x => !x.Saddle && x.Vehicle == obj.Id && crew.Contains(x.Creature));
            }
            // "Each card with the same name as a card spliced onto that spell": the spell recorded the names as it was cast.
            case Related { Relation: Relation.SplicedOnto } splicedOnto:
                return ctx is not null && Resolver.Objects(splicedOnto.To, ctx).Select(state.Object).Any(x => x?.CastWith?.Contains($"SplicedName:{obj.Card.Name}") == true);
            // "The exiled cards used to craft it": marked with the source as it is now (Game.CraftedInto).
            case Related { Relation: Relation.UsedToCraft, To: Self }:
                return source is { } crafted && state.Object(crafted) is { } craftedNow && obj.Chosen(Game.CraftedInto) == $"{crafted.Value}:{craftedNow.ZoneChangeCount}";
            // "The creature it haunts": the one the exiled card (the source) recorded as it left the graveyard.
            case Related { Relation: Relation.HauntedBy }:
                return source is { } haunter && state.Object(haunter) is { Zone: Zone.Exile } card && card.Chosen("Haunting") == $"{obj.Id.Value}:{obj.ZoneChangeCount}";
            case Related { Relation: Relation.ExiledWith } exiledWith:
            {
                // (A spell cast from among them, or a card asked as one: the card it was in exile.)
                var cast = obj.Zone == Zone.Stack && obj.WasCastWith("FromExile");
                // "If it was exiled by an ability you controlled", "cards you exiled": whichever permanent's it was.
                if (exiledWith.To is PlayerSelector { Kind: PlayerKind.You })
                    return (obj.Zone == Zone.Exile || cast) && state.ExileLinkList.Any(x => x.Card == obj.Id && x.CardZoneChanges == obj.ZoneChangeCount - (cast ? 1 : 0) && x.Controller == you);
                var holders = exiledWith.To is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(exiledWith.To, ctx) : [];
                return (obj.Zone == Zone.Exile || cast) && holders.SelectMany(x => ExileLinks.Of(state, x, ctx)).Any(x => x.Card == obj.Id
                    && (x.CardZoneChanges == obj.ZoneChangeCount || cast && x.CardZoneChanges == obj.ZoneChangeCount - 1));
            }
            // "All creatures banded with it": the other members of a band it attacks in (GameState.BandList).
            case Related { Relation: Relation.BandedWith } banded:
            {
                var members = banded.To is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(banded.To, ctx) : [];
                return state.BandList.Any(band => band.Contains(obj.Id) && members.Any(x => x != obj.Id && band.Contains(x)));
            }
            // "Three or more creature cards above this card", "with a creature card directly above it": a graveyard keeps
            // its order, the card put there last on top (last in the owner's list).
            case Related { Relation: Relation.Above or Relation.DirectlyAbove } above:
            {
                if (obj.Zone != Zone.Graveyard)
                    return false;
                var anchors = above.To is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(above.To, ctx) : [];
                var pile = state.Player(obj.Owner).Graveyard;
                var at = pile.IndexOf(obj.Id);
                return anchors.Any(anchor => pile.IndexOf(anchor) is var under && under >= 0 && (above.Relation == Relation.DirectlyAbove ? at == under + 1 : at > under));
            }
            // "Whenever you cast a spell from your graveyard".
            case CastFrom castFrom:
                return CastFrom(obj, castFrom.Zone?.Zone);
            // "Untap all creatures that attacked this turn": declared as an attacker this turn (not put onto the battlefield attacking).
            case ActedOn { Action: "Attacked", Span: "ThisTurn" or null }:
                return state is not null && state.ThisTurnEventList.OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(obj.Id));
            case ActedOn { Action: "Cast", Span: "ThisTurn" or null } castThisTurn:
                return state is not null && state.ThisTurnEventList.OfType<SpellCast>().Any(x => x.Item.Spell == obj.Id
                    && (castThisTurn.By is null || Resolver.Players(state, castThisTurn.By, you, source).Contains(x.Item.Controller)));
            // "Return to your hand all cards in your graveyard that you cycled or discarded this turn" (Shadow of the Grave): a cycled card is discarded.
            case ActedOn { Action: "Discarded" or "CycledOrDiscarded", Span: "ThisTurn" or null } threw:
                return state is not null && state.ThisTurnEventList.OfType<Discarded>().Any(x => x.Card == obj.Id
                    && (threw.By is null || Resolver.Players(state, threw.By, you, source).Contains(x.Player)));
            // "If you control a creature that fought this turn": either of the two.
            // "A creature dealt damage this turn by a spider you controlled": judged as the dealer is, or as it last was.
            case ActedOn { Action: "DealtDamageBy", By: ObjectSelector { Filter: { } dealing }, Span: "ThisTurn" or null }:
                return state is not null && state.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Target.IsObject && x.Target.Object == obj.Id && x.Source is { } hitter
                    && (state.Object(hitter) is { Zone: Zone.Battlefield } there ? there : state.LastKnownOf(hitter)) is { } was && Matches(state, dealing with { Zone = null }, was with { Zone = Zone.Battlefield }, you, source));
            case ActedOn { Action: "Fought", Span: "ThisTurn" or null }:
                return state is not null && state.ThisTurnEventList.OfType<KeywordActionTaken>().Any(x => x.Keyword == "Fight" && (x.Object == obj.Id || x.Other == obj.Id));
            // "If one or more of them entered from exile": put onto the battlefield from exile this turn.
            case ActedOn { Action: "EnteredFromExile", Span: "ThisTurn" or null }:
                return state is not null && obj.Zone == Zone.Battlefield
                    && state.ThisTurnEventList.OfType<ZoneMoved>().Any(x => x is { From: Zone.Exile, To: Zone.Battlefield } && x.Object == obj.Id);
            // "You may cast the exiled cards this turn", several of them exiled one after another (Sanar): exiled this turn.
            case ActedOn { Action: "Exiled", Span: "ThisTurn" or null }:
                return state is not null && obj.Zone == Zone.Exile && state.ThisTurnEventList.OfType<ZoneMoved>().Any(x => x.To == Zone.Exile && x.Object == obj.Id);
            case ActedOn { Action: "ActivatedAbility", Span: "ThisTurn" or null }:
                return state is not null && state.ThisTurnEventList.OfType<AbilityActivated>().Any(x => x.Item.Source == obj.Id);
            // "A creature dealt damage by this creature this turn".
            case Related { Relation: Relation.DealtDamageBy } dealtBy:
            {
                var dealers = dealtBy.To is Self ? (source is { } own ? [own] : [])
                    : dealtBy.To is PinnedObjects fixedBefore ? fixedBefore.Ids
                    // "A creature dealt damage by equipped creature this turn" (Scythe of the Wretched), asked where only the Equipment is known.
                    : dealtBy.To is ObjectSelector { Quantifier: Quantifier.Attached } && source is { } worn ? (state.Object(worn)?.AttachedTo is { } bearer ? [bearer] : [])
                    : ctx is not null ? Resolver.Objects(dealtBy.To, ctx) : [];
                return state.ThisTurnEventList.OfType<DamageDealt>().Any(x => x.Target.IsObject && x.Target.Object == obj.Id && x.Source is { } dealer && dealers.Contains(dealer));
            }
            // (How the target is asked for, not what it is: Game.ChooseTargets.)
            case WhereThereIsOne:
                return true;
            case FitsOn fits when ctx?.Game is { } attaching:
                return fits.Holds(obj, you, attaching);
            case NotAmong others when ctx is not null:
                return !Resolver.Objects(others.Of, ctx).Contains(obj.Id);
            // "Whenever you play a land or cast a spell this way": one of those fixed as the effect was set up.
            case Related { Relation: Relation.Among, To: PinnedObjects pinned }:
                return pinned.Ids.Contains(obj.Id);
            case Related { Relation: Relation.Among } related when ctx is not null:
                return Resolver.Objects(related.To, ctx).Contains(obj.Id);
            // "To activate those abilities" (the ones this creature has gained, Drana and Linvala): the source itself, with or without an effect's context.
            case Related { Relation: Relation.Is, To: Self }:
                return source == obj.Id;
            case Related { Relation: Relation.Is } related when ctx is not null:
                return Resolver.Objects(related.To, ctx).Contains(obj.Id);
            case QualifierChoice choice:
                return choice.Conjunction == Connective.And
                    ? choice.Options.All(x => QualifierMatches(x, obj, traits, source, state))
                    : choice.Options.Any(x => QualifierMatches(x, obj, traits, source, state));
            case QualifiedKind qualified:
                return KindMatches(qualified.Kind, obj, traits, state) && qualified.Qualifiers.All(x => QualifierMatches(x, obj, traits, source, state))
                    && (qualified.With is null || qualified.With.All(x => PredicateMatches(state, x, obj, traits, you, source, ctx)));
            case CastBy { Relation: "Control" } cast when ctx is not null:
                return Resolver.Players(cast.Player, ctx).Contains(obj.Controller);
            // "Instant and sorcery spells you control have rebound", asked of a spell with no effect resolving.
            case CastBy { Relation: "Control", From: null, During: null } cast when obj.Zone == Zone.Stack:
                return Resolver.Players(state, cast.Player, you, source).Contains(obj.Controller);
            // "Spells you cast this turn cost {1} less": the effect's own duration is the turn, so "this turn" adds nothing.
            // "Spells your opponents cast during your turn": while it's a turn of whose it names.
            case CastBy { Relation: "Cast", During: { Phase: "Turn", Whose: { } whose } } castDuring
                when !(ctx is not null ? Resolver.Players(whose, ctx) : Resolver.Players(state, whose, you, source)).Contains(state.ActivePlayer):
                return false;
            case CastBy { Relation: "Cast", From: { } castFrom } castFromZone when castFromZone.During is null or { Phase: "Turn", Whose: not null }:
                return obj.Zone == Zone.Stack && SpellCastFrom(obj, castFrom) && (ctx is not null ? Resolver.Players(castFromZone.Player, ctx) : Resolver.Players(state, castFromZone.Player, you, source)).Contains(obj.Controller);
            case CastBy { Relation: "Cast", From: null } cast when cast.During is null or { Phase: "Turn", Whose: not null }:
                return obj.Zone == Zone.Stack && (ctx is not null ? Resolver.Players(cast.Player, ctx) : Resolver.Players(state, cast.Player, you, source)).Contains(obj.Controller);
            // "Creatures with no counters on them".
            case WithCounters { Counters.Count: Fixed { Value: 0 } } none:
                return none.Counters.Kind is { } noneOf ? obj.CountersOf(noneOf) == 0 : obj.CountersInAll == 0;
            case WithCounters counters:
                return counters.Counters.Kind is { } kind
                    ? (counters.Counters.Count is Fixed count ? obj.CountersOf(kind) >= count.Value : obj.CountersOf(kind) > 0)
                    : obj.CountersInAll > 0;
            case ChosenBy:
                return true;
            // "If it targets one or more other permanents you control, … one of those permanents" (Orvar): the targets it was cast with.
            // "That isn't the target of an ability from another creature named Goblin Artisans": the abilities on the stack, and whose they are.
            case TargetedBy { By: "Ability", Spell: ObjectSelector { Filter: { } whose } from } aimedAt:
                return aimedAt.Negated != true == state.Stack.Any(x => x.Spell is null && !(from.Other && x.Source == source) && x.Targets.Any(t => t.Object == obj.Id)
                    && x.Source is { } aiming && (state.Object(aiming) is { Zone: Zone.Battlefield } there ? there : state.LastKnownOf(aiming)) is { } owner && Matches(state, whose with { Zone = null }, owner, you, source, ctx: ctx));
            case TargetedBy by:
                return ctx is not null && Resolver.Objects(by.Spell, ctx).Any(id =>
                    (state.Stack.LastOrDefault(x => x.Spell == id) ?? state.ThisTurnEventList.OfType<SpellCast>().LastOrDefault(x => x.Item.Spell == id)?.Item)?.Targets.Any(t => t.Object == obj.Id) == true);
            case Targeting targeting:
            {
                var item = state.Stack.LastOrDefault(x => x.Spell == obj.Id) ?? state.Stack.LastOrDefault(x => x.Spell is null && x.Source == obj.Id);
                var chosenTargets = item?.Targets ?? (ctx?.TargetsBySelector.Values.SelectMany(x => x).ToImmutableList() ?? ImmutableList<TargetRef>.Empty);
                if (item is null && chosenTargets.Count == 0)
                    return false;
                // "With a single target", "that targets only a single creature".
                if (!Game.AsFewAsAsked(targeting, chosenTargets))
                    return false;
                if (targeting.Target is null)
                    return chosenTargets.Count > 0;
                // "That targets only this creature": every target it has is this one.
                Func<Func<TargetRef, bool>, bool> each = targeting.Count == "Only" ? test => chosenTargets.Count > 0 && chosenTargets.All(test) : chosenTargets.Any;
                bool Is(TargetRef target, Selector wanted) => wanted switch
                {
                    // "That targets you or a permanent you control".
                    Union union => union.Members.Any(member => Is(target, member)),
                    Self => target.Object == source,
                    ObjectSelector selector => target.IsObject && state.Object(target.Object.Value) is { } targeted && Matches(state, selector.Filter, targeted, you, source, selector.Other ? source : null, ctx: ctx),
                    PlayerSelector { Kind: PlayerKind.You } => target.Player == you,
                    // "That targets an opponent" (Danitha): one of those, not just any player.
                    PlayerSelector player => target.Player is { } aimedAt && Resolver.Players(state, player, you, source).Contains(aimedAt),
                    _ => false,
                };
                return each(target => Is(target, targeting.Target));
            }
            case Named named:
                obj = Characteristics.AsCopied(state, obj);
                return HasName(obj, named.Name) || named.Or?.Any(x => HasName(obj, x)) == true;
            // "If it's paired with a creature, that creature also gets +2/+2": the one paired with it, while both are on the battlefield.
            case PairedWith paired:
            {
                if (obj.PairedWith is not { } partner || state.Object(partner) is not { Zone: Zone.Battlefield })
                    return false;
                var others = paired.Other is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(paired.Other, ctx) : [];
                return others.Contains(partner);
            }
            // "Each creature attacking you": attacking that player, not a planeswalker or battle of theirs (508.1b).
            case InCombatWith { Other: PlayerSelector defender, Relation: "Attacking" }:
                return Game.AttackTargetOf(state, obj) is { Player: { } attacked } && (ctx is not null ? Resolver.Players(defender, ctx) : Resolver.Players(state, defender, you, source)).Contains(attacked);
            // "Attacking you and/or planeswalkers you control", "attacking a battle": what it attacks is among those named.
            case InCombatWith { Other: Union or ObjectSelector, Relation: "Attacking" } attackingWhom:
                return Game.AttackTargetOf(state, obj) is { } attackedNow
                    && Resolver.Targets(attackingWhom.Other, ctx ?? EffectContext.Snapshot(state, you, source)).Contains(attackedNow);
            case InCombatWith combat:
            {
                var others =combat.Other is Self ? (source is { } own ? [own] : []) : ctx is not null ? Resolver.Objects(combat.Other, ctx) : [];
                // "Target creature blocking or blocked by it" (Steadfast Armasaur): "it" is the creature whose ability it is,
                // read so while its targets are offered too.
                if (others.Count == 0 && combat.Other is Reference { Text: "it" } && source is { } itself)
                    others = [itself];
                return others.Any(o => combat.Relation switch
                {
                    "Blocking" => obj.Blocks(o),
                    // "Destroy target blocking creature. Creatures that were blocked by that creature this combat gain trample"
                    // (Ride Down): a blocker gone from the battlefield blocks nothing now; what it was declared blocking is read.
                    "BlockedBy" => state.Object(o)?.Blocks(obj.Id) == true
                        || state.Object(o) is not { Zone: Zone.Battlefield } && state.ThisTurnEventList.OfType<BlockersDeclared>().Any(x => x.Blocks.Contains((o, obj.Id))),
                    // "When this creature dies, destroy all creatures blocking or blocked by it" (Abu Ja'far): the attacker it blocked, while that still attacks.
                    _ => obj.Blocks(o) || state.Object(o)?.Blocks(obj.Id) == true
                        || obj.Attacking && state.Object(o) is not { Zone: Zone.Battlefield } && state.ThisTurnEventList.OfType<BlockersDeclared>().Any(x => x.Blocks.Contains((o, obj.Id))),
                });
            }
            // "Two target creatures controlled by the same player": judged as the targets are chosen (Game.ChooseTargetsFor).
            case SharedController:
                return true;
            // "A spell you don't own": its owner isn't who controls it.
            case OwnedByController owned:
                return (obj.Owner == obj.Controller) != owned.Negated;
            // "If it has the same name as a spell that was cast this turn": any spell cast this turn, by anyone, wherever it is now (the card itself too).
            case SharesCharacteristic { Characteristic: "Name", With: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Spell) }], With: [ActedOn { Action: "Cast", Span: "ThisTurn" }] } } } castName:
                return state.ThisTurnEventList.OfType<SpellCast>().Any(x => HasName(obj, x.Item.Description)) != castName.Negated;
            case SharesCharacteristic shares:
            {
                var others = shares.With switch
                {
                    Self => source is { } own && state.Object(own) is { } self ? [self] : [],
                    _ when ctx is not null => Resolver.Objects(shares.With, ctx).Select(id => AsItLeft(state, shares.With, id) ?? state.Object(id) ?? (shares.Characteristic == "LastCardType" ? state.LastKnownOf(id) : null)).Where(x => x is not null).ToList(),
                    _ when source is { } exiler && Game.ExiledWithThis(shares.With) =>
                        ExileLinks.Of(state, exiler).Select(x => state.Object(x.Card)).Where(x => x is { Zone: Zone.Exile }).ToList(),
                    _ when shares.With is ObjectSelector =>
                        Resolver.Objects(shares.With, EffectContext.Snapshot(state, you, source)).Select(state.Object).Where(x => x is not null).ToList(),
                    _ => [],
                };
                // "The number of cards in all graveyards with the same name as that spell" (the Shrines of Odyssey), the spell countered by now:
                // the name it had, and its own card in a graveyard is one of them.
                var spellGone = others.Count == 0 && shares is { Characteristic: "Name", With: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: nameof(ObjectKind.Spell) }] } }
                    && ctx?.TriggerSubject is { IsObject: true } cast && state.Object(cast.Object.Value) is not { Zone: Zone.Stack };
                if (spellGone && (state.LastKnownOf(ctx.TriggerSubject.Value.Object.Value) ?? state.Object(ctx.TriggerSubject.Value.Object.Value)) is { } gone)
                    others = [gone];
                // "That doesn't have the same name as a room you control": the others are judged apart from the object itself.
                // "Shares a creature type with each creature tapped this way" (Cryptic Gateway): requires sharing with ALL others.
                var requireAll = shares.With is ObjectSelector { Quantifier: Quantifier.All, Filter.Qualifiers: { } qs } && qs.Any(q => q.Vocabulary == "ThisWayAction");
                // "A creature that shares a creature type with a creature that convoked this spell": the convoker does, with itself.
                // ("Target creature with the same name as this creature" may be this creature: Evil Twin.)
                var withItself = shares is { With: Self, Characteristic: "Name" }
                    || sharesWithItself && shares is { With: Reference or ObjectSelector { Quantifier: Quantifier.Attached }, Characteristic: "CreatureType" or "Color", Negated: false }
                    || shares.With is ObjectSelector { Filter.With: { } relations } && relations.Any(x => x is Related { Relation: Relation.Convoked });
                // "Put target permanent you own on the bottom of your library. Reveal cards … until you reveal a card that shares a card
                // type with that permanent" (Reality Scramble): that card itself, when it comes to it.
                withItself |= spellGone;
                withItself |= shares is { With: Reference, Characteristic: "CardType" or "PermanentType" } && state.Object(obj.Id) is { Zone: Zone.Library };
                // "… if it doesn't have the same name as … a creature card in your graveyard" (Guardian Project): dead by now, its own card is one there.
                withItself |= shares is { With: Reference, Characteristic: "Name" } && state.Object(obj.Id) is { Zone: Zone.Graveyard } && AsItLeft(state, shares.With, obj.Id) is not null;
                // "… that don't share a creature type with the chosen creature they control" (Winnowing): with the chosen one alone.
                if (ctx?.Chosen is { } picked && shares.With is ObjectSelector { Quantifier: Quantifier.All, Filter.Qualifiers: { } of } && of.Any(q => q is { Vocabulary: "Provenance", Quality: "Chosen", Negated: false }))
                    others = others.Where(x => picked.Contains(TargetRef.Of(x.Id))).ToList();
                var candidates = others.Where(other => withItself || other.Id != obj.Id).ToList();
                bool MatchesOther(GameObject other)
                {
                    // Read as the object itself is, continuous effects and all (where those are being worked out, both without them).
                    var theirs = TraitsAsItLeft(state, shares.With, other.Id) ?? Characteristics.Of(state, other, withStatics);
                    return shares.Characteristic switch
                    {
                        // (A card searched for is read as though on the battlefield, where a Room with no door open has no name: Central
                        // Elevator found another of the Rooms it was to differ from.)
                        "Name" => SameName(other, state.Object(obj.Id) is { Zone: Zone.Library } inLibrary ? inLibrary : obj),
                        "ManaValue" => other.ManaValue == obj.ManaValue,
                        "Color" => traits.Colors.Overlaps(theirs.Colors),
                        "ColorOrManaValue" => traits.Colors.Overlaps(theirs.Colors) || other.ManaValue == obj.ManaValue,
                        // (A creature with changeling is every creature type.)
                        "CreatureType" => traits.Subtypes.Where(x => !Characteristics.IsLandType(x)).Any(theirs.Subtypes.Contains)
                            || traits.HasKeyword("Changeling") && theirs.IsCreature || theirs.HasKeyword("Changeling") && traits.IsCreature,
                        // "A basic land card that doesn't share a land type with a land you control".
                        "LandType" => traits.Subtypes.Where(Characteristics.IsLandType).Any(theirs.Subtypes.Contains),
                        "CardType" or "PermanentType" => traits.Types.Overlaps(theirs.Types),
                        // "For each permanent exiled this way, … a card that shares a card type with it" (Chaotic Transformation): the types it had there.
                        "LastCardType" => traits.Types.Overlaps((state.LastKnownTraitsOf(other.Id) ?? theirs).Types),
                        // "Target permanent an opponent controls that shares one of those types with it" after "target artifact,
                        // creature, or land you control": a card type both have among those named ("CardType:Artifact,Creature,Land").
                        var named when named.StartsWith(SharedTypePrefix, StringComparison.Ordinal) =>
                            named[SharedTypePrefix.Length..].Split(',').Any(type => traits.Types.Contains(type) && theirs.Types.Contains(type)),
                        // "A creature card with the same total power and toughness" as the creature that entered, as it is now.
                        "TotalPowerAndToughness" => Characteristics.Of(state, other) is var current && traits.Power + traits.Toughness == current.Power + current.Toughness,
                        // "Lands that player controls that could produce any type of mana that land could produce" (106.7: by its
                        // mana abilities, tapped or not).
                        ManaType => ManaPayment.Produces(state, obj).Overlaps(ManaPayment.Produces(state, other)),
                        _ => false,
                    };
                }
                return (requireAll ? candidates.Count > 0 && candidates.All(MatchesOther) : candidates.Any(MatchesOther)) != shares.Negated;
            }
            // "Creatures of the creature type of your choice": chosen as the effect is read, once per effect.
            case OfChosen { Characteristic: "OfTheColorOfYourChoice" } when ctx?.Game is { } chooser:
                return chooser.ProcessChoice("Color", ctx) is { } chosenColorName && Colors.OfName(chosenColorName) is { } chosenColor && traits.Colors.Contains(chosenColor);
            case OfChosen { Characteristic: "OfTheCreatureTypeOfYourChoice" } when ctx?.Game is { } game:
                return game.ProcessChoice("CreatureType", ctx) is { } type && traits.IsOfNamedType(type);
            // "Creatures that aren't of the chosen type": the predicate negated.
            case OfChosen chosen:
                // A source sacrificed to pay for the ability ("sacrifice this enchantment, reveal the creature type you chose") chose as it last was.
                if (Choices.MatchesOwn(chosen.Characteristic, source is { } chosenBy ? Choices.Holder(state, chosenBy) : null, ctx?.Acting, traits) is { } ownChoice)
                    return ownChoice != chosen.Negated;
                return (Choices.Matches(chosen.Characteristic, source is { } holder ? Choices.Holder(state, holder) : null, obj, traits) == true) != chosen.Negated;
            // "Target spell that wasn't cast (from its owner's hand)": asked of the spell itself, whatever "it" is to the effect.
            case Satisfying { Condition: WasCast { Spell: Reference { Binding: null, Text: "it" } } wasCast }:
                return Conditions.CastSo(obj, wasCast) != wasCast.Negated;
            // "A spell from anywhere other than your hand" (Mm'menon): asked before it is cast, too, for the mana that may pay for it.
            case Satisfying { Condition: Not { Condition: WasCast { Spell: Reference { Binding: null, Text: "it" } } otherwise } }:
                return Conditions.CastSo(obj, otherwise) == otherwise.Negated;
            case Satisfying satisfying:
                return Conditions.Evaluate(satisfying.Condition, ctx is not null
                    ? ctx with { Subject = TargetRef.Of(obj.Id) }
                    : EffectContext.Snapshot(state, you, source) with { Subject = TargetRef.Of(obj.Id), Last = [TargetRef.Of(obj.Id)] }) == true;
            default:
                return false;
        }
    }


    /// <summary>Whether two objects have a color, a card type, a permanent type or a creature type in common.</summary>
    public static bool SharesAspect(GameState state, GameObject one, GameObject two, string aspect)
    {
        var (a, b) = (Characteristics.Of(state, one), Characteristics.Of(state, two));
        return aspect switch
        {
            "Color" => a.Colors.Overlaps(b.Colors),
            "CreatureType" => a.HasKeyword("Changeling") && b.Types.Contains("Creature") || b.HasKeyword("Changeling") && a.Types.Contains("Creature")
                || a.Subtypes.Where(x => !Characteristics.IsLandType(x)).Any(b.Subtypes.Contains),
            "PermanentType" => a.Types.Where(x => _permanentTypes.Contains(x)).Any(b.Types.Contains),
            // "Two basic land cards that share a land type."
            "LandType" => a.Subtypes.Where(Characteristics.IsLandType).Any(b.Subtypes.Contains),
            // "Two target cards from a single graveyard": one player's.
            "Owner" => one.Owner == two.Owner,
            // "Discard two nonland cards with the same name".
            "Name" => SameName(one, two),
            // "Discard three cards with different names": each apart from the others.
            "DifferentNames" => !SameName(one, two),
            // "Two target creatures that share no creature types."
            "DifferentCreatureTypes" => !SharesAspect(state, one, two, "CreatureType"),
            // "Any number of target creatures with equal toughness."
            "Toughness" => a.Toughness == b.Toughness,
            _ => a.Types.Overlaps(b.Types),
        };
    }

    /// <summary>The characteristics <see cref="CharacteristicValue"/> reads; any other would read as 0.</summary>
    public static readonly IReadOnlySet<string> KnownCharacteristics = new HashSet<string> { "CardTypes", "Power", "Toughness", "ManaValue", "BasePower", "BaseToughness", "Loyalty", "Colors" };

    public static int CharacteristicValue(string characteristic, GameObject obj, Characteristics traits) =>
        characteristic switch
        {
            "Power" => traits.Power,
            "Toughness" => traits.Toughness,
            // "The greatest power and/or toughness among other creatures you control" (Freelance Muscle).
            "PowerOrToughness" => Math.Max(traits.Power, traits.Toughness),
            // A spell on the stack counts its X as the value chosen for it ("counter target spell with mana value 2 or less"); elsewhere X is 0.
            "ManaValue" => obj.ManaValue,
            // "With power greater than its base power".
            "BasePower" => traits.BasePower ?? obj.Card.Power ?? 0,
            "BaseToughness" => traits.BaseToughness ?? obj.Card.Toughness ?? 0,
            // "Deals damage equal to its loyalty."
            "Loyalty" => obj.CountersOf("loyalty"),
            // "Count the colors of the sacrificed creature", "a creature card that's exactly that many colors plus one".
            "Colors" => traits.Colors.Count,
            // "A card with two or more card types."
            "CardTypes" => traits.Types.Count,
            // "If it has three or more colored mana symbols in its mana cost": each colored, hybrid, Phyrexian and {2/c} symbol.
            "ColoredManaSymbols" => obj.Card.ManaCost.Colored.Values.Sum() + (obj.Card.ManaCost.Hybrid?.Count ?? 0) + (obj.Card.ManaCost.Phyrexian?.Count ?? 0) + (obj.Card.ManaCost.TwoOrColor?.Count ?? 0),
            // "An artifact card with mana cost {0} or {1}": no {x} in it, and one there (a card with no mana cost has none).
            "XSymbols" => obj.Card.ManaCost.X,
            "ManaCosts" => obj.Card.NoManaCost ? 0 : 1,
            // "For each point of bushido it has": the amounts of each instance of that keyword it has, added up.
            _ when CardDefinition.Normalize(characteristic) is var keyword && MTGEngine.Core.Keywords.Handles(keyword) => traits.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords)
                .Where(x => CardDefinition.Normalize(x.Keyword) == keyword).Sum(x => x.Amount is Fixed { Value: var points } ? points : 0),
            _ => 0,
        };

    /// <summary>
    /// "Any number of target creature cards with total mana value 8 or less", "up to two spells with total mana value 6 or less": of the
    /// objects picked, in the order picked, those that keep the total within the bound (each alone is checked by the filter).
    /// </summary>
    public static ImmutableList<TargetRef> WithinTotal(GameState state, ObjectFilter filter, IEnumerable<TargetRef> picked, Func<Quantity, int?> evaluate)
    {
        var all = picked.ToImmutableList();
        if (filter?.With?.OfType<CharacteristicBound>().FirstOrDefault(b => b.Total && b.Comparison is Comparison.LessOrEqual or Comparison.Less) is not { } bound
            || evaluate(bound.Value) is not { } limit)
            return all;
        var kept = ImmutableList.CreateBuilder<TargetRef>();
        var total = 0;
        foreach (var one in all)
        {
            var value = one.IsObject && state.Object(one.Object.Value) is { } obj ? bound.Characteristics.Sum(c => CharacteristicValue(c, obj, Characteristics.Of(state, obj))) : 0;
            if (!Compare(total + value, bound.Comparison, limit))
                continue;
            kept.Add(one);
            total += value;
        }
        return kept.ToImmutable();
    }

    /// <summary>
    /// "That creature", "it" of a permanent that has just left the battlefield (the next zone is the one it's in, or it was a token and is
    /// nowhere): what it last was there (608.2h). Null for one still there, for one that has moved on since, and for "that card".
    /// </summary>
    static GameObject AsItLeft(GameState state, Selector said, ObjectId id) =>
        said is Reference reference && reference.Text?.Contains("card") != true && state.LastKnownOf(id) is { } known
            && (state.Object(id) is not { } now || now.Zone is not (Zone.Battlefield or Zone.Stack) && known.ZoneChangeCount == now.ZoneChangeCount - 1) ? known : null;

    /// <summary>The source of an ability, no longer on the battlefield, as it last was there; null for one that is there, or never was.</summary>
    static GameObject SourceAsItLeft(GameState state, ObjectId id) =>
        state.Object(id) is { Zone: Zone.Battlefield or Zone.Stack } ? null : state.LastKnownOf(id);

    /// <summary>What a trigger is about, where it had left the battlefield as it triggered, as it last was there, wherever its card has gone since.</summary>
    static GameObject SubjectAsItLeft(EffectContext ctx, ObjectId id)
    {
        if (ctx.State.LastKnownOf(id) is not { } known || ctx.State.Object(id) is { Zone: Zone.Battlefield or Zone.Stack })
            return null;
        var then = ctx.SubjectAsTriggered is ({ } about, var changes) && about == id ? changes : ctx.State.Object(id)?.ZoneChangeCount;
        return then is null || known.ZoneChangeCount == then - 1 ? known : null;
    }

    /// <summary>Its characteristics as it last was there, likewise.</summary>
    static Characteristics TraitsAsItLeft(GameState state, Selector said, ObjectId id) => AsItLeft(state, said, id) is null ? null : state.LastKnownTraitsOf(id);

    public static bool Compare(int left, Comparison comparison, int right) =>
        comparison switch
        {
            Comparison.Equal => left == right,
            Comparison.Less => left < right,
            Comparison.LessOrEqual => left <= right,
            Comparison.Greater => left > right,
            Comparison.GreaterOrEqual => left >= right,
            // "An odd number of counters", "the number of permanents is even" (zero is even).
            Comparison.Odd => left % 2 != 0,
            Comparison.Even => left % 2 == 0,
            // "You control a prime number of lands": 2, 3, 5, 7, 11, ….
            Comparison.Prime => left >= 2 && Enumerable.Range(2, Math.Max(0, (int)Math.Sqrt(left) - 1)).All(d => left % d != 0),
            _ => false,
        };
}

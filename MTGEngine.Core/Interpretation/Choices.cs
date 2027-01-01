namespace MTGEngine.Core;

/// <summary>
/// Named choices: what may be chosen for "choose a color / creature type / card name / basic land type / card type",
/// the kind it's recorded as on the object, and whether an object is "of the chosen type".
/// </summary>
public static class Choices
{
    static readonly ImmutableList<string> _basicLandTypes = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    /// <summary>"Choose two basic land types": the choice of two different ones, recorded as <see cref="FirstLandType"/> and <see cref="SecondLandType"/>.</summary>
    public const string TwoBasicLandTypes = "TwoBasicLandTypes";

    public const string FirstLandType = "FirstLandType";
    public const string SecondLandType = "SecondLandType";

    /// <summary>"Basic lands of the first chosen type": of the first of two land types chosen.</summary>
    public const string OfTheFirstChosenType = "OfTheFirstChosenType";

    /// <summary>"As this artifact enters, choose two colors": two different ones, recorded together as the chosen "Color", comma-joined.</summary>
    public const string TwoColors = "TwoColors";

    /// <summary>"Gain 1 life for each of the chosen colors it is": how many of the colors chosen for <paramref name="holder"/> the characteristics have.</summary>
    public const string NumberOfTheChosenColors = "NumberOfTheChosenColors";

    /// <summary>The colors recorded as chosen for <paramref name="holder"/>: one, or several where more were chosen ("choose two colors").</summary>
    public static IEnumerable<Color> ChosenColors(GameObject holder) =>
        (holder?.Chosen("Color") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Colors.OfName).Where(x => x is not null).Select(x => x.Value);

    /// <summary>"You and an opponent each choose a card name": the second player's name, kept beside the first's ("CardName").</summary>
    /// <summary>Every card name chosen for an object, one after another, where "CardName" is the latest.</summary>
    public const string NamesChosen = "NamesChosen";
    public const string AnyNameChosen = "AnyNameChosenForIt";
    public const string SecondCardName = "SecondCardName";

    /// <summary>A choice among card types that names "non-aura enchantment": an enchantment that isn't an aura.</summary>
    public const string NonAuraEnchantment = "NonAuraEnchantment";

    static readonly ImmutableList<string> _cardTypes = ["Artifact", "Creature", "Enchantment", "Instant", "Land", "Planeswalker", "Sorcery", "Battle", "Kindred"];

    /// <summary>Planeswalker types to offer beyond those in the game: a type is a choice whether or not a planeswalker of it is around.</summary>
    static readonly ImmutableList<string> _commonPlaneswalkerTypes = ["Jace", "Chandra", "Liliana", "Garruk", "Ajani", "Nissa", "Gideon", "Sorin", "Teferi", "Karn", "Ugin", "Elspeth", "Tezzeret", "Vraska", "Sarkhan", "Nicol Bolas", "Kaya", "Ral", "Tamiyo", "Vivien"];
    static readonly ImmutableList<string> _commonCreatureTypes = ["Human", "Elf", "Goblin", "Zombie", "Soldier", "Wizard", "Warrior", "Knight", "Spirit", "Merfolk", "Vampire", "Dragon", "Angel", "Beast", "Elemental", "Cleric", "Rogue", "Shaman", "Faerie", "Sliver"];

    /// <summary>
    /// The question for a choice of <paramref name="kind"/>, in words: "Choose a creature type", "Choose odd or even"
    /// (Extinction Event's read "Choose a OddOrEven").
    /// </summary>
    public static string Prompt(string kind)
    {
        if (kind == "OddOrEven")
            return "Choose odd or even";
        var words = System.Text.RegularExpressions.Regex.Replace(kind ?? "", "(?<=[a-z])(?=[A-Z0-9])", " ").ToLowerInvariant();
        return $"Choose {("aeiou".Contains(words.FirstOrDefault()) ? "an" : "a")} {words}";
    }

    /// <summary>The kind a choice is recorded as: names of any sort as "CardName", land types as "LandType".</summary>
    public static string Category(string kind) =>
        kind switch
        {
            "NonlandCardName" or "CreatureCardName" or "ArtifactCardName" or "LandCardName" or "CardName" or "NonartifactNonlandCardName" or "NoncreatureNonlandCardName" or "NonbasicLandCardName" or NonbasicLandsName or RevealedNonlandCardName => "CardName",
            // "Choose a permanent type": a card type a permanent can have.
            "PermanentType" or SharedByCrafted => "CardType",
            // "Choose a color word": a color, recorded as the chosen "Color".
            "ColorWord" => "Color",
            // "Choose black or red" (Mangara's Equity): a color of those named.
            "ManaColor" => "Color",
            "BasicLandType" or "LandType" or "NonbasicLandType" => "LandType",
            _ => kind,
        };

    public const string SharedByCrafted = "CardTypeSharedByCrafted";

    /// <summary>"A nonbasic land card name" (Alpine Moon); "NonbasicLandCardName" is "a card name other than a basic land card name".</summary>
    public const string NonbasicLandsName = "NonbasicLandsName";

    /// <summary>"You choose the name of a nonland card revealed this way" (Interpreter.Choose).</summary>
    public const string RevealedNonlandCardName = "RevealedNonlandCardName";

    /// <summary>
    /// The options for a choice of <paramref name="kind"/>, the likeliest first for the chooser: creature types by how
    /// many of the chooser's cards have them, card names opponents' cards first. Null for a kind the engine can't list.
    /// </summary>
    public static ImmutableList<string> Options(string kind, PlayerId chooser, EffectContext ctx, IReadOnlyList<string> except)
    {
        var state = ctx.State;
        IEnumerable<string> options = kind switch
        {
            "Color" or "ColorWord" or TwoColors => Colors.All.Select(x => x.ToString()),
            "BasicLandType" or TwoBasicLandTypes => _basicLandTypes,
            "LandType" => _basicLandTypes.Concat(state.All.Where(x => x.Card.IsLand).SelectMany(x => x.Card.Subtypes).Distinct().Order(StringComparer.Ordinal)),
            // Those of the lands in the game, then the rest (rule 205.3i).
            "NonbasicLandType" => state.All.Where(x => x.Card.IsLand).OrderBy(x => x.Owner == chooser ? 0 : 1).ThenBy(x => x.Id.Value).SelectMany(x => x.Card.Subtypes.Order(StringComparer.Ordinal))
                .Where(x => Characteristics.IsLandType(x) && !_basicLandTypes.Contains(x)).Concat(Characteristics.LandTypes.Except(_basicLandTypes).Order(StringComparer.Ordinal)),
            "CardType" => _cardTypes,
            // "Choose a card type shared among two exiled cards used to craft it."
            SharedByCrafted => Quantities.CraftMaterials(ctx).SelectMany(x => x.Card.Types).GroupBy(x => x).Where(x => x.Count() > 1).Select(x => x.Key),
            "PermanentType" => ["Artifact", "Creature", "Enchantment", "Land", "Planeswalker", "Battle"],
            "OddOrEven" => ["Odd", "Even"],
            // "Choose a planeswalker type": those of the planeswalkers in the game, the chooser's own first.
            "PlaneswalkerType" => state.All.Where(x => x.Card.IsPlaneswalker)
                .SelectMany(x => x.Card.Subtypes.Select(t => (Type: t, Mine: x.Owner == chooser)))
                .GroupBy(x => x.Type)
                .OrderByDescending(g => g.Count(x => x.Mine)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => g.Key)
                .Concat(_commonPlaneswalkerTypes),
            "CreatureType" => state.All.Where(x => x.Card.IsCreature || x.Card.Types.Contains("Kindred"))
                // Not a land creature's land type (Dryad Arbor's Forest).
                .SelectMany(x => x.Card.Subtypes.Where(t => !Characteristics.IsLandType(t)).Select(t => (Type: t, Mine: x.Owner == chooser)))
                .GroupBy(x => x.Type)
                .OrderByDescending(g => g.Count(x => x.Mine)).ThenByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => g.Key)
                .Concat(_commonCreatureTypes),
            // "A card name other than a basic land card name", "a noncreature, nonland card name".
            // The names offered are those of cards the chooser can see or knows (their own, and others' in public zones or
            // revealed to them): an opponent's hand and library don't show through the list.
            "CardName" or "CreatureCardName" or "ArtifactCardName" or "LandCardName" or "NonlandCardName" or "NonartifactNonlandCardName" or "NoncreatureNonlandCardName" or "NonbasicLandCardName" or NonbasicLandsName => state.All
                .Where(x => !x.IsToken && (x.Owner == chooser || x.IsKnownTo(chooser) || x.Zone is not (Zone.Hand or Zone.Library or Zone.Outside) && !x.FaceDown))
                .OrderBy(x => x.Owner == chooser ? 1 : 0).ThenBy(x => x.Id.Value)
                // Each half of a split card, each face of a card with two, is a card name of its own, of its own types.
                .SelectMany(x => Faces(x.FrontFace ?? x.Card))
                .Where(face => NameKindAllows(kind, face.Card))
                .Select(face => face.Name),
            _ => null,
        };
        if (options is null)
            return null;
        return options.Distinct().Where(x => except is null || !except.Contains(x)).ToImmutableList();
    }

    /// <summary>A card-name kind in words: "nonland card", "noncreature, nonland card".</summary>
    public static string Describe(string kind) => kind switch
    {
        "CardName" => "card",
        "CreatureCardName" => "creature card",
        "ArtifactCardName" => "artifact card",
        "LandCardName" => "land card",
        "NonbasicLandCardName" => "card other than a basic land",
        NonbasicLandsName => "nonbasic land card",
        "NoncreatureNonlandCardName" => "noncreature, nonland card",
        "NonartifactNonlandCardName" => "nonartifact, nonland card",
        "NonlandCardName" => "nonland card",
        _ => kind,
    };

    /// <summary>Whether a card (a face of one) has a name of the kind: "a nonland card name", "a noncreature, nonland card name".</summary>
    static bool NameKindAllows(string kind, CardDefinition face) => kind switch
    {
        "CardName" => true,
        "CreatureCardName" => face.IsCreature,
        "ArtifactCardName" => face.IsArtifact,
        "LandCardName" => face.IsLand,
        "NonbasicLandCardName" => !face.IsBasicLand,
        NonbasicLandsName => face.IsLand && !face.IsBasicLand,
        "NoncreatureNonlandCardName" => !face.IsLand && !face.IsCreature,
        "NonartifactNonlandCardName" => !face.IsLand && !face.IsArtifact,
        _ => !face.IsLand,
    };

    /// <summary>
    /// The card name a player typed for "name a card" of <paramref name="kind"/>, as the card spells it, when
    /// <paramref name="lookup"/> knows a card by it (a face of a split or two-faced card names that face) and it is of the
    /// kind; null otherwise.
    /// </summary>
    public static string TypedName(string kind, string typed, Func<string, CardDefinition> lookup)
    {
        if (string.IsNullOrWhiteSpace(typed) || lookup?.Invoke(typed.Trim()) is not { } card)
            return null;
        return Faces(card).Where(face => string.Equals(face.Name, typed.Trim(), StringComparison.OrdinalIgnoreCase) || Faces(card).Count() == 1)
            .Where(face => NameKindAllows(kind, face.Card)).Select(face => face.Name).FirstOrDefault();
    }

    /// <summary>A card's faces by name: a split card's two halves, a double-faced card's two faces; one for any other card.</summary>
    static IEnumerable<(string Name, CardDefinition Card)> Faces(CardDefinition card) =>
        card.Back is { } back && Filters.NameableNames(card).ToList() is [var front, _] ? [(front, card), (back.Name, back)] : [(card.Name, card)];

    /// <summary>The kind under which what one player of several chose is recorded, beside the choices of all of them.</summary>
    public static string Of(string category, PlayerId player) => $"{category}:{player.Value}";

    /// <summary>
    /// "Each player chooses a creature type and returns any number of cards of that type …" (Grave Sifter): what <paramref name="acting"/>
    /// chose, where each player chose and that player is doing something with it; null where not.
    /// </summary>
    public static bool? MatchesOwn(string characteristic, GameObject holder, PlayerId? acting, Characteristics traits) =>
        characteristic == "OfThatType" && acting is { } player && holder?.Chosen(Of("CreatureType", player)) is { } own ? traits.IsOfNamedType(own) : null;

    /// <summary>Whether <paramref name="obj"/> is "of the chosen type / color", "with the chosen name", by what <paramref name="holder"/> recorded; null when the characteristic isn't one of those.</summary>
    public static bool? Matches(string characteristic, GameObject holder, GameObject obj, Characteristics traits)
    {
        switch (characteristic)
        {
            case "OfTheChosenType" or "OfThatType" or "OfTheChosenCreatureType":
            {
                var chosen = holder?.Chosen("CreatureType") ?? holder?.Chosen("LandType") ?? holder?.Chosen("CardType") ?? holder?.Chosen("PlaneswalkerType");
                // "That player chooses artifact, creature, land, or non-aura enchantment. All nontoken permanents of that type …"
                if (chosen == NonAuraEnchantment)
                    return traits.Types.Contains("Enchantment") && !traits.Subtypes.Contains("Aura");
                return chosen is not null && chosen.Split(',').Any(t => traits.Subtypes.Contains(t) || traits.Types.Contains(t))
                    // (A changeling is of whatever creature type was chosen.)
                    || holder?.Chosen("CreatureType") is { } kinds && kinds.Split(',').Any(traits.IsOfNamedType);
            }
            case OfTheFirstChosenType:
                return holder?.Chosen(FirstLandType) is { } first && traits.Subtypes.Contains(first);
            case "OfTheChosenColor" or "OfThatColor":
                return ChosenColors(holder).Any(traits.Colors.Contains);
            case "Name" or "WithTheChosenName" or "OfTheChosenName":
                return Filters.HasName(obj, holder?.Chosen("CardName")) || Filters.HasName(obj, holder?.Chosen(SecondCardName));
            // "With mana value of the chosen quality": odd or even, zero being even.
            case "OfTheChosenQuality":
                return holder?.Chosen("OddOrEven") is { } parity && (obj.ManaValue % 2 == 0) == (parity == "Even");
            // "Each creature with power of the chosen quality".
            case "PowerOfTheChosenQuality":
                return holder?.Chosen("OddOrEven") is { } evenOrOdd && traits.Power is { } power && (power % 2 == 0) == (evenOrOdd == "Even");
            // "All creatures with a name chosen for this enchantment": any of the names, chapter by chapter.
            case AnyNameChosen:
                return holder?.Chosen(NamesChosen) is { } names && names.Split('|').Any(name => Filters.HasName(obj, name));
            // "Each creature in the sector of your choice."
            case "InTheChosenSector":
                return holder?.Chosen("ChosenSector") is { } sector && obj.Chosen(Game.Sector) == sector;
            default:
                return null;
        }
    }

    /// <summary>The object whose choices are read: the source as it is, or, gone from the battlefield with none, as it last was there.</summary>
    public static GameObject Holder(GameState state, ObjectId source) =>
        state.Object(source) is { } now && (now.Choices is { Count: > 0 } || state.LastKnownOf(source) is null) ? now : state.LastKnownOf(source) ?? state.Object(source);

    /// <summary>The "of the chosen …" characteristics <see cref="Matches"/> understands.</summary>
    public static readonly ImmutableHashSet<string> Supported = [AnyNameChosen, "InTheChosenSector", "OfTheChosenType", "OfThatType", "OfTheChosenCreatureType", "OfTheChosenColor", "OfThatColor", "Name", "WithTheChosenName", "OfTheChosenName", "OfTheCreatureTypeOfYourChoice", "OfTheColorOfYourChoice", "OfTheChosenQuality", "PowerOfTheChosenQuality", OfTheFirstChosenType];
}

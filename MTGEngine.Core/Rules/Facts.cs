namespace MTGEngine.Core;

/// <summary>What a card alone says, worked out once a card: these are asked of every card in hand and every permanent at every priority.</summary>
sealed class CardFacts
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, CardFacts> _known = new();

    public static CardFacts Of(CardDefinition card) => _known.GetValue(card, x => new CardFacts(x));

    /// <summary>What it is with nothing said or done about it, once that has been worked out (<see cref="Characteristics.Of"/>).</summary>
    public Characteristics Traits;

    /// <summary>It has a static ability.</summary>
    public readonly bool States;

    /// <summary>It says what it is in every zone (a characteristic-defining ability).</summary>
    public readonly bool DefinesItself;

    /// <summary>It has replacement abilities under a level.</summary>
    public readonly bool Leveled;

    /// <summary>It gives permanents names (Game.GiveNames).</summary>
    public readonly bool GivesNames;

    /// <summary>It changes color words in the text of others.</summary>
    public readonly bool ChangesWords;

    /// <summary>It has a permanent be a copy of something for as long as it says so (Characteristics.AsCopied).</summary>
    public readonly bool MakesCopies;

    /// <summary>It lets life be paid for mana in others' costs (Game.OfferOf).</summary>
    public readonly bool TakesLifeForMana;

    /// <summary>No mana can be spent to cast it.</summary>
    public readonly bool TakesNoMana;

    /// <summary>The sources whose mana alone may be spent to cast it.</summary>
    public readonly ObjectSelector OnlyFrom;

    /// <summary>The color it asks about having been spent to cast it, and how much of it.</summary>
    public readonly (Color Color, int Amount)[] SpentWanted;

    /// <summary>What casting it asks to be paid by waterbending (ManaPayment.WaterbendIn): so much, so many times its X, and so much where its caster chooses to.</summary>
    public readonly int Waterbent, WaterbentX, MayWaterbend;

    /// <summary>It changes what permanents tapped for mana produce; it adds to it when they are tapped.</summary>
    public readonly bool ChangesMana, AddsMana;

    /// <summary>It has triggered abilities that work in exile, suspended or not.</summary>
    public readonly bool TriggersInExile;

    /// <summary>The costs of a card's keywords by their names, the first where it has one twice.</summary>
    public static IReadOnlyDictionary<string, Cost> KeywordCosts(CardDefinition card) => _keywordCosts.GetValue(card, x =>
    {
        Dictionary<string, Cost> costs = null;
        foreach (var keyword in x.Abilities.OfType<KeywordLine>().SelectMany(line => line.Keywords))
            (costs ??= []).TryAdd(CardDefinition.Normalize(keyword.Keyword), keyword.Cost);
        return costs ?? _noCosts;
    });
    static readonly Dictionary<string, Cost> _noCosts = [];
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, Dictionary<string, Cost>> _keywordCosts = new();

    CardFacts(CardDefinition card)
    {
        var statics = card.Abilities.OfType<StaticAbility>().ToList();
        States = statics.Count > 0;
        DefinesItself = Characteristics.DefinesItself(card);
        Leveled = card.Abilities.Any(x => x is ReplacementAbility replacement && Levels.GateOf(replacement) is not null);
        GivesNames = Game.NamesGiven(card.Abilities).Any();
        ChangesWords = statics.Any(x => x.Effect is ColorWordsBecomeChosen);
        MakesCopies = statics.Any(x => x.Effect is BecomeCopy { Verb: "Becomes", Duration: null });
        TakesLifeForMana = Game.OffersLifeForMana(card);
        TakesNoMana = statics.Any(x => x.Effect is NoManaToCast);
        OnlyFrom = statics.Select(x => x.Effect).OfType<SpendOnlyManaFrom>().FirstOrDefault(x => x.Spells is null or Self)?.Sources as ObjectSelector;
        SpentWanted = ManaPayment.SpentWanted(card);
        Waterbent = ManaPayment.WaterbentBy(card);
        WaterbentX = ManaPayment.WaterbentXBy(card);
        MayWaterbend = ManaPayment.MayWaterbendBy(card);
        TriggersInExile = Triggers.HasSuspendedTriggers(card) || card.Abilities.OfType<TriggeredAbility>().Any(Triggers.WorksFromExile);
        ChangesMana = statics.Any(x => x.Effect is ManaProductionChange);
        AddsMana = card.Abilities.OfType<TriggeredAbility>().Any(ManaPayment.IsManaTrigger);
    }
}

/// <summary>What there is among an object's abilities, asked at every event and every priority; worked out once for the same characteristics, from what each ability is.</summary>
sealed class AbilityFacts
{
    [Flags]
    enum Kind { None = 0, Triggers = 1, Activates = 2, OffersCosts = 4, CastsFree = 8, ReducesByTargets = 16, SpendsSnow = 32, Sculpts = 64, Restricts = 128, TaxesByTargets = 256 }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ability, System.Runtime.CompilerServices.StrongBox<Kind>> _kinds = new();

    static Kind Of(Ability ability)
    {
        var said = ability as StaticAbility;
        return (ability is TriggeredAbility ? Kind.Triggers : 0) | (ability is ActivatedAbility or LoyaltyAbility ? Kind.Activates : 0)
            | (ability is AlternativeCost || said is { Effect: LetVariable { Effect: AlternativeCostOffer } } ? Kind.OffersCosts : 0)
            | (Game.FreeCastPermission(ability) is not null ? Kind.CastsFree : 0)
            | (said is not null && Game.ReducesByTargets(said) ? Kind.ReducesByTargets : 0)
            | (Game.TaxesByTargets(ability) ? Kind.TaxesByTargets : 0)
            | (said is { Effect: SpendManaAsThough { Spent: "Snow" } } ? Kind.SpendsSnow : 0)
            | (said is { Effect: SpaceSculptor } ? Kind.Sculpts : 0)
            | (said is { Effect: CastAsThoughFlash { Extra: null } or Optional { Effect: CastAsThoughFlash { Extra: null } } or CantPlay } ? Kind.Restricts : 0);
    }

    readonly Kind _all;

    public readonly ImmutableList<Ability> Abilities;

    public AbilityFacts(ImmutableList<Ability> abilities)
    {
        Abilities = abilities;
        foreach (var ability in abilities)
            _all |= _kinds.GetValue(ability, x => new(Of(x))).Value;
    }

    public bool Triggers => (_all & Kind.Triggers) != 0;

    public bool Activates => (_all & Kind.Activates) != 0;

    /// <summary>It may offer a cost for spells other than its own (Game.GrantsAlternative).</summary>
    public bool OffersCosts => (_all & Kind.OffersCosts) != 0;

    /// <summary>It lets others be cast without paying (Game.FreeCastPermission).</summary>
    public bool CastsFree => (_all & Kind.CastsFree) != 0;

    /// <summary>It makes spells cost less for what they target (Game.ReducedByTargets).</summary>
    public bool ReducesByTargets => (_all & Kind.ReducesByTargets) != 0;

    /// <summary>It makes spells cost more for what they target (Game.TaxedByTargets).</summary>
    public bool TaxesByTargets => (_all & Kind.TaxesByTargets) != 0;

    /// <summary>It lets snow mana be spent as another kind (ManaPayment.SnowAsAnyColor).</summary>
    public bool SpendsSnow => (_all & Kind.SpendsSnow) != 0;

    public bool Sculpts => (_all & Kind.Sculpts) != 0;

    /// <summary>It says what may not be played, or as though it had flash (Characteristics.Restricting).</summary>
    public bool Restricts => (_all & Kind.Restricts) != 0;
}

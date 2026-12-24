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

    /// <summary>It lets life be paid for mana in others' costs (Game.OfferOf).</summary>
    public readonly bool TakesLifeForMana;

    /// <summary>No mana can be spent to cast it.</summary>
    public readonly bool TakesNoMana;

    /// <summary>The sources whose mana alone may be spent to cast it.</summary>
    public readonly ObjectSelector OnlyFrom;

    /// <summary>The color it asks about having been spent to cast it, and how much of it.</summary>
    public readonly (Color? Color, int Amount) SpentWanted;

    CardFacts(CardDefinition card)
    {
        var statics = card.Abilities.OfType<StaticAbility>().ToList();
        States = statics.Count > 0;
        DefinesItself = Characteristics.DefinesItself(card);
        Leveled = card.Abilities.Any(x => x is ReplacementAbility replacement && Levels.GateOf(replacement) is not null);
        GivesNames = Game.NamesGiven(card.Abilities).Any();
        ChangesWords = statics.Any(x => x.Effect is ColorWordsBecomeChosen);
        TakesLifeForMana = Game.OffersLifeForMana(card);
        TakesNoMana = statics.Any(x => x.Effect is NoManaToCast);
        OnlyFrom = statics.Select(x => x.Effect).OfType<SpendOnlyManaFrom>().FirstOrDefault(x => x.Spells is null or Self)?.Sources as ObjectSelector;
        SpentWanted = ManaPayment.SpentWanted(card);
    }
}

/// <summary>What there is among an object's abilities, asked at every event and every priority; worked out once for the same characteristics.</summary>
sealed class AbilityFacts(ImmutableList<Ability> abilities)
{
    public readonly ImmutableList<Ability> Of = abilities;

    public readonly bool Triggers = abilities.Any(x => x is TriggeredAbility);

    public readonly bool Activates = abilities.Any(x => x is ActivatedAbility or LoyaltyAbility);

    /// <summary>It may offer a cost for spells other than its own, or their casting for none (Game.GrantsAlternative, Game.FreeCastPermission).</summary>
    public readonly bool OffersCosts = abilities.Any(x => x is AlternativeCost or StaticAbility { Effect: LetVariable { Effect: AlternativeCostOffer } }), CastsFree = abilities.Any(x => Game.FreeCastPermission(x) is not null);

    /// <summary>It makes spells cost less for what they target (Game.ReducedByTargets).</summary>
    public readonly bool ReducesByTargets = abilities.OfType<StaticAbility>().Any(Game.ReducesByTargets);

    /// <summary>It lets snow mana be spent as another kind (ManaPayment.SnowAsAnyColor).</summary>
    public readonly bool SpendsSnow = abilities.Any(x => x is StaticAbility { Effect: SpendManaAsThough { Spent: "Snow" } });

    public readonly bool Sculpts = abilities.Any(x => x is StaticAbility { Effect: SpaceSculptor });
}

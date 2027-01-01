namespace MTGEngine.Core;

/// <summary>An activated ability that works from a zone other than the battlefield: cycling from the hand, unearth from the graveyard.</summary>
public sealed record ZoneAbility(Zone Zone, ActivatedAbility Ability) : Ability;

/// <summary>Warp's end: the permanent is exiled, and its owner may cast it from exile on a later turn.</summary>
public sealed record ExileForLater : Effect;

/// <summary>Aura swap (702.65a): exchange this Aura with an Aura card in your hand that could enchant what it's attached to.</summary>
public sealed record AuraSwapEffect : Effect;

/// <summary>Abilities <see cref="Objects"/> gain until end of turn (backup's "it gains the following abilities"), unless it's this object itself.</summary>
public sealed record GrantUntilEndOfTurn(Selector Objects, IReadOnlyList<Ability> Abilities) : Effect;

/// <summary>"Max speed —": the ability works while its controller's speed is 4.</summary>
public sealed record AtMaxSpeed : Condition;

/// <summary>
/// "Solved —": the ability works once its Case has been solved. An ability of it already on the stack was activated
/// or triggered while it was, and resolves though the Case has left since ("sacrifice this Case: …").
/// </summary>
public sealed record IsSolved : Condition;

/// <summary>Sunburst's count: the colors of mana spent to cast the object.</summary>
public sealed record ColorsSpentToCast : Quantity;

/// <summary>"For as long as this artifact remains tapped": the source is tapped (read without its characteristics, which may depend on it).</summary>
public sealed record SourceTapped : Condition;

/// <summary>Ninjutsu's effect: this card from the hand onto the battlefield tapped and attacking.</summary>
public sealed record NinjutsuEnter : Effect;

/// <summary>Haunt: the card, in a graveyard, is exiled haunting the target creature; its "when the creature it haunts dies" then works from exile (see Triggers).</summary>
/// <summary>While the turn is in its combat steps: what "until end of combat" lasts for.</summary>
public sealed record DuringCombat : Condition;

/// <summary>The turn is in its combat of that number, counted from one ("only the chosen creatures can attack during that combat phase").</summary>
public sealed record DuringCombatNumber(int Number) : Condition;

public sealed record HauntCreature(Selector Target) : Effect
{
    /// <summary>"Exile it haunting target creature."</summary>
    public static HauntCreature AnyCreature() => new(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])));

    /// <summary>Whether a trigger is the haunting card's: "when the creature it haunts dies", alone or beside "when this creature enters".</summary>
    public static bool Fires(Event trigger) =>
        trigger switch
        {
            ObjectEvent { Subject: ObjectSelector { Filter.With: { } with }, Events: var events } => events.Contains("Dies") && with.Any(x => x is Related { Relation: Relation.HauntedBy }),
            EitherEvent either => either.Events.Any(Fires),
            _ => false,
        };
}

/// <summary>Tribute N's choice as the creature enters: an opponent may put N +1/+1 counters on it; whether they did is recorded on it ("Tribute": "Paid" or "NotPaid").</summary>
public sealed record TributeChoice(int Amount) : Effect;

/// <summary>Embalm's and eternalize's token: a copy of this card, except it's <see cref="Color"/>, a zombie in addition to its other types, with no mana cost, and (eternalize) <see cref="Size"/>/<see cref="Size"/>.</summary>
public sealed record ZombieCopyOfThis(string Color, int? Size = null) : Effect;

/// <summary>"Its +1/+1 counters" (modular): the counters of <see cref="Kind"/> on this object, as it last was on the battlefield once it has left.</summary>
public sealed record CountersItHad(string Kind) : Quantity;

/// <summary>Evolve's condition: the creature that entered has greater power or greater toughness than this creature.</summary>
public sealed record Evolves : Condition;

/// <summary>Saddle's effect, and "it becomes saddled until end of turn": the permanent is saddled this turn.</summary>
public sealed record BecomeSaddled(Selector Objects = null) : Effect;

/// <summary>A creature cast for its sneak cost enters attacking (and tapped).</summary>
public sealed record EnterAttacking : Effect;

/// <summary>Rampage's count: the creatures blocking this one beyond the first.</summary>
public sealed record BlockersBeyondFirst : Quantity;

/// <summary>Collect evidence N: exiling cards from your graveyard with total mana value N or more.</summary>
/// <summary>
/// Collect evidence N: exile cards from your graveyard with total mana value N or greater. Filter and Measure widen it (ExileFromGraveyardTotaling:
/// "black cards … with fifteen or more black mana symbols among their mana costs", Measure "BlackManaSymbols"). AsCost: a cost that says
/// "collect evidence", which is collecting it ("whenever you collect evidence"); as an effect the keyword action says so itself.
/// </summary>
public sealed record CollectEvidence(int Total, ObjectFilter Filter = null, string Measure = null, bool AsCost = false) : Effect;

/// <summary>Discarding the card whose ability this is (cycling).</summary>
public sealed record DiscardThis(bool Cycling = true) : Cost;

/// <summary>Tapping untapped creatures you control with total power N or more (crew).</summary>
public sealed record TapCreaturesWithPower(int Power, bool Saddle = false) : Cost;

/// <summary>
/// What keywords stand for, as IR the engine already runs: equip is an activated ability, prowess a trigger,
/// affinity a cost change, ward a "counter it unless" trigger. Keywords that are rules the engine reads where they
/// apply (flying, protection, landwalk, wither, persist) need nothing here; see <see cref="Keywords"/>.
/// </summary>
public static class KeywordAbilities
{
    /// <summary>The triggered abilities expanded from a keyword, with its name ("ward abilities of those creatures don't trigger").</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, string> ExpandedFrom = new();

    /// <summary>What X of a "soulshift x, where x is …" trigger is, counted as it was just before the creature died (Triggers): Kodama of the Center Tree is one of its own spirits.</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TriggeredAbility, Quantity> CountedAsItLeft = new();

    static readonly PlayerSelector You = new(PlayerKind.You);

    const string ModularOffer = "you may put its +1/+1 counters on target artifact creature";

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Optional> _offers = new();

    /// <summary>A keyword's "you may", with the words its player is asked in ("You may: PutCounters" was asked): one for each wording, the keywords being read again and again.</summary>
    static Optional Offer(Effect effect, string asked, Selector chooser = null)
    {
        // (Soulshift X: each X is counted in its own way.)
        return asked.Contains(" X ") ? Made() : _offers.GetOrAdd(asked, _ => Made());

        Optional Made()
        {
            var offer = new Optional(effect, chooser);
            Interpreter.MayText.AddOrUpdate(offer, asked);
            return offer;
        }
    }

    /// <summary>A keyword's parameter as a qualifier: a card type ("artifact", "creature") or a subtype ("goblin", "island").</summary>
    static Qualifier TypeQualifier(string word)
    {
        var quality = word.Trim();
        quality = char.ToUpperInvariant(quality[0]) + quality[1..];
        return new Qualifier(quality, Vocabulary: quality is "Artifact" or "Creature" or "Land" or "Enchantment" or "Planeswalker" or "Battle" ? "CardType" : "CreatureType");
    }
    static readonly Duration EndOfTurn = new UntilPhase(new PhaseRef("EndOfTurn"));
    static ObjectSelector Creatures(ObjectFilter filter = null) => new(Quantifier.Any, filter ?? new ObjectFilter(Kinds: [new Term("Creature", "CardType")]));

    static readonly ImmutableHashSet<string> _basicLandTypes = ["Plains", "Island", "Swamp", "Mountain", "Forest"];

    /// <summary>What a typecycling keyword searches for: "basic land" a basic land card, "plains" a Plains card, "sliver" a Sliver card.</summary>
    /// <summary>What an equip ability may attach its Equipment to: a creature you control, or what the keyword names ("equip Knight {1}", "equip legendary creature {3}", "equip planeswalker {1}", "equip creature token {1}").</summary>
    static ObjectFilter EquipFilter(string what)
    {
        var creature = new Term("Creature", "CardType");
        return what?.Trim().ToLowerInvariant() switch
        {
            null or "" or "creature" => new ObjectFilter(Kinds: [creature], Controller: new Controlled(You)),
            "legendary creature" => new ObjectFilter(Kinds: [creature], Qualifiers: [new Qualifier("Legendary", Vocabulary: "Supertype")], Controller: new Controlled(You)),
            "creature token" => new ObjectFilter(Kinds: [new Term("Token", "TokenWord")], Qualifiers: [new Qualifier("Creature", Vocabulary: "CardType")], Controller: new Controlled(You)),
            "planeswalker" => new ObjectFilter(Kinds: [new Term("Planeswalker", "CardType")], Controller: new Controlled(You)),
            var type => new ObjectFilter(Kinds: [creature], Qualifiers: [new Qualifier(char.ToUpperInvariant(type[0]) + type[1..], Vocabulary: "CreatureType")], Controller: new Controlled(You)),
        };
    }

    static ObjectFilter CycledFilter(string type)
    {
        if (string.IsNullOrWhiteSpace(type))
            return null;
        var library = new ZoneRef(nameof(Zone.Library));
        if (type == "basic land")
            return new ObjectFilter(Qualifiers: [new Qualifier("Basic", Vocabulary: "Supertype"), new Qualifier("Land", Vocabulary: "CardType")], Zone: library);
        if (type == "artifact land")
            return new ObjectFilter(Qualifiers: [new Qualifier("Artifact", Vocabulary: "CardType"), new Qualifier("Land", Vocabulary: "CardType")], Zone: library);
        var name = char.ToUpperInvariant(type[0]) + type[1..];
        return new ObjectFilter(Kinds: [new Term(name, _basicLandTypes.Contains(name) ? "LandType" : "CreatureType")], Zone: library);
    }

    /// <summary>The keyword actions a spell's keyword line does as it resolves ("scry 1.").</summary>
    public static readonly ImmutableHashSet<string> Actions = ["Scry", "Surveil", "Investigate", "Proliferate", "Fateseal", "Populate", "Bolster", "Explore", "Adapt", "Learn", "Clash", "Incubate", "Earthbend", "Support", "Amass", "Empower", "Venture"];

    /// <summary>The abilities each keyword line stands for, after the line; a spell's keyword actions as part of the spell.</summary>
    public static IEnumerable<Ability> Expand(IEnumerable<Ability> abilities, bool spell)
    {
        var list = abilities.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] is not KeywordLine line)
            {
                yield return list[i];
                continue;
            }
            yield return line;
            foreach (var keyword in line.Keywords)
                foreach (var expanded in Of(keyword, spell, list.Skip(i + 1).ToList()))
                {
                    _standsFor.AddOrUpdate(expanded, CardDefinition.Normalize(keyword.Keyword));
                    // "Mountaincycling {2}", "Equip {1}": an ability a keyword stands for is offered and logged by the keyword.
                    var activated = expanded switch { ActivatedAbility a => a, ZoneAbility z => z.Ability, _ => null };
                    if (activated?.Effect is { } done && Interpreter.Printed(done) is null && (keyword.Cost is not null || activated.Costs is not [TapCreaturesWithPower]))
                        Interpreter.AbilityText.AddOrUpdate(done, keyword.Cost is { } cost ? $"{Label(keyword)} {Game.CostText(cost)}" : Label(keyword));
                    // A trigger a keyword stands for (evoke's "when this enters, if it was evoked, sacrifice it") is named by the keyword.
                    if (expanded is TriggeredAbility { Effect: { } triggered })
                        Interpreter.TriggerText.AddOrUpdate(triggered, Label(keyword));
                    yield return expanded;
                }
        }
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ability, string> _standsFor = new();

    /// <summary>A keyword as it's printed: "Mountaincycling" for typecycling of mountains, "Aura swap" for AuraSwap.</summary>
    static string Label(KeywordInstance keyword)
    {
        if (CardDefinition.Normalize(keyword.Keyword) == "Typecycling" && keyword.Parameter is { Length: > 0 } type)
            return char.ToUpperInvariant(type[0]) + type[1..].ToLowerInvariant().Replace(" ", "") + "cycling";
        var spaced = System.Text.RegularExpressions.Regex.Replace(keyword.Keyword, "(?<=[a-z])(?=[A-Z])", " ");
        // "Equip planeswalker {1}" (Luxior, Giada's Gift), beside its "Equip {3}".
        var whom = CardDefinition.Normalize(keyword.Keyword) == "Equip" && keyword.Parameter is { Length: > 0 } only ? " " + only.ToLowerInvariant() : "";
        return char.ToUpperInvariant(spaced[0]) + spaced[1..].ToLowerInvariant() + whom;
    }

    /// <summary>
    /// The keyword an ability was expanded from: flanking for "whenever a creature without flanking blocks this creature
    /// …". A permanent that loses the keyword loses that ability with it (702.25a: flanking is the triggered ability).
    /// </summary>
    public static string StandsFor(Ability ability) => _standsFor.TryGetValue(ability, out var keyword) ? keyword : null;

    /// <summary>Living metal, as "as long as it's your turn, {this} is a creature in addition to its other types" lowers.</summary>
    static readonly Ability _livingMetal = IrJson.Deserialize<Ability>("""{"$kind":"StaticAbility","Effect":{"$kind":"BecomesAspect","Objects":{"$kind":"Self"},"Aspects":[{"Value":"Creature","Vocabulary":"CardType"}],"InAddition":true,"Negated":false,"Verb":"IsA"},"While":{"$kind":"ItsPhase","Phase":{"Phase":"Turn","Whose":{"$kind":"PlayerSelector","Kind":"You"},"Next":false},"Negated":false,"First":false}}""");

    /// <summary>Undaunted in a two-player game, as "this spell costs {1} less to cast" lowers.</summary>
    static readonly Ability _undaunted = IrJson.Deserialize<Ability>("""{"$kind":"SpellAbility","Effect":{"$kind":"CostModification","Spells":{"$kind":"Self"},"Amount":{"Symbols":["{1}"]},"Change":"Less","Action":"Cast","ColoredOnly":false}}""");

    /// <summary>Ravenous's two abilities, as "this creature enters with x +1/+1 counters on it" and "when this creature enters, if x is 5 or more, draw a card" lower.</summary>
    static readonly Ability[] _ravenous =
    [
        IrJson.Deserialize<Ability>("""{"$kind":"ReplacementAbility","Effect":{"$kind":"EntersBattlefield","Objects":{"$kind":"Self"},"With":[{"$kind":"PutCounters","Counters":{"Kind":"+1/+1","Count":{"$kind":"Variable","Name":"X"},"Additional":false}}],"NextTime":false}}"""),
        IrJson.Deserialize<Ability>("""{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["EntersTheBattlefield"]},"Effect":{"$kind":"Draw","Player":{"$kind":"PlayerSelector","Kind":"You"},"Count":{"$kind":"Fixed","Value":1}},"If":{"$kind":"CompareCount","Count":{"$kind":"Variable","Name":"X"},"Comparison":"GreaterOrEqual","Threshold":{"$kind":"Fixed","Value":5}}}"""),
    ];

    /// <summary>
    /// Vanishing's two triggers (702.63a): each upkeep a time counter comes off, and "when the last time counter is removed from this
    /// permanent, sacrifice it", whatever removed it (Clockspinning, time travel).
    /// </summary>
    static IEnumerable<Ability> Vanishing()
    {
        yield return new TriggeredAbility(new PhaseEvent(new PhaseRef("Upkeep", Whose: You)),
            new RemoveCounters(new Self(), new CounterSpec("time", new Fixed(1))),
            new HasCountersCondition(new Self(), new CounterSpec("time", null)));
        yield return new TriggeredAbility(new NamedEvent("LastCounterRemoved"), new Sacrifice(You, new Self()),
            new HasCountersCondition(new Self(), new CounterSpec("time", null), Negated: true));
    }

    static IEnumerable<Ability> Of(KeywordInstance keyword, bool spell, IReadOnlyList<Ability> following)
    {
        var name = CardDefinition.Normalize(keyword.Keyword);
        var amount = keyword.Amount is Fixed { Value: var n } ? n : 1;
        switch (name)
        {
            // Job select: when this equipment enters, create a 1/1 colorless Hero token and attach this to it. Living weapon: a 0/0 black Phyrexian Germ.
            case "JobSelect":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sequence([
                    new CreateTokens(new TokenSpec(Types: ["Creature"], Subtypes: ["Hero"], Power: new Fixed(1), Toughness: new Fixed(1)), new Fixed(1)),
                    new Attach(new Self(), new ObjectSelector(Quantifier.Those, new ObjectFilter()))]));
                break;
            case "LivingWeapon":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sequence([
                    new CreateTokens(new TokenSpec(Types: ["Creature"], Subtypes: ["Phyrexian", "Germ"], Colors: ["Black"], Power: new Fixed(0), Toughness: new Fixed(0)), new Fixed(1)),
                    new Attach(new Self(), new ObjectSelector(Quantifier.Those, new ObjectFilter()))]));
                break;
            // (Never to itself, 301.5c: Ghostfire Blade animated by Ensoul Artifact was offered as its own equip's target.)
            case "Equip" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost], new Attach(new Self(), new ObjectSelector(Quantifier.Target, EquipFilter(keyword.Parameter), Other: true)));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // "Fortify {3}": attach to target land you control, as a sorcery.
            case "Fortify" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost], new Attach(new Self(), new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Land", "CardType")], Controller: new Controlled(You)))));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // "Aura swap {2}{u}" (702.65a): exchange this Aura with an Aura card in your hand.
            case "AuraSwap" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost], new AuraSwapEffect());
                break;
            case "Cycling" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Hand, new ActivatedAbility([cost, new DiscardThis()], new Draw(You, new Fixed(1))));
                break;
            case "Typecycling" when keyword.Cost is { } cost && CycledFilter(keyword.Parameter) is { } wanted:
                yield return new ZoneAbility(Zone.Hand, new ActivatedAbility([cost, new DiscardThis()], new SearchLibrary(You, nameof(Zone.Library),
                    [new ObjectSelector(Quantifier.Count, wanted, new Fixed(1))], Reveal: true,
                    Placement: new ChangeZone(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Found", Vocabulary: "Provenance")])), new ZoneRef(nameof(Zone.Hand))),
                    Ending: new Shuffle())));
                break;
            case "Unearth" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Graveyard, new ActivatedAbility([cost], new Sequence([
                    new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield))),
                    new Pump(new Self(), Keywords: [new KeywordInstance("Haste")]),
                    new Replacement(new ObjectEvent(new Self(), ["LeaveTheBattlefield"]), new Exile(new Self())),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new Exile(new Self())),
                ])));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Craft with artifact {2}{U}: "{2}{U}, exile this artifact, exile another artifact you control or an artifact card from your
            // graveyard: return this card transformed under its owner's control. Craft only as a sorcery." The material is a card type or a subtype.
            case "Craft" when keyword.Cost is { } cost:
            {
                // "Craft with one or more dinosaurs": any number of them, at least one.
                // "Craft with two creatures": that many; "craft with one or more" alone: any permanents you control and/or cards in your graveyard.
                var parameter = (keyword.Parameter ?? "artifact").Trim();
                var materialZone = new ZoneRef($"{nameof(Zone.Battlefield)}/{nameof(Zone.Graveyard)}", new PlayerSelector(PlayerKind.You));
                // "Craft with a dinosaur, a merfolk, a pirate, and a vampire": one of each, together.
                if (parameter.Contains(',') && parameter.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => x.StartsWith("and ", StringComparison.OrdinalIgnoreCase) ? x[4..] : x)
                        .Select(x => x.StartsWith("a ", StringComparison.OrdinalIgnoreCase) ? x[2..] : x.StartsWith("an ", StringComparison.OrdinalIgnoreCase) ? x[3..] : null).ToList() is { } each
                    && each.All(x => x is { Length: > 0 } && !x.Contains(' ')))
                {
                    var parts = each.Select(x => (Selector)new ObjectSelector(Quantifier.Count,
                        new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Any), nameof(ObjectKind))], Qualifiers: [TypeQualifier(x)], Zone: materialZone), new Fixed(1), Other: true)).ToList();
                    yield return new ActivatedAbility([cost, new ActionCost(new Exile(new Self())), new ActionCost(new Exile(new Union(parts, Connective.And)))],
                        new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), UnderControlOf: new PlayerSelector(PlayerKind.OwnerOf, new Self()), States: ["Transformed"]));
                    yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                    break;
                }
                // "Craft with four or more red instant and/or sorcery cards": cards, so from the graveyard only.
                if (parameter.Equals("four or more red instant and/or sorcery cards", StringComparison.OrdinalIgnoreCase))
                {
                    var spells = new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Red", Vocabulary: "ManaColor")],
                        With: [new QualifierChoice([new Qualifier("Instant", Vocabulary: "CardType"), new Qualifier("Sorcery", Vocabulary: "CardType")], Connective.Or)], Zone: new ZoneRef(nameof(Zone.Graveyard), new PlayerSelector(PlayerKind.You))), new Special("FourOrMore"));
                    yield return new ActivatedAbility([cost, new ActionCost(new Exile(new Self())), new ActionCost(new Exile(spells))],
                        new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), UnderControlOf: new PlayerSelector(PlayerKind.OwnerOf, new Self()), States: ["Transformed"]));
                    yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                    break;
                }
                // "Craft with four or more nonlands with activated abilities": at least four.
                string orMore = null;
                foreach (var (least, kind) in new[] { ("two", "TwoOrMore"), ("three", "ThreeOrMore"), ("four", "FourOrMore"), ("five", "FiveOrMore") })
                    if (parameter.StartsWith(least + " or more ", StringComparison.OrdinalIgnoreCase))
                    {
                        orMore = kind;
                        parameter = parameter[(least.Length + " or more ".Length)..].Trim();
                    }
                if (orMore is not null)
                {
                    List<Qualifier> wanted = [];
                    if (parameter.EndsWith(" with activated abilities", StringComparison.OrdinalIgnoreCase))
                    {
                        parameter = parameter[..^" with activated abilities".Length].Trim();
                        wanted.Add(new Qualifier("ActivatedAbility", Vocabulary: "AbilityPresence"));
                    }
                    parameter = parameter.TrimEnd('s');
                    if (parameter.StartsWith("non", StringComparison.OrdinalIgnoreCase))
                        wanted.Add(TypeQualifier(parameter[3..]) with { Negated = true });
                    else if (parameter.Length > 0)
                        wanted.Add(TypeQualifier(parameter));
                    var several = new ObjectSelector(Quantifier.Count,
                        new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Any), nameof(ObjectKind))], Qualifiers: wanted, Zone: materialZone), new Special(orMore), Other: true);
                    yield return new ActivatedAbility([cost, new ActionCost(new Exile(new Self())), new ActionCost(new Exile(several))],
                        new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), UnderControlOf: new PlayerSelector(PlayerKind.OwnerOf, new Self()), States: ["Transformed"]));
                    yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                    break;
                }
                var oneOrMore = parameter.StartsWith("one or more", StringComparison.OrdinalIgnoreCase);
                if (oneOrMore)
                    parameter = parameter["one or more".Length..].Trim().TrimEnd('s');
                // "Craft with two that share a card type" (Eye of Ojer Taq): any two of the kind.
                IReadOnlyList<Predicate> alike = null;
                if (parameter.EndsWith(" that share a card type", StringComparison.OrdinalIgnoreCase))
                {
                    parameter = parameter[..^" that share a card type".Length] + " ";
                    alike = [new ShareAspect("CardType")];
                }
                var counted = parameter.Split(' ', 2) is [var word, var rest] && word.ToLowerInvariant() switch { "two" => 2, "three" => 3, "four" => 4, "five" => 5, "six" => 6, _ => 0 } is > 0 and var number ? number : 1;
                if (counted > 1)
                    parameter = parameter.Split(' ', 2)[1].Trim().TrimEnd('s');
                Qualifier[] qualifiers = parameter.Length == 0 ? [] : [TypeQualifier(parameter)];
                var materials = new ObjectSelector(Quantifier.Count,
                    new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Any), nameof(ObjectKind))], Qualifiers: qualifiers, With: alike, Zone: new ZoneRef($"{nameof(Zone.Battlefield)}/{nameof(Zone.Graveyard)}", new PlayerSelector(PlayerKind.You))),
                    oneOrMore ? new Special("OneOrMore") : new Fixed(counted), Other: true);
                yield return new ActivatedAbility([cost, new ActionCost(new Exile(new Self())), new ActionCost(new Exile(materials))],
                    new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)), UnderControlOf: new PlayerSelector(PlayerKind.OwnerOf, new Self()), States: ["Transformed"]));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            }
            // Champion a goblin: "when this enters, sacrifice it unless you exile another goblin you control. When this leaves the
            // battlefield, that card returns to the battlefield under its owner's control."
            case "Champion":
            {
                var another = new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Permanent), nameof(ObjectKind))], Controller: new Controlled(You),
                    // "Champion a goblin or shaman" (Lightning Crafter): either.
                    With: [new QualifierChoice([.. (keyword.Parameter ?? "creature").Split(" or ").Select(TypeQualifier)])]), Other: true);
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                    new UnlessPaid(new Sacrifice(You, new Self()), new PayCost(new ActionCost(new Exile(another)))));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["LeavesTheBattlefield"]),
                    new ChangeZone(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], With: [new Related(Relation.ExiledWith, new Self())])), new ZoneRef(nameof(Zone.Battlefield))));
                break;
            }
            // Hideaway N: "when this enters, look at the top N cards of your library, exile one face down, then put the rest on the bottom in a random order."
            case "Hideaway" when keyword.Amount is Fixed:
            {
                var card = new Term(nameof(ObjectKind.Card), nameof(ObjectKind));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sequence([
                    new LookAt(You, new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [card], Qualifiers: [new Qualifier("Top", Vocabulary: "Position")], Zone: new ZoneRef(nameof(Zone.Library), You)), new Fixed(amount))),
                    new Exile(new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [card], Qualifiers: [new Qualifier("LookedAtThisWay", Vocabulary: "AffectedThisWay")]), new Fixed(1)), Manner: "FaceDown"),
                    new ChangeZone(new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [card])), new ZoneRef(nameof(Zone.Library), You, nameof(Position.Bottom), "Random")),
                ]));
                break;
            }
            // Reconfigure {2}: "{2}: attach to target creature you control; or unattach from a creature. Reconfigure only as a sorcery.
            // While attached, this isn't a creature."
            case "Reconfigure" when keyword.Cost is { } cost:
            {
                var creature = new Term("Creature", "CardType");
                yield return new ActivatedAbility([cost], new ModalEffect("One", [
                    new Mode(new Attach(new Self(), new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [creature], Controller: new Controlled(You)), Other: true))),
                    new Mode(new Attach(new Self(), null)),
                ], Texts: ["Attach to target creature you control", "Unattach from a creature"]));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                yield return new StaticAbility(new BecomesAspect(new Self(), [creature], Negated: true), new Did(new Remains(new Self(), "Attached")));
                break;
            }
            // Battle cry: whenever this creature attacks, each other attacking creature gets +1/+0 until end of turn.
            case "BattleCry":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]),
                    new Pump(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Attacking", Vocabulary: "CombatState")]), Other: true),
                        Power: new Fixed(1), Toughness: new Fixed(0), Duration: new ThisTurn()));
                break;
            // For Mirrodin!: when this equipment enters, create a 2/2 red Rebel creature token, then attach this to it.
            case "ForMirrodin":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sequence([
                    new CreateTokens(new TokenSpec(Types: ["Creature"], Subtypes: ["Rebel"], Colors: ["Red"], Power: new Fixed(2), Toughness: new Fixed(2)), new Fixed(1)),
                    new Attach(new Self(), new ObjectSelector(Quantifier.Those, new ObjectFilter()))]));
                break;
            // Mobilize N: whenever this creature attacks, create N tapped and attacking 1/1 red Warrior tokens; sacrifice them at the beginning of the next end step
            // (that one alone, where they can't be sacrificed in it: Zurgo, Thunder's Decree; and not what is a copy of such a token).
            // "Mobilize x, where x is the number of creature cards in your graveyard": x counted as the trigger resolves.
            case "Mobilize" when keyword.Amount is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Sequence([
                    new CreateTokens(new TokenSpec(Types: ["Creature"], Subtypes: ["Warrior"], Colors: ["Red"], Power: new Fixed(1), Toughness: new Fixed(1), Tapped: true, Attacking: true), keyword.Amount is Fixed ? new Fixed(amount) : keyword.Amount),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new Sacrifice(You, new Reference(null, "them")))]));
                break;
            // Enlist: as this creature attacks, you may tap a nonattacking creature you control without summoning sickness (702.154a: untapped, and
            // hasty or yours since the turn began); when you do, add its power to this creature's until end of turn.
            case "Enlist":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), Offer(new Sequence([
                    new Tap(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Attacking", true, "CombatState"), new Qualifier("Untapped", false, "TapState")], Controller: new Controlled(You),
                        With: [new QualifierChoice([new Qualifier("Haste", false, "Keyword"), new Qualifier("ControlledSinceYourLastTurnBegan", false, "History")])]), Other: true)),
                    // (With none to tap, nothing is enlisted.)
                    new Conditional(new ThereAre(new ObjectSelector(Quantifier.Those, new ObjectFilter())), new Sequence([
                        new Pump(new Self(), Power: new CharacteristicOf(new ObjectSelector(Quantifier.Those, new ObjectFilter()), "Power"), Toughness: new Fixed(0), Duration: new ThisTurn()),
                        new KeywordAction([new KeywordInstance("Enlisted")])]))]), "you may tap a nonattacking creature you control without summoning sickness. when you do, add its power to {this}'s until end of turn", You));
                break;
            // Afterlife N: when this creature dies, create N 1/1 white and black Spirit creature tokens with flying.
            // Exploit: when this creature enters, you may sacrifice a creature (KeywordActions; "when this creature exploits a creature" triggers on the sacrifice).
            case "Exploit":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new KeywordAction([new KeywordInstance("Exploit")]));
                break;
            // Impending N: cast for its impending cost it enters with N time counters and is no creature while it has any (Game.MoveToZone, Characteristics);
            // "at the beginning of your end step, remove a time counter from it" is the reminder's trigger, dropped with the reminder, so it is given here.
            case "Impending" when !spell:
                yield return new TriggeredAbility(new PhaseEvent(new PhaseRef("EndStep", "Beginning", You)), new RemoveCounters(new Self(), new CounterSpec("time", new Fixed(1))),
                    new HasCountersCondition(new Self(), new CounterSpec("time", null)));
                break;
            // Haunt on a creature: when it dies, exile it haunting target creature (a spell's is set off as it resolves; see Game).
            case "Haunt" when !spell:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]), HauntCreature.AnyCreature());
                break;
            // Undaunted: this spell costs {1} less to cast for each opponent; with one opponent, {1} less.
            case "Undaunted":
                yield return _undaunted;
                break;
            // Ravenous: this creature enters with X +1/+1 counters on it; if X is 5 or more, draw a card when it enters.
            // Living metal: during your turn, this vehicle is also a creature.
            case "LivingMetal" when !spell:
                yield return _livingMetal;
                break;
            case "Ravenous" when !spell:
                foreach (var ravenous in _ravenous)
                    yield return ravenous;
                break;
            // Squad: when this creature enters, create a token that's a copy of it for each time its squad cost was paid (Game casting).
            case "Squad" when !spell:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new CreateTokens(new TokenCopy(new Self()), new Special("TimesSquadPaid")));
                break;
            case "Afterlife" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]),
                    new CreateTokens(new TokenSpec(Types: ["Creature"], Subtypes: ["Spirit"], Colors: ["White", "Black"], Power: new Fixed(1), Toughness: new Fixed(1), Keywords: [new KeywordInstance("Flying")]), new Fixed(amount)));
                break;
            // Provoke: whenever this creature attacks, you may have target creature defending player controls untap and block it if able.
            case "Provoke":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), Offer(new Sequence([
                    new Untap(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.DefendingPlayer))))),
                    new MustBlock(new ObjectSelector(Quantifier.Those, new ObjectFilter()), new Self(), new ThisTurn())]), "you may have target creature defending player controls untap and block {this} if able", You));
                break;
            // Increment: whenever you cast a spell, if the mana spent on it is greater than this creature's power or toughness, put a +1/+1 counter on it.
            case "Increment":
            {
                var thatSpell = new ObjectSelector(Quantifier.Those, new ObjectFilter());
                yield return new TriggeredAbility(new SpellCastEvent(You, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))]))),
                    new Conditional(new Or([
                        new ManaSpent(new Bound(new CharacteristicOf(new Self(), "Power"), Comparison.Greater), thatSpell),
                        new ManaSpent(new Bound(new CharacteristicOf(new Self(), "Toughness"), Comparison.Greater), thatSpell)]),
                    new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1)))));
                break;
            }
            // Training: whenever this creature attacks with another creature with greater power, put a +1/+1 counter on this creature.
            case "Training":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Sequence([new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))), new KeywordAction([new KeywordInstance("Trained")])]),
                    new Controls(You, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Attacking", Vocabulary: "CombatState")],
                        With: [new CharacteristicCompared("Power", Comparison.Greater, new Self(), "Power")]), Other: true)));
                break;
            // Amplify N: as this creature enters, put N +1/+1 counters on it for each card sharing a creature type with it that you reveal from your hand (all of them).
            case "Amplify" when keyword.Amount is Fixed:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(null, new CounterSpec("+1/+1", new Product(new Fixed(amount),
                    new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], With: [new SharesCharacteristic("CreatureType", new Self())], Zone: new ZoneRef(nameof(Zone.Hand), You)))))))]));
                break;
            // Devour N: as this creature enters, you may sacrifice any number of creatures; it enters with N +1/+1 counters for each.
            // "Devour food 3", "devour artifact 1", "devour land 3": that kind instead of creatures.
            case "Devour" when keyword.Amount is Fixed:
                var devoured = keyword.Parameter switch
                {
                    "Food" => new Term("Food", "CreatureType"),
                    "Artifact" or "Land" => new Term(keyword.Parameter, "CardType"),
                    _ => new Term("Creature", "CardType"),
                };
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [
                    new Sacrifice(You, new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [devoured], Controller: new Controlled(You)), new Special("AnyNumber"), UpTo: true, Other: true)),
                    new PutCounters(null, new CounterSpec("+1/+1", new Product(new Fixed(amount), new Special("ThatMany"))))]));
                break;
            // Tribute N: as this creature enters, an opponent of your choice may put N +1/+1 counters on it ("if tribute wasn't paid, …" reads the choice).
            case "Tribute" when keyword.Amount is Fixed:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new TributeChoice(amount)]));
                break;
            case "LevelUp" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost], new PutCounters(new Self(), new CounterSpec("level", new Fixed(1))));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            case "Crew":
                yield return new ActivatedAbility([new TapCreaturesWithPower(amount)], new Animate(new Self(), Types: ["Creature"], InAddition: true, Duration: new ThisTurn()));
                break;
            case "Prowess":
                yield return new TriggeredAbility(
                    new SpellCastEvent(You, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Spell", nameof(ObjectKind))], Qualifiers: [new Qualifier("Creature", true, "CardType")]))),
                    new Pump(new Self(), new Fixed(1), new Fixed(1), Duration: EndOfTurn));
                break;
            case "Exalted":
                yield return new TriggeredAbility(
                    new ObjectEvent(Creatures(new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(You))), ["AttacksAlone"]),
                    new Pump(new Reference(null, "it"), new Fixed(1), new Fixed(1), Duration: EndOfTurn));
                break;
            // Melee: whenever it attacks, +1/+1 until end of turn for each opponent you attacked this combat. With one opponent,
            // +1/+1 when it attacks a player (not when only a planeswalker is attacked).
            case "Melee":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Pump(new Self(), new Fixed(1), new Fixed(1), PerEach: new Special("PlayersYouAttackedThisCombat"), Duration: EndOfTurn));
                break;
            // Dethrone: whenever it attacks the player with the most life or tied for most life, a +1/+1 counter on it. With two
            // players, the defending player has at least as much life as you.
            case "Dethrone":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["AttacksAPlayer"]), new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))),
                    If: new CompareCount(new LifeTotal(new PlayerSelector(PlayerKind.DefendingPlayer)), Comparison.GreaterOrEqual, new LifeTotal(new PlayerSelector(PlayerKind.You))));
                break;
            case "Flanking":
                yield return new TriggeredAbility(
                    new CombatEncounterEvent(new Self(), "BecomesBlockedBy", Creatures(new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new HasKeywords(["Flanking"], true)]))),
                    new Pump(new Reference(null, "that creature"), new Fixed(-1), new Fixed(-1), Duration: EndOfTurn));
                break;
            // Bushido N; "bushido x, where x is the number of attacking creatures" counts x as the trigger resolves.
            case "Bushido":
            {
                var bonus = keyword.Amount is null or Fixed ? new Fixed(amount) : keyword.Amount;
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["BlocksOrBecomesBlocked"]), new Pump(new Self(), bonus, bonus, Duration: EndOfTurn));
                break;
            }
            // Rampage N: whenever it becomes blocked, +N/+N until end of turn for each creature blocking it beyond the first.
            case "Rampage":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["BecomesBlocked"]), new Pump(new Self(), new Fixed(amount), new Fixed(amount), PerEach: new BlockersBeyondFirst(), Duration: EndOfTurn));
                break;
            case "Bloodthirst":
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(null, new CounterSpec("+1/+1", keyword.Amount is null or Fixed ? new Fixed(amount)
                        // "Bloodthirst x": the total damage your opponents have been dealt this turn (702.54b).
                        : new DamageOrLifeTotal("Damage", "Dealt", new PlayerSelector(PlayerKind.YourOpponents), "ThisTurn")))],
                    If: new Happened(new PlayerAction(new PlayerSelector(PlayerKind.AnyOpponent), "WasDealtDamage"), "ThisTurn")));
                break;
            case "Ward" when keyword.Cost is { } cost:
            {
                var thatSpell = new Reference(null, "that spell");
                Effect asks = new UnlessPaid(new CounterSpell(thatSpell), new PayCost(cost, new PlayerSelector(PlayerKind.ControllerOf, thatSpell)));
                // "Ward {x}, where x is the number of experience counters you have" (Minthara, Merciless Soul): x as the ward ability resolves, as echo's.
                if (keyword.Amount is { } counted and not Fixed && cost is PayMana { Symbols: var wardSymbols } && wardSymbols.Any(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase)))
                    asks = new LetVariable(asks, "X", counted);
                var ward = new TriggeredAbility(
                    new ObjectEvent(new Self(), ["BecomesTarget"], By: "SpellOrAbility", ByController: new Controlled(new PlayerSelector(PlayerKind.YourOpponents))),
                    asks);
                // Known as ward's by reference: a written "counter it unless its controller pays" lowers the same.
                ExpandedFrom.AddOrUpdate(ward, "Ward");
                yield return ward;
                break;
            }
            case "Echo" when keyword.Cost is { } cost:
            {
                // The payment is the keyword's, so "you may pay {0} rather than pay the echo cost" can be offered beside it (Interpreter, UnlessPaid).
                Effect echo = new Sequence([new UnlessPaid(new Sacrifice(You, new Self()), new PayCost(new KeywordCost(new KeywordInstance("Echo", Cost: cost)))),
                    new PutCounters(new Self(), new CounterSpec("echo-paid", new Fixed(1)))]);
                // "Echo {x}, where x is your life total": x as the echo is paid.
                if (keyword.Amount is { } x and not Fixed && cost is PayMana { Symbols: var symbols } && symbols.Any(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase)))
                    echo = new LetVariable(echo, "X", x);
                yield return new TriggeredAbility(
                    new PhaseEvent(new PhaseRef("Upkeep", Whose: You)),
                    echo,
                    new HasCountersCondition(new Self(), new CounterSpec("echo-paid", null), Negated: true));
                break;
            }
            // Vanishing N: enters with N time counters; each upkeep one comes off, and when the last does it's sacrificed.
            case "Vanishing" when keyword.Amount is Fixed { Value: > 0 }:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("time", new Fixed(amount)))]));
                foreach (var ticking in Vanishing())
                    yield return ticking;
                break;
            // Vanishing with no number: the counters come from another ability ("enters with a time counter on it for each Island you control").
            case "Vanishing" when keyword.Amount is null:
                foreach (var ticking in Vanishing())
                    yield return ticking;
                break;
            // Fading N: enters with N fade counters; each upkeep one comes off, or it's sacrificed if none can.
            case "Fading" when keyword.Amount is Fixed { Value: > 0 }:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("fade", new Fixed(amount)))]));
                yield return new TriggeredAbility(
                    new PhaseEvent(new PhaseRef("Upkeep", Whose: You)),
                    new Conditional(new HasCountersCondition(new Self(), new CounterSpec("fade", null)),
                        new RemoveCounters(new Self(), new CounterSpec("fade", new Fixed(1))),
                        new Sacrifice(You, new Self())));
                break;
            case "CumulativeUpkeep" when keyword.Cost is { } cost:
            {
                var age = new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term("Counter", nameof(ObjectKind))], Qualifiers: [new Qualifier("age", Vocabulary: "CounterKind")], With: [new Related(Relation.On, new Self())])));
                yield return new TriggeredAbility(
                    new PhaseEvent(new PhaseRef("Upkeep", Whose: You)),
                    new Sequence([new PutCounters(new Self(), new CounterSpec("age", new Fixed(1))), new UnlessPaid(new Sacrifice(You, new Self()), new PayCost(cost, PerEach: age))]));
                break;
            }
            // Soulshift N: when it dies, you may return a spirit card with mana value N or less from your graveyard to your hand.
            // "Soulshift x, where x is the number of spirits you control": x counted just before it died.
            case "Soulshift" when keyword.Amount is { } most:
                var soulshift = new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]), Offer(new ChangeZone(
                    new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Spirit", Vocabulary: "CreatureType")],
                        With: [new CharacteristicBound(["ManaValue"], most is Fixed ? new Fixed(amount) : new Variable("X"), Comparison.LessOrEqual)], Zone: new ZoneRef(nameof(Zone.Graveyard), You))),
                    new ZoneRef(nameof(Zone.Hand), You)), $"you may return target spirit card with mana value {(most is Fixed ? amount : "X")} or less from your graveyard to your hand"));
                if (most is not Fixed)
                    CountedAsItLeft.AddOrUpdate(soulshift, most);
                yield return soulshift;
                break;
            // (Riot's choice: RiotChoice below.)
            // Fabricate N: when it enters, N +1/+1 counters on it or N 1/1 colorless servo artifact creature tokens.
            case "Fabricate" when keyword.Amount is Fixed:
            {
                // Each option reads as what it does, not as its kind ("PutCounters", "CreateTokens").
                var counters = new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(amount)));
                var servos = new CreateTokens(new TokenSpec(Types: ["Artifact", "Creature"], Subtypes: ["Servo"], Power: new Fixed(1), Toughness: new Fixed(1)), new Fixed(amount));
                Interpreter.AbilityText.AddOrUpdate(counters, amount == 1 ? "Put a +1/+1 counter on it" : $"Put {amount} +1/+1 counters on it");
                Interpreter.AbilityText.AddOrUpdate(servos, amount == 1 ? "Create a 1/1 colorless Servo artifact creature token" : $"Create {amount} 1/1 colorless Servo artifact creature tokens");
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new ChoiceOf([counters, servos]));
                break;
            }
            // Renown N: when it deals combat damage to a player, if it isn't renowned, N +1/+1 counters and it becomes renowned.
            case "Renown" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["DealsCombatDamageToAPlayer"]),
                    new Sequence([new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(amount))), new PutCounters(new Self(), new CounterSpec("renowned", new Fixed(1)))]),
                    new HasCountersCondition(new Self(), new CounterSpec("renowned", null), Negated: true));
                break;
            // Sunburst: it enters with a +1/+1 counter (a charge counter if it isn't a creature) for each color of mana spent to cast it.
            case "Sunburst" when !spell:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("sunburst", new ColorsSpentToCast()))]));
                break;
            // Ninjutsu: {cost}, return an unblocked attacker you control to its owner's hand: put this card onto the battlefield tapped and attacking (once blockers are declared; see Game).
            case "Ninjutsu" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Hand, new ActivatedAbility([cost, new ActionCost(new ChangeZone(
                    new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Unblocked", Vocabulary: "CombatState")], Controller: new Controlled(You))),
                    new ZoneRef(nameof(Zone.Hand))))], new NinjutsuEnter()));
                break;
            // Gift: promised as it's cast (see Game), given by an ability that triggers as the permanent enters (an instant or sorcery gives it as it resolves).
            case "Gift" when !spell:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new KeywordAction([new KeywordInstance("Gift")]), new WasCastWith(new Self(), "GiftPromised"));
                break;
            // Offspring: paid as it's cast (see Game), a 1/1 token copy of it as it enters.
            case "Offspring" when keyword.Cost is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                    new CreateTokens(new TokenCopy(new Self(), Stats: new StatsMod(new Fixed(1), new Fixed(1))), new Fixed(1)), new WasCastWith(new Self(), "Offspring"));
                break;
            // Warp: cast for the warp cost (see Game), exiled at the next end step, castable from exile on a later turn.
            case "Warp" when keyword.Cost is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new ExileForLater()), new WasCastWith(new Self(), "Warped"));
                break;
            // Backup N: as it enters, N +1/+1 counters on target creature, which (if another) gains the abilities below until end of turn.
            case "Backup" when keyword.Amount is Fixed:
            {
                var backed = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Binding: "#backup");
                var it = new Reference("#backup", "it");
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sequence([
                    new PutCounters(backed, new CounterSpec("+1/+1", new Fixed(amount))),
                    new GrantUntilEndOfTurn(it, following.Where(x => x is not (EffectLine or SpellAbility)).ToList()),
                ]));
                break;
            }
            // Awaken N: cast for the awaken cost (see Game), it also puts N +1/+1 counters on target land you control, which becomes a 0/0 elemental creature with haste.
            case "Awaken" when spell && keyword.Cost is not null && keyword.Amount is Fixed:
            {
                var land = new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Land", "CardType")], Controller: new Controlled(You)), Binding: "#awaken");
                var it = new Reference("#awaken", "it");
                yield return new SpellAbility(new Conditional(new WasCastWith(new Self(), "Awakened"), new Sequence([
                    new PutCounters(land, new CounterSpec("+1/+1", new Fixed(amount))),
                    new Animate(it, new Fixed(0), new Fixed(0), Subtypes: ["Elemental"], Types: ["Creature"], Keywords: [new KeywordInstance("Haste")], InAddition: true),
                ])));
                break;
            }
            // Evoke: cast for the evoke cost (see Game), it's sacrificed when it enters.
            case "Evoke" when keyword.Cost is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new Sacrifice(You, new Self()), new WasCastWith(new Self(), "Evoked"));
                break;
            // Dash: cast for the dash cost (see Game), it has haste and returns to its owner's hand at the next end step.
            case "Dash" when keyword.Cost is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Hand)))), new WasCastWith(new Self(), "Dashed"));
                break;
            // Scavenge: {cost}, exile this card from your graveyard: +1/+1 counters equal to its power on target creature, as a sorcery.
            case "Scavenge" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Graveyard, new ActivatedAbility([cost, new ActionCost(new Exile(new Self()))],
                    new PutCounters(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])), new CounterSpec("+1/+1", new CharacteristicOf(new Self(), "Power")))));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Embalm and eternalize: {cost}, exile this card from your graveyard: a token copy of it, a white (or black 4/4) zombie with no mana cost, as a sorcery.
            case "Embalm" or "Eternalize" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Graveyard, new ActivatedAbility([cost, new ActionCost(new Exile(new Self()))],
                    name == "Embalm" ? new ZombieCopyOfThis("White") : new ZombieCopyOfThis("Black", 4)));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Encore: {cost}, exile this card from your graveyard: a token copy of it for each opponent (one, two-player), attacking that
            // opponent this turn if able; the copies gain haste and are sacrificed at the beginning of the next end step; as a sorcery.
            case "Encore" when keyword.Cost is { } cost:
            {
                var copies = new ObjectSelector(Quantifier.Those, new ObjectFilter());
                yield return new ZoneAbility(Zone.Graveyard, new ActivatedAbility([cost, new ActionCost(new Exile(new Self()))], new Sequence([
                    new CreateTokens(new TokenCopy(new Self()), new Fixed(1)),
                    new Pump(copies, Keywords: [new KeywordInstance("Haste")]),
                    new MustCombat(copies, ["Attack"], "ThisTurn"),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new Sacrifice(You, new Reference(null, "them"))),
                ])));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            }
            // Transmute: {cost}, discard this card: search your library for a card with the same mana value, reveal it, put it into your hand, as a sorcery.
            // Not cycling: "whenever you cycle a card" doesn't see it, nor does "you may pay {0} rather than pay cycling costs".
            case "Transmute" when keyword.Cost is { } cost:
                yield return new ZoneAbility(Zone.Hand, new ActivatedAbility([cost, new DiscardThis(Cycling: false)], new SearchLibrary(You, nameof(Zone.Library),
                    [new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], With: [new CharacteristicBound(["ManaValue"], new CharacteristicOf(new Self(), "ManaValue"), Comparison.Equal)], Zone: new ZoneRef(nameof(Zone.Library))), new Fixed(1))], Reveal: true,
                    Placement: new ChangeZone(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Found", Vocabulary: "Provenance")])), new ZoneRef(nameof(Zone.Hand))),
                    Ending: new Shuffle())));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Transfigure: {cost}, sacrifice this creature: search for a creature card with its mana value and put it onto the battlefield, as a sorcery.
            case "Transfigure" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost, new ActionCost(new Sacrifice(You, new Self()))], new SearchLibrary(You, nameof(Zone.Library),
                    [new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], With: [new CharacteristicBound(["ManaValue"], new CharacteristicOf(new Self(), "ManaValue"), Comparison.Equal)], Zone: new ZoneRef(nameof(Zone.Library))), new Fixed(1))],
                    Placement: new ChangeZone(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Found", Vocabulary: "Provenance")])), new ZoneRef(nameof(Zone.Battlefield))),
                    Ending: new Shuffle()));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Modular N: enters with N +1/+1 counters; when it dies, you may put its +1/+1 counters on target artifact creature.
            case "Modular" when keyword.Amount is Fixed:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(amount)))]));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]), Offer(new PutCounters(
                    new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Artifact", Vocabulary: "CardType")])),
                    new CounterSpec("+1/+1", new CountersItHad("+1/+1"))), ModularOffer));
                break;
            // "Modular—sunburst": the counters it enters with are sunburst's, one for each color of mana spent to cast it.
            case "Modular" when keyword.Cost is KeywordCost { Keyword.Keyword: "Sunburst" }:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("+1/+1", new ColorsSpentToCast()))]));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]), Offer(new PutCounters(
                    new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Artifact", Vocabulary: "CardType")])),
                    new CounterSpec("+1/+1", new CountersItHad("+1/+1"))), ModularOffer));
                break;
            // Unleash: you may have it enter with a +1/+1 counter; it can't block as long as it has one.
            case "Unleash":
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [Offer(new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))), "you may have {this} enter with a +1/+1 counter on it")]));
                yield return new StaticAbility(new CombatRestriction(new Self(), ["Block"], If: new HasCountersCondition(new Self(), new CounterSpec("+1/+1", null))));
                break;
            // Mentor: whenever it attacks, a +1/+1 counter on target attacking creature with lesser power.
            case "Mentor":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Sequence([new PutCounters(
                    new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Attacking", Vocabulary: "CombatState")],
                        With: [new CharacteristicBound(["Power"], new CharacteristicOf(new Self(), "Power"), Comparison.Less)])),
                    new CounterSpec("+1/+1", new Fixed(1))), new KeywordAction([new KeywordInstance("Mentored")])]));
                break;
            // Evolve: whenever another creature you control enters, if it has greater power or toughness than this creature, a +1/+1 counter on this creature.
            case "Evolve":
                yield return new TriggeredAbility(
                    new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(You)), Other: true), ["EntersTheBattlefield"]),
                    new Sequence([new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))), new KeywordAction([new KeywordInstance("Evolved")])]), new Evolves());
                break;
            // Extort: whenever you cast a spell, you may pay {W/B}; if you do, each opponent loses 1 life and you gain that much life.
            case "Extort":
                yield return new TriggeredAbility(
                    new SpellCastEvent(You, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Spell", nameof(ObjectKind))]))),
                    new Sequence([
                        Offer(new PayCost(new PayMana(["{w/b}"])), "you may pay {W/B}. if you do, each opponent loses 1 life and you gain that much life"),
                        new Conditional(new OutcomeCondition(You, "Did"), new Sequence([new LoseLife(new PlayerSelector(PlayerKind.EachOpponent), new Fixed(1)), new GainLife(You, new Special("ThatMuch"))])),
                    ]));
                break;
            // Saddle N: tap other untapped creatures you control with total power N or more: it becomes saddled until end of turn, as a sorcery.
            case "Saddle":
                yield return new ActivatedAbility([new TapCreaturesWithPower(amount, Saddle: true)], new BecomeSaddled());
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Station: tap another creature you control: charge counters equal to its power on this permanent, as a sorcery (its
            // toughness under "stations permanents using its toughness rather than its power").
            case "Station":
                yield return new ActivatedAbility([new ActionCost(new Tap(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(You)), Other: true)))],
                    new PutCounters(new Self(), new CounterSpec("charge", new CharacteristicOf(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Tapped", Vocabulary: "ThisWayAction")])), StationPower))));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Riot: it enters with a +1/+1 counter or with haste (kept: it matters again if control changes).
            case "Riot":
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [RiotChoice()]));
                break;
            // Afflict N: whenever it becomes blocked, defending player loses N life.
            // Firebending N: whenever it attacks, add N red mana that lasts until end of combat.
            case "Firebending" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]),
                    new Sequence([new AddMana([new ManaAmount(Enumerable.Repeat("{r}", amount).ToList())]), new ManaDoesntEmpty(new UntilPhase(new PhaseRef("EndOfCombatStep"))), Firebent]));
                break;
            // "Firebending X, where X is this creature's power": the amount counted as the trigger resolves.
            case "Firebending" when keyword.Amount is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]),
                    new Sequence([new ForEachOf(new AddMana([new ManaAmount(["{r}"])]), keyword.Amount), new ManaDoesntEmpty(new UntilPhase(new PhaseRef("EndOfCombatStep"))), Firebent]));
                break;
            case "Afflict" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["BecomesBlocked"]), new LoseLife(new PlayerSelector(PlayerKind.DefendingPlayer), new Fixed(amount)));
                break;
            // Annihilator N: whenever it attacks, defending player sacrifices N permanents.
            // ("Annihilator x, where x is the number of +1/+1 counters on it": counted as it resolves.)
            case "Annihilator" when keyword.Amount is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Sacrifice(new PlayerSelector(PlayerKind.DefendingPlayer),
                    new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term("Permanent", "CardType")]), keyword.Amount is Fixed ? new Fixed(amount) : keyword.Amount)));
                break;
            // Outlast {cost}: {cost}, {T}: a +1/+1 counter on it, as a sorcery.
            case "Outlast" when keyword.Cost is { } cost:
                yield return new ActivatedAbility([cost, new TapSelf()], new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1))));
                yield return new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed))]);
                break;
            // Decayed: it can't block; when it attacks, it's sacrificed at end of combat.
            case "Decayed":
                yield return new StaticAbility(new CombatRestriction(new Self(), ["Block"]));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Attacks"]), new Delayed(new PhaseEvent(new PhaseRef("EndOfCombat")), new Sacrifice(You, new Self())));
                break;
            // Reinforce N, {cost}: {cost}, discard this card: N +1/+1 counters on target creature. ("Reinforce X—{x}{w}{w}": x counters,
            // x chosen as the cost is paid.)
            case "Reinforce" when keyword.Cost is { } cost && keyword.Amount is Fixed or Variable { Name: "X" or "x" }:
                yield return new ZoneAbility(Zone.Hand, new ActivatedAbility([cost, new DiscardThis(Cycling: false)],
                    new PutCounters(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])), new CounterSpec("+1/+1", keyword.Amount is Variable ? new Variable("X") : new Fixed(amount)))));
                break;
            // Poisonous N: whenever it deals combat damage to a player, that player gets N poison counters (702.70a).
            case "Poisonous" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["DealsCombatDamageToAPlayer"]), new PutCounters(new Reference(null, "that player"), new CounterSpec("poison", new Fixed(amount))));
                break;
            // Frenzy N: whenever it attacks and isn't blocked, it gets +N/+0 until end of turn (702.68a).
            case "Frenzy" when keyword.Amount is Fixed:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["AttacksAndIsntBlocked"]), new Pump(new Self(), new Fixed(amount), new Fixed(0), Duration: new UntilPhase(new PhaseRef("EndOfTurn"))));
                break;
            // Absorb N: if a source would deal damage to it, prevent N of that damage (702.64a).
            case "Absorb" when keyword.Amount is Fixed:
                yield return new ReplacementAbility(new Replacement(new WouldHappen(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Source", nameof(ObjectKind))])),
                    new DealDamage(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Source", nameof(ObjectKind))])), [new DamagePortion(null, new Self())])), new PreventDamage(new Fixed(amount))));
                break;
            // Ingest: whenever it deals combat damage to a player, that player exiles the top card of their library.
            case "Ingest":
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["DealsCombatDamageToAPlayer"]), new Exile(new ObjectSelector(Quantifier.Count,
                    new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Qualifiers: [new Qualifier("Top", Vocabulary: "Position")], Zone: new ZoneRef(nameof(Zone.Library), new PlayerSelector(PlayerKind.ThatPlayer))), new Fixed(1))));
                break;
            // Blitz: cast for the blitz cost (see Game), it has haste, draws a card when it dies, and is sacrificed at the next end step.
            case "Blitz" when keyword.Cost is not null:
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                    new Delayed(new PhaseEvent(new PhaseRef("EndStep", Next: true)), new Sacrifice(You, new Self())), new WasCastWith(new Self(), "Blitz"));
                yield return new TriggeredAbility(new ObjectEvent(new Self(), ["Dies"]), new Draw(You, new Fixed(1)), new WasCastWith(new Self(), "Blitz"));
                break;
            // Graft N: enters with N +1/+1 counters; whenever another creature enters, you may move a +1/+1 counter from this onto it.
            case "Graft" when keyword.Amount is Fixed:
                yield return new ReplacementAbility(new EntersBattlefield(new Self(), With: [new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(amount)))]));
                yield return new TriggeredAbility(
                    new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")]), Other: true), ["EntersTheBattlefield"]),
                    Offer(new MoveCounters(new CounterSpec("+1/+1", new Fixed(1)), new Self(), new Reference(null, "it")), "you may move a +1/+1 counter from {this} onto that creature"),
                    new HasCountersCondition(new Self(), new CounterSpec("+1/+1", null)));
                break;
            case "Affinity" when AffinityFilter(keyword.Parameter) is { } counted:
                yield return new StaticAbility(new CostModification(new Self(), new PayMana(["{1}"]), "Less", "Cast",
                    new CountOf(new ObjectSelector(Quantifier.All, counted))));
                break;
            case var action when spell && Actions.Contains(action):
                yield return new SpellAbility(new KeywordAction([keyword]));
                break;
        }
    }

    /// <summary>Whether the engine carries out a keyword line's entry the lowering left as text.</summary>
    public static bool OtherHandled(IrNode other) => false;

    /// <summary>"Whenever you firebend": a firebending ability resolving is its controller firebending (KeywordActions, a marker emitted as KeywordActionTaken).</summary>
    static readonly KeywordAction Firebent = new([new KeywordInstance("Firebend")]);

    /// <summary>A keyword cost as a cost the engine pays: "blight 1" puts a -1/-1 counter on a creature you control, "collect evidence 3" exiles cards from your graveyard. Any other cost as it is.</summary>
    public static Cost CostOf(Cost cost) =>
        cost switch
        {
            // "Blight X": X counters, X as the spell was cast with.
            KeywordCost { Keyword: { Keyword: "Blight", Amount: Fixed or Variable { Name: "X" or "x" } } } blighted =>
                new ActionCost(new PutCounters(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(You))), new CounterSpec("-1/-1", blighted.Keyword.Amount))),
            KeywordCost { Keyword: { Keyword: "CollectEvidence", Amount: Fixed { Value: var evidence } } } => new ActionCost(new CollectEvidence(evidence, AsCost: true)),
            ActionCost { Action: ExileFromGraveyardTotaling totaling } => new ActionCost(new CollectEvidence(totaling.Total, totaling.Filter, totaling.Measure)),
            // "Ward—pay 7 life" (Sire of Seven Deaths): the cost paid, as itself, so its payer is asked "Pay 7 life" and knows
            // the life it costs (the bot paid 7 at 8 life, asked only "pay cost").
            ActionCost { Action: PayCost { Cost: PayLife inner, Player: null, PerEach: null, Plus: null, Times: null, More: null } } => inner,
            // Echo's upkeep payment: the echo cost itself.
            KeywordCost { Keyword: { Keyword: "Echo", Cost: { } echo } } => echo,
            // Waterbend {n}: paid as mana, artifacts and creatures tapped to help (ManaPayment.WaterbendIn).
            KeywordCost { Keyword: { Keyword: "Waterbend", Cost: PayMana waterbend } } => waterbend,
            // "You may waterbend {4}" as an additional cost: the keyword action's payment, as the cost it is.
            ActionCost { Action: KeywordAction { Actions: [{ Keyword: "Waterbend", Cost: PayMana bent }], Objects: null } } => bent,
            // Forage: exile three cards from your graveyard or sacrifice a Food.
            KeywordCost { Keyword.Keyword: "Forage" } => new ActionCost(new ChoiceOf([
                new Exile(new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Zone: new ZoneRef(nameof(Zone.Graveyard), You)), new Fixed(3))),
                new Sacrifice(You, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Food", "ArtifactType")], Controller: new Controlled(You)))),
            ])),
            _ => cost,
        };

    /// <summary>The keyword costs <see cref="CostOf"/> turns into costs the engine pays.</summary>
    public static bool CostHandled(KeywordCost cost) => CostOf(cost) is not KeywordCost;

    /// <summary>
    /// What "affinity for artifacts / equipment / forests / elves / outlaws / snow lands" counts, read from the keyword's
    /// parameter (the keyword's text, or only what follows "for"): permanents of that kind you control.
    /// </summary>
    static ObjectFilter AffinityFilter(string parameter)
    {
        if (parameter is null)
            return null;
        var at = parameter.IndexOf("affinity for ", StringComparison.OrdinalIgnoreCase);
        var words = new string(parameter[(at < 0 ? 0 : at + "affinity for ".Length)..].TakeWhile(x => char.IsLetter(x) || x == ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > 2)
            return null;
        // "Elves", "wolves": -ves is -f; "allies", "-ies" -y; "plains" and "equipment" are already singular.
        var word = words[^1];
        var single = word is "plains" or "Plains" ? word : word.EndsWith("ves") ? word[..^3] + "f" : word.EndsWith("ies") ? word[..^3] + "y" : word.EndsWith('s') ? word[..^1] : word;
        var value = CardDefinition.Normalize(single);
        var kind = value switch
        {
            "Artifact" or "Creature" or "Enchantment" or "Land" or "Planeswalker" => new Term(value, "CardType"),
            "Plains" or "Island" or "Swamp" or "Mountain" or "Forest" => new Term(value, "LandType"),
            "Equipment" => new Term(value, "ArtifactType"),
            // "Affinity for outlaws": each Assassin, Mercenary, Pirate, Rogue, and/or Warlock.
            "Outlaw" => new Term(value, "CreatureTypeGroup"),
            // "Affinity for tokens" (Junk Winder): whatever else they are.
            "Token" => new Term(value, "ObjectKind"),
            _ => new Term(value, "CreatureType"),
        };
        // "Affinity for snow lands": of the supertype too.
        // "Affinity for historic permanents": each artifact, legendary and Saga.
        if (words is ["historic", "permanents"])
            return new ObjectFilter(Kinds: [new Term("Permanent", "CardType")], Qualifiers: [new Qualifier("Historic", Vocabulary: "CardGroup")], Controller: new Controlled(You));
        // "Affinity for artifact creatures."
        if (words is ["artifact", "creatures"])
            return new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Artifact", Vocabulary: "CardType")], Controller: new Controlled(You));
        var supertype = words.Length == 2 ? CardDefinition.Normalize(words[0]) : null;
        if (supertype is not (null or "Snow" or "Legendary" or "Basic"))
            return null;
        return new ObjectFilter(Kinds: [kind], Qualifiers: supertype is null ? null : [new Qualifier(supertype, Vocabulary: "Supertype")], Controller: new Controlled(You));
    }

    /// <summary>What a hexproof's quality is named under in a keyword set: "HexproofFromBlack", "HexproofFromPlaneswalkers".</summary>
    /// <summary>The characteristic a station counts: power, or toughness under a "stations using its toughness" rule.</summary>
    public const string StationPower = "StationPower";

    public const string HexproofFrom = "HexproofFrom";

    /// <summary>A keyword's names in a characteristics' keyword set: the keyword, and for protection or toxic its parameter ("ProtectionFromRed", "Toxic:2").</summary>
    public static IEnumerable<string> NamesOf(KeywordInstance keyword)
    {
        var name = CardDefinition.Normalize(keyword.Keyword);
        // "Hexproof from black", "hexproof from monocolored": only from that quality ("HexproofFromBlack"), never plain
        // hexproof, which would keep every spell and ability of an opponent's off it (see Resolver.Protected).
        if (name == "Hexproof" && keyword.Parameter is { Length: > 0 } hexproofFrom)
        {
            foreach (var part in hexproofFrom.Split([" and from ", " and ", ", from ", ","], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                yield return HexproofFrom + CardDefinition.Normalize(part.Replace("from ", ""));
            yield break;
        }
        // "Snow swampwalk", "snow forestwalk": a land of the type with the supertype ("SnowSwampwalk"), not any swamp.
        if (name.EndsWith("walk", StringComparison.Ordinal) && name != "Landwalk" && keyword.Parameter is { Length: > 0 } supertype)
        {
            yield return CardDefinition.Normalize(supertype) + name;
            yield break;
        }
        yield return name;
        if (name == "Protection" && keyword.Parameter is { } from)
            foreach (var part in from.Split([" and from ", " and ", ", from ", ","], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                yield return "ProtectionFrom" + CardDefinition.Normalize(part.Replace("from ", ""));
        if (name == "Toxic" && keyword.Amount is Fixed { Value: var poison })
            yield return $"Toxic:{poison}";
        // "Legendary landwalk", "nonbasic landwalk": the kind of land in the name, as "islandwalk" has it.
        if (name == "Landwalk" && keyword.Parameter is { Length: > 0 } landKind)
            yield return CardDefinition.Normalize(landKind) + "walk";
    }

    /// <summary>Riot's choice, each option reading as what it does rather than its kind ("PutCounters", "Pump").</summary>
    public static ChoiceOf RiotChoice()
    {
        var counter = new PutCounters(new Self(), new CounterSpec("+1/+1", new Fixed(1)));
        // "If you don't, it gains haste" (702.136a): for as long as it's on the battlefield, not until end of turn.
        var haste = new Pump(new Self(), Keywords: [new KeywordInstance("Haste")]);
        Interpreter.AbilityText.AddOrUpdate(counter, "Enter with a +1/+1 counter");
        Interpreter.AbilityText.AddOrUpdate(haste, "Enter with haste");
        return new ChoiceOf([counter, haste]);
    }
}

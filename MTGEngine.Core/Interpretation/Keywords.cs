namespace MTGEngine.Core;

/// <summary>The keywords whose rules the engine carries out, so the interpret report counts a keyword line executable only when it is.</summary>
public static class Keywords
{
    public static readonly ImmutableHashSet<string> Supported =
    [
        // Combat and evasion, read by the combat rules and damage.
        "Flying", "Reach", "Trample", Game.TrampleOverPlaneswalkers, "Vigilance", "Haste", "FirstStrike", "DoubleStrike", "Deathtouch", "Lifelink", "Squirrellink", "Menace", "Defender",
        "Indestructible", "Hexproof", "Shroud", "Infect", "Fear", "Intimidate", "Shadow", "Horsemanship", "Skulk", "Banding", "Landwalk",
        // Casting.
        "Flash", "Paradigm", "Compleated", "Partner", "Kicker", "Multikicker", "Bargain", "Epic", "Exploit", "Ascend", "Storied", "Haunt", "Soulbond", "Mutate", "Emerge", "Offering", "Conspire", "Replicate", "Harmonize", "Prowl", "Freerunning", "Squad", "Ravenous", "Undaunted", "Demonstrate", "LivingMetal", "MoreThanMeetsTheEye", "WebSlinging", "Support", "Amass", "ReadAhead", "Cipher", "Teamwork", "Empower", "Ripple", "Renown", "Impending", "Venture", "Convoke", "Flashback", "Buyback", "Affinity", "Rebound", "Madness", "Suspend", "Foretell",
        "Cleave", "Evoke", "Dash", "Plot", "Entwine", "Storm", "Gravestorm", "Delve", "Improvise", "Spree", "Tiered", "Offspring", "Warp", "Awaken", "Bestow", "Overload", "Escape", "Retrace", "SplitSecond", "Casualty", "Cascade", "Dredge", "Sneak", "Surge", "Spectacle", "Mayhem", "Escalate", "Gift", "Blitz", "JumpStart", "Prototype", "Splice", "Miracle",
        // Expanded into abilities (see KeywordAbilities).
        "Equip", "Fortify", "AuraSwap", "Cycling", "Typecycling", "Unearth", "Craft", "Champion", "Hideaway", "Reconfigure", "BattleCry", "ForMirrodin", "Mobilize", "Enlist", "Afterlife", "Provoke", "Increment", "Training", "Amplify", "Recover", "Devour", "Tribute", "LevelUp", "Crew", "Prowess", "Exalted", "Flanking", "Bushido", "Bloodthirst", "Ward", "Echo", "CumulativeUpkeep", "Vanishing", "Fading", "Soulshift", "Fabricate", "Backup", "StartYourEngines", "Renown", "Sunburst", "Learn", "Ninjutsu",
        "Scavenge", "Embalm", "Eternalize", "Encore", "Transmute", "Transfigure", "Modular", "Unleash", "Mentor", "Evolve", "Extort", "Clash", "Rampage",
        "Saddle", "Station", "Riot", "Afflict", "Annihilator", "Outlast", "Decayed", "Reinforce", "Ingest", "Poisonous", "Frenzy", "Absorb", "Graft", "Incubate", "Earthbend",
        "Scry", "Surveil", "Investigate", "Proliferate", "Fateseal", "Populate", "Bolster", "Explore", "Adapt",
        // Read where they apply.
        "Protection", "Devoid", "Changeling", "Wither", "Toxic", "Persist", "Undying", "TotemArmor", "Phasing",
        "Swampwalk", "Islandwalk", "Forestwalk", "Mountainwalk", "Plainswalk", "Desertwalk",
        // Cast face down, turned face up for their cost.
        "Morph", "Megamorph", "Disguise",
        // Two-faced cards.
        "Daybound", "Nightbound", "Disturb",
        // Split cards: both halves at once, or the second half from the graveyard.
        "Fuse", "Aftermath",
        // Expanded into an attack trigger (KeywordAbilities).
        "Firebending",
        // Expanded into an enters trigger that makes a token and attaches (KeywordAbilities).
        "JobSelect", "LivingWeapon",
        // Nothing to do with two players: myriad copies the attacker toward each other opponent, and there is none; assist lets
        // another player help pay for the spell, and the only other player is the opponent.
        "Myriad", "Assist",
        // Expanded into attack triggers (KeywordAbilities), read for two players.
        "Melee", "Dethrone",
    ];

    /// <summary>
    /// Whether <paramref name="protectedObj"/> has protection from <paramref name="source"/>: from a color, all colors,
    /// multicolored, everything, or a card type or creature type ("from artifacts", "from goblins").
    /// </summary>
    public static bool ProtectedFrom(GameState state, GameObject protectedObj, Characteristics traits, GameObject source, bool asDamage = false)
    {
        if (source is null || !traits.HasKeyword("Protection"))
            return false;
        // The source as it is, continuous effects and all: "protection from black" stops a creature a static ability made black.
        // (As a source of damage, as a rule may make it colorless: Characteristics.AsDamageSource.)
        var theirs = asDamage ? Characteristics.AsDamageSource(state, source) : Characteristics.Of(state, source);
        foreach (var keyword in traits.Keywords.Where(x => x.StartsWith(ProtectionFrom, StringComparison.Ordinal)))
            if (QualityCovers(state, keyword[ProtectionFrom.Length..], source, theirs, protectedObj.Controller, protectedObj, traits))
                return true;
        return false;
    }

    /// <summary>What a protection's quality is named under in a keyword set: "ProtectionFromRed", "ProtectionFromArtifacts".</summary>
    public const string ProtectionFrom = "ProtectionFrom";

    const string PermanentsWith = "PermanentsWith", CountersOnThem = "CountersOnThem";

    /// <summary>A quality that names one subtype exactly, as a choice made in play gives it ("ProtectionFromType:Elf").</summary>
    public const string OfType = "Type:";

    /// <summary>
    /// Whether <paramref name="source"/> has the quality a protection names. <paramref name="controller"/> is who has the
    /// protection or controls what has it ("from each of your opponents"); <paramref name="holder"/> is the object whose
    /// choices "the chosen color" and "the chosen card name" read, and <paramref name="holderTraits"/> what "its colors" are.
    /// </summary>
    public static bool QualityCovers(GameState state, string quality, GameObject source, Characteristics theirs, PlayerId controller, GameObject holder, Characteristics holderTraits) =>
        quality switch
        {
            "Everything" => true,
            "AllColors" or "EachColor" => theirs.Colors.Count > 0,
            "Multicolored" => theirs.Colors.Count > 1,
            "Monocolored" => theirs.Colors.Count == 1,
            "Colorless" => theirs.Colors.Count == 0,
            "TheChosenColor" => Colors.OfName(holder?.Chosen("Color")) is { } chosen && theirs.Colors.Contains(chosen),
            // "Protection from the chosen card type" (Serra's Emissary).
            "TheChosenCardType" => holder?.Chosen("CardType") is { } cardType && theirs.Types.Contains(cardType),
            "TheChosenCardName" => Filters.HasName(source, holder?.Chosen("CardName")),
            // "From each of your opponents": whatever they control.
            "EachOfYourOpponents" => source.Controller != controller,
            // "Protection from the chosen player" (True-Name Nemesis): whatever they control, and their spells.
            "TheChosenPlayer" => int.TryParse(holder?.Chosen("Player"), out var guarded) && source.Controller == new PlayerId(guarded),
            "RingBearers" or "RingBearer" => source.Zone == Zone.Battlefield && Game.RingLevel(state, source) > 0,
            "EachManaValueAmongArtifactsYouControl" => state.Battlefield.Any(x => x.Controller == controller && x.ManaValue == source.ManaValue && Characteristics.Of(state, x).Types.Contains("Artifact")),
            "CreaturesYourOpponentsControl" => theirs.IsCreature && source.Controller != controller,
            // "Each creature has protection from its colors."
            "EachOfItsColors" or "ItsColors" => holderTraits is not null && holderTraits.Colors.Any(theirs.Colors.Contains),
            "EachColorAmongPermanentsYouControl" => state.Battlefield.Where(x => x.Controller == controller).SelectMany(x => Characteristics.Of(state, x).Colors).Any(theirs.Colors.Contains),
            // "From spells that are one or more colors": a colored spell (on the stack, or being cast), not a colored permanent.
            "SpellsThatAreOneOrMoreColors" => source.Zone != Zone.Battlefield && theirs.Colors.Count > 0,
            // "From spells and from permanents that were cast this turn" (Emrakul, the World Anew).
            "Spells" => source.Zone != Zone.Battlefield,
            "PermanentsThatWereCastThisTurn" => source.Zone == Zone.Battlefield && state.ThisTurnEventList.OfType<ZoneMoved>().LastOrDefault(x => x.Object == source.Id) is { From: Zone.Stack, To: Zone.Battlefield },
            "InstantSpells" => theirs.Types.Contains("Instant"),
            // "Protection from each of the exiled card's card types" (imprint): the card types of what was exiled with the holder.
            "TheCardTypesOfTheExiledCard" => holder is not null && ExileLinks.Of(state, holder.Id).Select(x => state.Object(x.Card))
                .Where(x => x is { Zone: Zone.Exile }).SelectMany(x => x.Card.Types).Any(theirs.Types.Contains),
            "SorcerySpells" => theirs.Types.Contains("Sorcery"),
            _ when quality.StartsWith(OfType, StringComparison.Ordinal) => theirs.IsOfNamedType(quality[OfType.Length..]),
            _ when Colors.OfName(quality) is { } color => theirs.Colors.Contains(color),
            // "From permanents with corruption counters on them" (Geyadrone Dihada).
            _ when quality.StartsWith(PermanentsWith, StringComparison.Ordinal) && quality.EndsWith(CountersOnThem, StringComparison.Ordinal) =>
                source.Zone == Zone.Battlefield && quality[PermanentsWith.Length..^CountersOnThem.Length] is var kindOf
                && source.CounterMap.Any(x => x.Value > 0 && x.Key.Equals(kindOf, StringComparison.OrdinalIgnoreCase)),
            // "Protection from each mana value other than the chosen number" (Haktos the Unscarred).
            "EachManaValueOtherThanTheChosenNumber" => int.TryParse(holder?.Chosen("Number"), out var spared) && source.ManaValue != spared,
            // "From each mana value of the chosen quality": odd or even, as chosen for the permanent that has it.
            "EachManaValueOfTheChosenQuality" => holder?.Chosen("OddOrEven") is { } parity && (source.ManaValue % 2 == 0) == (parity == "Even"),
            // "From mana value 3 or greater."
            _ when quality.StartsWith("ManaValue", StringComparison.Ordinal) && quality.EndsWith("OrGreater", StringComparison.Ordinal) && int.TryParse(quality["ManaValue".Length..^"OrGreater".Length], out var least) => source.ManaValue >= least,
            _ when quality.StartsWith("ManaValue", StringComparison.Ordinal) && quality.EndsWith("OrLess", StringComparison.Ordinal) && int.TryParse(quality["ManaValue".Length..^"OrLess".Length], out var most) => source.ManaValue <= most,
            // "From non-Human creatures", "from non-Spirit creatures".
            _ when quality.StartsWith("Non", StringComparison.Ordinal) && quality.EndsWith("Creatures", StringComparison.Ordinal) && quality.Length > 12 =>
                theirs.IsCreature && quality[3..^9] is var excluded && !Kin(theirs, excluded) && !theirs.Types.Contains(excluded) && theirs.Supertypes?.Contains(excluded) != true,
            // "From legendary creatures", "from God creatures".
            _ when quality.EndsWith("Creatures", StringComparison.Ordinal) && quality.Length > 9 =>
                theirs.IsCreature && quality[..^9] is var sort && (Kin(theirs, sort) || theirs.Supertypes?.Contains(sort) == true || theirs.Types.Contains(sort)),
            // "From zombies" is a zombie's, "from faeries" a faerie's, "from mercenaries" a mercenary's: either reading of "-ies"; "from snow" is a supertype.
            _ => Singular(quality) is var kind && (theirs.Types.Contains(kind) || Kin(theirs, kind))
                || quality.EndsWith("ies") && Kin(theirs, quality[..^1])
                || theirs.Supertypes?.Contains(quality) == true,
        };

    /// <summary>The words a quality may be that name no creature type: what is every creature type (changeling) is none of these for it.</summary>
    static readonly ImmutableHashSet<string> _noCreatureType =
        ["Artifact", "Creature", "Enchantment", "Instant", "Land", "Planeswalker", "Sorcery", "Battle", "Kindred", "Snow", "Legendary", "Basic", "World", "Token"];

    /// <summary>Whether it is of the subtype a quality names, a changeling of every creature type.</summary>
    static bool Kin(Characteristics theirs, string type) =>
        theirs.Subtypes.Contains(type) || !_noCreatureType.Contains(type) && type.Skip(1).All(char.IsLower) && theirs.IsOfNamedType(type);

    /// <summary>
    /// A protection keyword's names as an effect gives them, the choices it leaves made now: "the color of your choice",
    /// "the color of its controller's choice", "artifacts or the color of your choice" are chosen by <paramref name="chooser"/>;
    /// "the chosen color" is the color chosen for the effect's source. Other keywords' names are as written.
    /// </summary>
    /// <summary>"Landwalk of the chosen type": the keyword's name until the type its source chose is read in.</summary>
    public const string ChosenTypeLandwalk = "ChosenTypewalk";

    /// <summary>"Landwalk of each of the land types of the sacrificed land" (a "Landwalk" keyword with that parameter), until the types are read in.</summary>
    public const string SacrificedLandTypesLandwalk = "LandTypesOfTheSacrificedLandwalk";

    public static IEnumerable<string> NamesChosenNow(KeywordInstance keyword, EffectContext ctx, PlayerId chooser)
    {
        foreach (var named in KeywordAbilities.NamesOf(keyword))
        {
            // "This creature gains landwalk of the chosen type until end of turn": the type the source chose, now. "Snow
            // landwalk of the chosen type": a land of that type with the supertype ("SnowSwampwalk").
            if (named.EndsWith(ChosenTypeLandwalk, StringComparison.Ordinal))
            {
                if (ctx.Source is { } source && ctx.State.Object(source)?.Chosen("LandType") is { } landType)
                    yield return named[..^ChosenTypeLandwalk.Length] + landType + "walk";
                continue;
            }
            // "Gains landwalk of each of the land types of the sacrificed land": each land type it had as it was sacrificed
            // to pay for the ability.
            if (named == SacrificedLandTypesLandwalk)
            {
                var state = ctx.State;
                foreach (var paid in ctx.Bindings?.GetValueOrDefault("#cost") ?? [])
                    if (paid.IsObject && (state.LastKnownOf(paid.Object.Value) ?? state.Object(paid.Object.Value)) is { } sacrificed)
                        foreach (var landType in Characteristics.Of(state, sacrificed with { Zone = Zone.Battlefield }).Subtypes.Where(Characteristics.IsLandType))
                            yield return landType + "walk";
                continue;
            }
            // "Choose a color. … gains hexproof from that color", "becomes the color of your choice and gains hexproof from
            // that color": the color chosen for the effect's source.
            if (named == KeywordAbilities.HexproofFrom + "ThatColor")
            {
                if (ctx.Source is { } chooserOf && Colors.OfName(ctx.State.Object(chooserOf)?.Chosen("Color")) is { } thatColor)
                    yield return KeywordAbilities.HexproofFrom + thatColor;
                continue;
            }
            if (!named.StartsWith(ProtectionFrom, StringComparison.Ordinal))
            {
                yield return named;
                continue;
            }
            var quality = named[ProtectionFrom.Length..];
            // "Gain protection from each of that permanent's colors" (the one chosen), "becomes a 4/4 Giant creature with
            // protection from each of that spell's colors" (the one that set the trigger off): its colors now, each by name.
            if (quality is "EachOfThatPermanentSColors" or "EachOfThatSpellSColors")
            {
                var those = ctx.Chosen ?? (ctx.TriggerSubject is { IsObject: true } subject ? [subject] : ctx.Last) ?? [];
                foreach (var that in those.Where(x => x.IsObject).Select(x => ctx.State.Object(x.Object.Value) ?? ctx.State.LastKnownOf(x.Object.Value)).Where(x => x is not null))
                    foreach (var color in Characteristics.Of(ctx.State, that).Colors)
                        yield return ProtectionFrom + color;
                continue;
            }
            // "Protection from each of that creature's colors": the creature the step before was done to (exiled), as it last was.
            if (quality is "EachOfThatCreatureSColors")
            {
                foreach (var that in (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => ctx.State.LastKnownOf(x.Object.Value) ?? ctx.State.Object(x.Object.Value)).Where(x => x is not null))
                    foreach (var color in Characteristics.Of(ctx.State, that).Colors)
                        yield return ProtectionFrom + color;
                continue;
            }
            string other = null;
            if (quality.EndsWith("OrFromTheColorOfYourChoice", StringComparison.Ordinal))
                (other, quality) = (quality[..^"OrFromTheColorOfYourChoice".Length], "TheColorOfYourChoice");
            else if (quality.EndsWith("OrTheColorOfYourChoice", StringComparison.Ordinal))
                (other, quality) = (quality[..^"OrTheColorOfYourChoice".Length], "TheColorOfYourChoice");
            switch (quality)
            {
                case "TheColorOfYourChoice" or "TheColorOfItsControllerSChoice" or "AColorOfYourChoice" when ctx.Game is { } game:
                {
                    var options = ColorsToGuardAgainst(ctx.State, chooser);
                    if (other is not null)
                        options = options.Add(other);
                    var pick = game.Decide(new ChooseOne(chooser, "Choose what to have protection from", options)).Index;
                    yield return ProtectionFrom + options[Math.Clamp(pick, 0, options.Count - 1)];
                    break;
                }
                // "Protection from the card type of your choice" (Pippin, Guard of the Citadel): the likeliest wanted first.
                case "TheCardTypeOfYourChoice" when ctx.Game is { } asked:
                {
                    var seen = ctx.State.All.Where(x => x.Controller != chooser && x.Zone is Zone.Battlefield or Zone.Stack).SelectMany(x => Characteristics.Of(ctx.State, x).Types).ToList();
                    var types = new[] { "Creature", "Instant", "Sorcery", "Artifact", "Enchantment", "Planeswalker", "Battle", "Kindred", "Land" }.OrderByDescending(x => x == "Land" ? 0 : seen.Count(s => s == x)).ToImmutableList();
                    var pick = asked.Decide(new ChooseOne(chooser, "Choose a card type to have protection from", types)).Index;
                    yield return ProtectionFrom + types[Math.Clamp(pick, 0, types.Count - 1)];
                    break;
                }
                // The color chosen for the effect's source, which may have been sacrificed to pay for it.
                case "TheChosenColor" when ctx.Source is { } source && Colors.OfName(ctx.State.Object(source)?.Chosen("Color") ?? ctx.State.LastKnownOf(source)?.Chosen("Color")) is { } chosen:
                    yield return ProtectionFrom + chosen;
                    break;
                default:
                    yield return named;
                    break;
            }
        }
    }

    /// <summary>The colors, the likeliest wanted first: those of opposing spells on the stack, then of opposing permanents, by how many.</summary>
    static ImmutableList<string> ColorsToGuardAgainst(GameState state, PlayerId chooser)
    {
        int Weight(Color color) =>
            state.All.Where(x => x.Controller != chooser && x.Zone is Zone.Stack or Zone.Battlefield && Characteristics.Of(state, x, withStatics: false).Colors.Contains(color))
                .Sum(x => x.Zone == Zone.Stack ? 100 : 1);
        return Colors.All.OrderByDescending(Weight).Select(x => x.ToString()).ToImmutableList();
    }

    static string Singular(string plural) =>
        plural.EndsWith("ies") ? plural[..^3] + "y" : plural.EndsWith("ves") ? plural[..^3] + "f" : plural.EndsWith('s') ? plural[..^1] : plural;

    /// <summary>The land type a landwalk keyword names ("Swampwalk" → "Swamp"); null for none.</summary>
    public static string Landwalk(string keyword) =>
        keyword.EndsWith("walk", StringComparison.Ordinal) && keyword.Length > 4 && keyword != "Landwalk" ? keyword[..^4] : null;

    /// <summary>Whether the engine carries out <paramref name="keyword"/> (in any spelling the IR uses).</summary>
    public static bool Handles(string keyword) => Supported.Contains(CardDefinition.Normalize(keyword));
}

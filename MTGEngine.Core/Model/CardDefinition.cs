namespace MTGEngine.Core;

/// <summary>
/// What a card is, independent of any game: its name, cost, type line, printed power/toughness/loyalty, and its
/// abilities as rules IR. Tokens and copies get definitions of their own. Built from <see cref="CardRules"/>
/// (the lowering's output) by <see cref="From"/>.
/// </summary>
public sealed record CardDefinition(
    string Name,
    ManaCost ManaCost,
    ImmutableHashSet<string> Supertypes,
    ImmutableHashSet<string> Types,
    ImmutableHashSet<string> Subtypes,
    int? Power,
    int? Toughness,
    int? Loyalty,
    ImmutableList<Ability> Abilities,
    ImmutableHashSet<string> Keywords,
    ImmutableHashSet<Color> Colors,
    bool IsToken = false,
    string PrintedPower = null,
    string PrintedToughness = null,
    CardDefinition Back = null,
    CardLayout Layout = CardLayout.Single,
    CardDefinition Cleaved = null,
    // No mana cost at all (a land, Ancestral Vision), unlike a cost of {0}: a cost "equal to its mana cost" is then unpayable (rule 118.6).
    bool NoManaCost = false,
    int? Defense = null)
{
    // (Not at a space: "Time Lord" is one type.)
    static readonly char[] _separators = [','];

    public static CardDefinition From(CardRules rules)
    {
        var info = rules.Info ?? new CardInfo();
        var cost = ManaCost.Parse(info.ManaCost);
        var spell = rules.Types?.Contains("Instant") == true || rules.Types?.Contains("Sorcery") == true;
        if (spell)
            rules = LineBindings.Apart(rules);
        var unseen = ExilesUnseen(rules.Lines);
        // On an instant or sorcery, "if that creature would die this turn, exile it instead" is set up as the spell resolves.
        var abilities = InsteadRewrite.Rewrite(Modal.Rewrite(ChosenModes(LastingUntaps(rules.Lines.Select(ReplacementRiders.Fold).Select(PreventionRiders.Fold).Select(FoldIntoMode).Select(x => NoteModeTexts(x, rules.Name, unseen)).SelectMany(line => SaidTogether(FoldManaRestrictions(InItsZone(line, FromTheGraveyard(line, FoldSpecialEffectLines(SameForKeywords(DelayedThisTurn(line, OutcomeAfterTrigger(WithoutCastingReminders(line)))))))))).Select(Unwrap))
            .Select(TargetForEachPlayer)
            .Select(TargetForEachOf)
            .Select(x => spell ? x : FoldDelayedTrigger(x))
            // (But for Nexus of Fate's own "if it would be put into a graveyard from anywhere", which holds wherever the card is.)
            .Select(x => spell && x is ReplacementAbility { Effect: Replacement replacement } && !Game.OwnWayOutOfGraveyards(replacement) ? new SpellAbility(replacement) : x)
            // "Permanents enter tapped this turn" on an instant or sorcery is set up as the spell resolves too.
            .Select(x => spell && x is ReplacementAbility { Effect: EntersBattlefield { Duration: not null, Objects: ObjectSelector or Union } thisTurn } ? new SpellAbility(thisTurn) : x)
            .Select(x => spell ? SpellKeywordAction(x) : x)
            // "You may cast this spell as though it had flash if a creature is attacking and a creature is blocking" (Fated Clash,
            // Scarring Memories): on an instant or sorcery too, the card's own permission under its condition (Game.AsThoughFlash).
            .Select(x => spell && x is SpellAbility { Effect: Conditional { If: { } holds, Then: Optional { Effect: CastAsThoughFlash { Spells: null or Self, Extra: null, ExtraCost: null } flash }, Else: null } }
                ? new StaticAbility(flash, holds) : x)
            // "Whenever a creature attacks this turn, it gains lifelink until end of turn" as a spell's first sentence (Ondu Rising):
            // a trigger the spell sets up for the turn as it resolves, with no spell ability before it to carry it (it never triggered).
            .Select(x => spell && x is TriggeredAbility { If: null, Trigger: ObjectEvent { Only: "ThisTurn" or "ThisCombat", Subject: not Reference, Other: not Reference } whenThisTurn } lasting
                ? new SpellAbility(new Lasting(new Delayed(whenThisTurn, lasting.Effect), As(whenThisTurn))) : x)
            // "Whenever you cast a creature spell this turn, draw a card" (Glimpse of Nature): the same, for a cast.
            .Select(x => spell && x is TriggeredAbility { If: null, Trigger: EffectEvent { Effect: PlayCard { Duration: ThisTurn, Card: not Reference } play } castThisTurn } castLasting
                ? new SpellAbility(new Lasting(new Delayed(castThisTurn with { Effect = play with { Duration = null } }, castLasting.Effect), new ThisTurn())) : x)
            // On an instant or sorcery, "at the beginning of your next end step, you lose the game" is a delayed trigger the spell sets up.
            // (Not "at the beginning of each player's upkeep, if this card is suspended, …", nor "… if this card is exiled with a scream
            // counter on it, …": the card's own, from exile.)
            .Select(x => spell && x is TriggeredAbility { Trigger: PhaseEvent, If: null } later && !Triggers.WorksWhileSuspended(later) && !Triggers.WorksFromExile(later) ? new SpellAbility(new Delayed(later.Trigger, later.Effect) { TargetsThen = true }) : x)
            .SelectMany(x => spell ? new[] { x } : AsStatics(x))))).ToImmutableList();
        abilities = LimitPlaces.Set(Levels.Rewrite(KeywordAbilities.Expand(abilities, spell), stationCreature: info.Power is not null)).ToImmutableList();
        abilities = AcrossSentences(abilities.Select(TokenCopyPronouns).ToImmutableList());
        if (rules.Lines.Any(x => x.Abilities.OfType<EnchantAbility>().Any()))
            abilities = abilities.Select(OthersThanTheEnchanted.Read).ToImmutableList();
        abilities = abilities.Select(Reflexives.Whole).ToImmutableList();
        NoteAbilityTexts(rules.Lines, abilities, rules.Name);
        NoteTriggerTexts(rules.Lines, abilities, rules.Name);
        Reflexives.NoteTexts(rules.Lines, abilities, text => Cased(rules.Name?.Split(" // ")[0], text));
        TriggerNames.NameTheRest(rules.Lines, abilities, rules.Name);
        NoteEmblemTexts(rules.Lines, rules.Name);
        // A card's keywords are its keyword lines'. The database's keyword list also names ability words, keyword
        // actions, and a double-faced card's back face (Delver of Secrets would fly), so it isn't read.
        var keywords = abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).SelectMany(KeywordAbilities.NamesOf).ToImmutableHashSet();
        // (Doctor's companion alone is taken from there: a rule about choosing commanders, whose line has no ability, though "a creature
        // spell with doctor's companion" asks for it.)
        if (info.Keywords?.Any(x => Normalize(x) == Normalize("Doctor's companion")) == true)
            keywords = keywords.Add(Normalize("Doctor's companion"));
        // (Partner likewise, "partner with" included: "+1/+1 if it has … partner", Akroma, Vision of Ixidor.)
        if (info.Keywords?.Any(x => Normalize(x) is "Partner" or "PartnerWith") == true)
            keywords = keywords.Add("Partner");
        // "Spend only black mana on X": the X of the card's cost is paid in that color.
        if (cost.X > 0 && abilities.OfType<XManaOnly>().FirstOrDefault() is { } only && Enum.TryParse<Color>(only.Color, out var paidIn))
            cost = cost with { XColor = paidIn };
        // "Spend only black and/or red mana on x": any of those colors.
        else if (cost.X > 0 && abilities.OfType<XManaOnly>().FirstOrDefault() is { Color: { } several } && several.Split('/') is { Length: > 1 } names
            && names.Select(n => Enum.TryParse<Color>(n, out var c) ? c : (Color?)null).ToList() is var parsed && parsed.All(c => c is not null))
            cost = cost with { XColors = [.. parsed.Select(c => c.Value)] };
        // "You may cast this spell as though it had flash" on a permanent card: it has flash for casting purposes.
        if (abilities.Any(a => a is StaticAbility { Effect: CastAsThoughFlash { Spells: Self, Extra: null }, While: null }))
            keywords = keywords.Add("Flash");
        var colors = keywords.Contains("Devoid") ? ImmutableHashSet<Color>.Empty
            : info.Colors is { } named ? named.Split(',').Select(MTGEngine.Core.Colors.OfSymbol).Where(x => x is not null).Select(x => x.Value).ToImmutableHashSet()
            : cost.Colored.Keys.Concat(cost.Hybrid.SelectMany(x => x)).Concat(cost.TwoOrColors).Concat(cost.Phyrexians.SelectMany(x => x)).ToImmutableHashSet();
        // A transforming card's back face has no mana cost of its own: its mana value is the front's. Any other
        // layout's back face (a split card's other half, a modal card's, an adventure) is cast for its own cost.
        var layout = LayoutOf(rules);
        var back = rules.Back is null ? null : From(rules.Back);
        if (back is not null && layout == CardLayout.Transform && rules.Back.Info?.ManaCost is null)
            back = back with { ManaCost = cost };

        // "Summon Knights", "Summon Dragon": an old type line, a creature of that type.
        var (types, subtypes) = (Split(rules.Types), Split(info.Subtypes));
        if (types.Contains("Summon"))
            (types, subtypes) = (["Creature"], subtypes.Union(types.Remove("Summon").Select(x => x == "Knights" ? "Knight" : x)));

        // "This land is every nonbasic land type", "is also a cleric, rogue, warrior, and wizard": what it says of its own types is so in every zone (604.3).
        foreach (var said in abilities.OfType<StaticAbility>().Where(x => x.While is null))
            subtypes = said.Effect switch
            {
                Animate { Objects: Self, Subtypes: { Count: > 0 } own, Types: null or { Count: 0 }, Power: null, Toughness: null, BaseStats: null, InAddition: true, Duration: null } => subtypes.Union(own),
                BecomesAspect { Objects: Self, InAddition: true, Negated: false, Duration: null, Aspects: { Count: > 0 } aspects } when aspects.All(x => x.Vocabulary == "CreatureType") => subtypes.Union(aspects.Select(x => x.Value)),
                _ => subtypes,
            };

        return new CardDefinition(
            rules.Name,
            cost,
            Split(info.Supertypes),
            types,
            subtypes,
            Stat(info.Power),
            Stat(info.Toughness),
            Stat(info.Loyalty),
            abilities,
            keywords,
            colors,
            PrintedPower: info.Power,
            PrintedToughness: info.Toughness,
            Back: back,
            Layout: layout,
            // Cleave: the card as it reads without its bracketed words, which is what resolves when it's cast for its cleave cost.
            Cleaved: rules.Cleaved is null ? null : From(rules.Cleaved),
            NoManaCost: string.IsNullOrWhiteSpace(info.ManaCost),
            // A battle's printed defense: the defense counters it enters with (310.4b).
            Defense: Stat(info.Defense))
        {
            States = StatesOf(rules),
            AttacksThatPlayer = rules.Lines.Any(x => x.Text is { } text && System.Text.RegularExpressions.Regex.IsMatch(text, @"\battacking that (player|opponent)\b(?! or )", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
        };
    }

    /// <summary>
    /// How a two-faced card's faces relate, from what the lowering knows of them. Transforming (and flipping, daybound,
    /// disturb) when the back face has no cost of its own and the text turns the card over or it isn't a land; otherwise
    /// by the back face's subtype (adventure, omen, room), a split card when both halves are instants or sorceries,
    /// a permanent whose spell half is cast only as a copy while it's prepared, and modal for the rest.
    /// </summary>
    public static CardLayout LayoutOf(CardRules rules)
    {
        if (rules.Back is not { } back)
            return CardLayout.Single;
        // Meld: the back face is the melded permanent the card makes with its partner (Game.MeldPair); it never transforms.
        if (rules.Info?.Keywords?.Any(x => Normalize(x) == "Meld") == true)
            return CardLayout.Meld;
        var backTypes = Split(back.Types);
        var backCost = back.Info?.ManaCost;
        // (King T'Challa says "transform" too, but his back face has a cost of its own: it can be cast, as any modal card's.)
        if (backCost is null && (Transforms(rules) || !backTypes.Contains("Land")))
            return CardLayout.Transform;
        var backSubtypes = Split(back.Info?.Subtypes);
        if (backSubtypes.Contains("Adventure"))
            return CardLayout.Adventure;
        if (backSubtypes.Contains("Omen"))
            return CardLayout.Omen;
        if (backSubtypes.Contains("Room"))
            return CardLayout.Room;
        var frontTypes = Split(rules.Types);
        bool Spell(ImmutableHashSet<string> types) => types.Contains("Instant") || types.Contains("Sorcery");
        if (Spell(frontTypes) && Spell(backTypes))
            return CardLayout.Split;
        // "This creature enters prepared": its spell half is cast only as a copy; any other permanent with a spell on its back is modal.
        if (!Spell(frontTypes) && Spell(backTypes) && (rules.Info?.Keywords?.Any(x => Normalize(x) == "Prepared") == true
            || rules.Lines.SelectMany(x => x.Abilities).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(node => node is Term { Value: "Prepared", Vocabulary: "PermanentDesignation" })))
            return CardLayout.Prepared;
        return CardLayout.Modal;
    }

    /// <summary>Whether the card's text turns it to another face: transforming, flipping, daybound, disturb, more than meets the eye.</summary>
    public static bool Transforms(CardRules card) =>
        card.Info?.Keywords?.Any(x => Normalize(x) is "Transform" or "Daybound" or "Nightbound" or "Disturb" or "MoreThanMeetsTheEye") == true
        || card.Lines.SelectMany(x => x.Abilities).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(node => node switch
        {
            // "Transform {this}", "transform it"; not "transform all humans", which a one-faced card can say.
            Transform { Objects: Self or Reference } => true,
            KeywordInstance keyword => Normalize(keyword.Keyword) is "Daybound" or "Disturb" or "Flip" or "MoreThanMeetsTheEye",
            _ => false,
        });

    /// <summary>A token's definition from the lowering's description of it.</summary>

    /// <summary>A token name in title case: each word capitalised but the small ones inside it ("Voja, Friend to Elves").</summary>
    static string TokenName(string name) =>
        string.Join(" ", name.Split(' ').Select((w, i) => w.Length == 0 || i > 0 && w is "to" or "of" or "the" or "and" or "a" or "an" or "in" or "on" ? w : char.ToUpperInvariant(w[0]) + w[1..]));
    public static CardDefinition FromToken(TokenSpec spec)
    {
        var types = (spec.Types ?? []).Select(Normalize).ToImmutableHashSet();
        var subtypes = (spec.Subtypes ?? []).ToImmutableHashSet();
        var colors = (spec.Colors ?? []).Select(MTGEngine.Core.Colors.OfName).Where(x => x is not null).Select(x => x.Value).ToImmutableHashSet();
        if (colors.Count == 0 && spec.Predefined is not null)
            colors = PredefinedTokens.ColorsOf(spec.Predefined);
        // A named token's name as printed ("marit lage" in the lowered text is Marit Lage).
        var name = (spec.Name?.Trim() is { Length: > 0 } named ? TokenName(named) : null) ?? (spec.Predefined is not null ? PredefinedTokens.NameOf(spec.Predefined) : string.Join(" ", subtypes.Count > 0 ? spec.Subtypes : (spec.Types ?? []).Select(Normalize)));
        // A token "with 'this token's power and toughness are each equal to the number of creatures you control'" (Voice of
        // Resurgence): the quoted ability, given to the token itself, is its own, as printed (granted, its stats didn't count
        // and the Elemental died a 0/0).
        // (Or read as a spell's effect: Hunt for Specimens' Pest, "with \"when this token dies, you gain 1 life\"", and 22 more.)
        // (And "with toxic 1 and \"this token can't block\"", Stinging Hivemaster's Mite: a keyword and a quoted ability read as
        // one static, the keyword given and the ability granted to nothing in particular; the Mite blocked.)
        List<KeywordInstance> keywords = [.. spec.Keywords ?? []];
        // "A tapped vibranium token": an artifact with indestructible and a powerstone's mana ability.
        var vibranium = spec.Predefined == "Vibranium" && keywords.Count == 0 && (spec.Abilities ?? []).Count == 0;
        if (vibranium)
            keywords.Add(new KeywordInstance("Indestructible"));
        IEnumerable<Ability> Own(Ability x) => x switch
        {
            StaticAbility { Effect: GrantAbility { Objects: null or Self, Ability: { } own, Limits: null, Alongside: null or { Count: 0 } }, While: null } => [own],
            // (A quoted "this token can't block" read as a spell's is the token's static rule, not a spell ability: Satyr's Cunning,
            // Rat Out, Song of Totentanz, Exotic Pets, Back on Track, Urza's Command's Construct.)
            SpellAbility { Effect: GrantAbility { Objects: null or Self, Ability: { } granted, Limits: null, Alongside: null or { Count: 0 } } } => [granted is SpellAbility { Effect: var rule } ? new StaticAbility(rule) : granted],
            // (And "with toxic 1 and \"this token can't block\"" read as a spell's: Charge of the Mites, White Sun's Twilight.)
            _ when (x is StaticAbility { Effect: Sequence { Steps: var held }, While: null } ? held : x is SpellAbility { Effect: Sequence { Steps: var read } } ? read : null) is { } steps
                && steps.Count > 0 && steps.All(step => step
                is Pump { Objects: null or Self, Power: null, Toughness: null, Keywords: { Count: > 0 }, Duration: null, Remove: false }
                or GrantAbility { Objects: null or Self, Ability: not null, Limits: null, Alongside: null or { Count: 0 } })
                => steps.SelectMany(step =>
                {
                    if (step is Pump pump)
                    {
                        keywords.AddRange(pump.Keywords);
                        return Array.Empty<Ability>();
                    }
                    return [((GrantAbility)step).Ability is SpellAbility { Effect: var rule } ? new StaticAbility(rule) : ((GrantAbility)step).Ability];
                }).ToList(),
            // (And what a card states in a line of its own: "prevent all damage that would be dealt to this token", The Girl in the Fireplace.)
            EffectLine stated => AsStatics(stated),
            // ("Landfall — whenever a land you control enters, put a +1/+1 counter on Zabu", Ka-Zar of the Savage Land.)
            LabeledAbility or FlavorAbility => Own(Unwrap(x)),
            _ => [x],
        };
        var abilities = (spec.Abilities ?? []).SelectMany(Own).ToImmutableList();
        if (keywords.Count > 0)
            abilities = abilities.Add(new KeywordLine(keywords));
        abilities = KeywordAbilities.Expand(abilities, false).ToImmutableList();
        if (spec.Predefined is { } predefined && PredefinedAbilities(predefined) is { } given && abilities.Count == 0)
            abilities = given;
        else if (vibranium)
            abilities = abilities.AddRange(PredefinedAbilities("Vibranium"));

        return new CardDefinition(
            name,
            // "Create a lord of the pit token. (it's a {4}{b}{b}{b} 7/7 demon creature …)": most tokens have none.
            spec.ManaCost is null ? ManaCost.Free : ManaCost.Parse(spec.ManaCost),
            // "Create Marit Lage, a legendary 20/20 black avatar creature token."
            // ("Eight colorless snow artifact tokens named replicated ring.")
            [.. spec.Legendary ? ["Legendary"] : Array.Empty<string>(), .. spec.Snow == true ? ["Snow"] : Array.Empty<string>()],
            types.Count == 0 && spec.Predefined is not null ? PredefinedTypes(spec.Predefined) : types,
            subtypes.Count == 0 && spec.Predefined is not null ? PredefinedSubtypes(spec.Predefined) : subtypes,
            Stat(spec.Power),
            Stat(spec.Toughness),
            null,
            abilities,
            keywords.SelectMany(KeywordAbilities.NamesOf).ToImmutableHashSet(),
            colors,
            IsToken: true,
            // ("Unless they pay that creature's mana cost": a token has none to pay, 118.6.)
            NoManaCost: spec.ManaCost is null);
    }

    /// <summary>
    /// "Add {c}{c}. This mana can't be spent to cast spells." as a triggered or loyalty ability followed by a static: the
    /// restriction is on the mana the ability makes, so it joins that ability's effect (the interpreter restricts the mana
    /// just added). After a granted mana ability ("creatures you control have '{t}: add {c}. this mana can't be spent …'")
    /// the restriction is granted alongside, so it follows the mana ability where it's read (ManaPayment.Sources). After a
    /// mana ability of the card's own it stays where it is for the same reader, and after a powerstone's reminder text it
    /// goes: the token's own abilities carry it.
    /// </summary>
    public static IEnumerable<Ability> FoldManaRestrictions(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i] is not StaticAbility { Effect: ManaRestriction restriction, While: null })
                continue;
            static bool MakesMana(IrNode node) => MTGRulesIR.Lowering.NodeWalker.Nodes(node).Any(x => x is AddMana);
            switch (list[i - 1])
            {
                // "Its controller may add an additional {u}. If that island is snow, its controller may add an additional {u}{u} instead" (Snowfall): one
                // or the other, added as the land is tapped. (It isn't asked: mana that isn't needed is only lost again.)
                case TriggeredAbility { Trigger: ObjectEvent { Events: ["IsTappedForMana"] }, Effect: Sequence { Steps: [Optional { Effect: AddMana plain }, Conditional { Then: Optional { Effect: Instead { Effect: AddMana more } }, Else: null } which] } } tapped:
                    list[i - 1] = tapped with { Effect = which with { Then = new Sequence([more, restriction]), Else = new Sequence([plain, restriction]) } };
                    break;
                case TriggeredAbility triggered when MakesMana(triggered.Effect):
                    list[i - 1] = triggered with { Effect = new Sequence([triggered.Effect, restriction]) };
                    break;
                case LoyaltyAbility loyalty when MakesMana(loyalty.Effect):
                    list[i - 1] = loyalty with { Effect = new Sequence([loyalty.Effect, restriction]) };
                    break;
                // "II — Add {w}{u}. Spend this mana only to foretell cards or cast spells that have foretell." (Niko Defies Destiny)
                case ChapterAbility chapter when MakesMana(chapter.Effect):
                    list[i - 1] = chapter with { Effect = new Sequence([chapter.Effect, restriction]) };
                    break;
                case StaticAbility { Effect: GrantAbility grant } granting when MakesMana(grant.Ability):
                    list[i] = granting with { Effect = grant with { Ability = list[i] } };
                    continue;
                // "Strategic coordinator — basic lands you control have '{t}: add {c}{c}. spend this mana only …'": the same, under an ability word.
                case FlavorAbility { Ability: StaticAbility { Effect: GrantAbility flavoredGrant } flavoredGranting } when MakesMana(flavoredGrant.Ability):
                    list[i] = flavoredGranting with { Effect = flavoredGrant with { Ability = list[i] } };
                    continue;
                case var before when MTGRulesIR.Lowering.NodeWalker.Nodes(before).OfType<TokenSpec>().Any(x => x.Predefined is "Powerstone" or "Vibranium"):
                    break;
                default:
                    continue;
            }
            list.RemoveAt(i);
            i--;
        }
        return list;
    }

    /// <summary>Keywords that change how a spell is cast; their reminder text describes that, not something the spell does.</summary>
    static readonly ImmutableHashSet<string> _castingKeywords =
    [
        "Flashback", "JumpStart", "Harmonize", "Overload", "Gift", "Awaken", "Storm", "Gravestorm", "Conspire", "Convoke", "Retrace", "Escape", "Replicate",
        "Splice", "Buyback", "Entwine", "Kicker", "Multikicker", "Cascade", "Delve", "Emerge", "Spectacle", "Surge", "Madness", "Miracle",
        "Foretell", "Disturb", "Casualty", "Bargain", "Cleave", "Squad", "Plot", "Improvise", "Affinity", "Evoke", "Dash", "Blitz", "Prowl", "Freerunning", "MoreThanMeetsTheEye", "Squad", "Rebound", "Suspend", "Fuse", "Aftermath", "Paradigm",
    ];

    /// <summary>
    /// A line's abilities without what a casting keyword's reminder text was lowered to: "flashback {1}{u} (… then
    /// exile it.)" is the keyword, not a spell that exiles something. Reminders of keyword actions and triggered
    /// keywords ("fading", "extort") state the keyword's own rules and stay.
    /// </summary>
    public static IEnumerable<Ability> WithoutCastingReminders(LineRules line)
    {
        // The lowering says which abilities came from text in parentheses: exactly those go. What follows is for rules
        // lowered before it did, and guesses: it took "you lose 2 life" after "scry 2, then draw two cards" for the
        // reminder that ends the line, and left the reminder of a keyword a token has as an ability of the card.
        if (line.Reminders is { } marked)
            return marked.Count == 0 ? line.Abilities : line.Abilities.Where((_, at) => !marked.Contains(at)).ToList();
        var abilities = line.Abilities;
        // "(While it's prepared, you may cast a copy of its spell. Doing so unprepares it.)": the reminder's "unprepares it" is not a static.
        if (line.Text?.Contains("prepared") == true)
            abilities = abilities.Where(a => a is not StaticAbility { Effect: BecomesAspect { Negated: true, Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Prepared" }] } }).ToList();
        var keywordAt = -1;
        for (var i = 0; i < abilities.Count; i++)
            if (abilities[i] is KeywordLine keywords && keywords.Keywords.Any(k => _castingKeywords.Contains(Normalize(k.Keyword))))
            {
                keywordAt = i;
                break;
            }
        if (line.Text?.Contains('(') != true)
            return abilities;
        // A line of keywords the engine carries out: what follows them is their reminder text, which the engine doesn't need.
        for (var i = 0; i < abilities.Count; i++)
            // A spell's keyword action in the middle of the line ("counter target spell …. clash with an opponent. if you win, …") is one of its steps.
            if (abilities[i] is KeywordLine handled && handled.Keywords.All(k => MTGEngine.Core.Keywords.Handles(k.Keyword))
                && !(i > 0 && handled.Keywords.All(k => KeywordAbilities.Actions.Contains(Normalize(k.Keyword))) && !ReminderFollows(line.Text, handled)))
                return abilities.Take(i + 1);
        // "When this creature enters, it connives. (draw a card, then discard a card. …)": the reminder of a keyword
        // action the engine carries out, at the end of the line, explains the action.
        if (line.Text.TrimEnd().EndsWith(')'))
            for (var i = 0; i < abilities.Count - 1; i++)
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(abilities[i]).OfType<KeywordAction>().Any(x => x.Actions.All(a => KeywordActions.Supported.Contains(a.Keyword))))
                {
                    // "You may exert this creature as it attacks. When you do, …": the "when you do" comes before the reminder and stays.
                    var keep = i + 1;
                    while (keep < abilities.Count && abilities[keep] is EffectLine { Effect: WhenDone })
                        keep++;
                    return abilities.Take(keep);
                }
        return keywordAt < 0 ? abilities : abilities.Where((ability, i) => i <= keywordAt || ability is not SpellAbility);
    }

    /// <summary>Notes what the static abilities are about that a line says together (Characteristics.SaidIn).</summary>
    static List<Ability> SaidTogether(IEnumerable<Ability> line)
    {
        var abilities = StaticSubjects.Read(line.ToList()).ToList();
        if (abilities.OfType<StaticAbility>().Skip(1).Any())
            foreach (var selector in abilities.OfType<StaticAbility>().SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<ObjectSelector>())
                Characteristics.SaidIn.AddOrUpdate(selector, abilities);
        return abilities;
    }

    /// <summary>
    /// "• Sacrifice a creature. {this} deals damage equal to that creature's power to any target.": the sentences of a
    /// bullet after its first are part of that mode, not spell abilities that happen whichever mode is chosen.
    /// </summary>
    /// <summary>"• Destroy target artifact.": the bullet's printed text, noted for what a player choosing modes is shown (Modal.LineText).</summary>
    static LineRules NoteModeTexts(LineRules line, string name = null, bool unseen = false)
    {
        if (line.Text is not { } text)
            return line;
        // "• {this} deals 3 damage to target creature" (Abrade): as printed, the card's name, not the placeholder.
        if (!string.IsNullOrEmpty(name))
            text = text.Replace("{this}", name.Split(" // ")[0], StringComparison.Ordinal);
        foreach (var mode in line.Abilities.OfType<Mode>())
            Modal.LineText.AddOrUpdate(mode, text);
        // "You may draw a card", "counter target spell unless its controller pays {2}": the line a player deciding is shown.
        var said = text.TrimStart('•', '+', ' ').TrimEnd('.', ' ');
        said = said.Length > 0 ? char.ToUpperInvariant(said[0]) + said[1..] : said;
        foreach (var ability in line.Abilities)
            foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Where(x => x is Optional or UnlessPaid or ChoiceOf))
                Interpreter.LineText.AddOrUpdate(node, said);
        Interpreter.NoteMayTexts(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Optional>(), said);
        if (System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(heads|tails)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            foreach (var coin in line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<FlipCoin>())
                Interpreter.CalledByItsFaces.AddOrUpdate(coin, text);
        // "Exile the top card of your library face down. (You can't look at it.)" (Bomat Courier, Connecting the Dots): a card
        // no one knows, its exiler included.
        if (unseen || text.Contains("can't look at it", StringComparison.OrdinalIgnoreCase))
            foreach (var ability in line.Abilities)
                foreach (var node in MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<Exile>().Where(x => x.Manner == "FaceDown"))
                    Interpreter.Unlooked.AddOrUpdate(node, text);
        return line;
    }

    /// <summary>
    /// Whether a card exiles cards face down and lets no one look at, play or cast them (Necropotence, Bottled Cloister, Suppress,
    /// Memory Jar): no player may look at them then (406.3), not even at those of their own hand. (A pile that is manifested or cloaked
    /// is looked at as the permanents it becomes.)
    /// </summary>
    static bool ExilesUnseen(IReadOnlyList<LineRules> lines)
    {
        var text = string.Join("\n", lines.Select(x => x.Text));
        return text.Contains("face down", StringComparison.OrdinalIgnoreCase)
            && !System.Text.RegularExpressions.Regex.IsMatch(text, @"(?<!can't )\blook(s|ed)? at\b|(?<!was )\b(play|cast)\b(?! this)|\b(manifest|cloak)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// "{1}: This land becomes a 2/2 …": the printed line of each of the card's activated and loyalty abilities, noted on
    /// its effect for what a player choosing an action or reading the stack is shown (Interpreter.Printed). The lines are
    /// read before the abilities are folded and rewritten (which may rebuild an effect), so each finished ability is
    /// matched to the line that is that one ability: by its cost and effect as written, else by its cost alone, else by
    /// its cost and the kind of its effect; where that's still not one line, it isn't noted.
    /// </summary>
    /// <summary>
    /// Each line that is one triggered ability: its trigger as printed, up to the first comma ("When this creature enters"),
    /// noted on the ability's effect (Interpreter.TriggerText).
    /// </summary>
    /// <summary>
    /// "You get an emblem with "Whenever an opponent casts their first spell each turn, counter that spell."": the quoted
    /// ability, noted on the emblem it makes, to be shown with the emblem and to name its trigger on the stack.
    /// </summary>
    static void NoteEmblemTexts(IReadOnlyList<LineRules> lines, string name)
    {
        var face = name?.Split(" // ")[0];
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Text))
                continue;
            var emblems = line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<CreateEmblem>().ToList();
            if (emblems.Count == 0)
                continue;
            var text = Interpreter.Recased(line.Text);
            if (!string.IsNullOrEmpty(face))
                text = text.Replace(face, face, StringComparison.OrdinalIgnoreCase);
            var quotes = System.Text.RegularExpressions.Regex.Matches(text, "[\"“]([^\"”]+)[\"”]").Select(m => m.Groups[1].Value.Trim()).ToList();
            if (quotes.Count != emblems.Count)
                continue;
            for (var i = 0; i < emblems.Count; i++)
                Interpreter.EmblemText.AddOrUpdate(emblems[i], quotes[i].Length > 0 ? char.ToUpperInvariant(quotes[i][0]) + quotes[i][1..] : quotes[i]);
        }
    }

    /// <summary>A line with the card's name as printed, not as the lowered text has it ("whenever kroxa enters").</summary>
    static string Cased(string face, string text)
    {
        if (string.IsNullOrEmpty(face) || text is null)
            return text;
        text = text.Replace(face, face, StringComparison.OrdinalIgnoreCase);
        var shortName = face.Split(',')[0];
        text = text.Replace("{this}", shortName, StringComparison.OrdinalIgnoreCase);
        return shortName.Length < face.Length ? System.Text.RegularExpressions.Regex.Replace(text, $@"\b{System.Text.RegularExpressions.Regex.Escape(shortName)}\b", shortName, System.Text.RegularExpressions.RegexOptions.IgnoreCase) : text;
    }

    static void NoteTriggerTexts(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities, string name = null)
    {
        var face = name?.Split(" // ")[0];
        List<string> printed = [];
        List<(List<TriggeredAbility> Triggered, List<string> Clauses, List<string> Sentences)> read = [];
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Text))
                continue;
            var triggered = line.Abilities.Select(x => x is LabeledAbility { Ability: var inner } ? inner : x).OfType<TriggeredAbility>().Where(x => x.Effect is not null).ToList();
            if (triggered.Count == 0)
                continue;
            var text = Cased(face, Interpreter.Recased(line.Text));
            // (After an ability word's dash: "Delirium — Whenever …".)
            var dash = text.IndexOf(" — ", StringComparison.Ordinal);
            if (dash >= 0 && dash < 30)
                text = text[(dash + 3)..];
            // Each sentence that's a trigger, "When …," up to its comma: one for each triggered ability on the line, in order
            // ("When Kroxa enters, sacrifice it unless it escaped. Whenever Kroxa enters or attacks, …"). A reflexive "When you do,"
            // isn't one (Zoraline, Cosmos Caller's "… you may pay {W}{B} and 2 life. When you do, return …" went unnamed).
            var clauses = System.Text.RegularExpressions.Regex.Matches(text, @"(?:^|(?<=[.!]\s))(?:When|Whenever|At)\b(?!\s+(?:you|they|that player) do\b)[^,.]*(?=,)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                .Select(m => char.ToUpperInvariant(m.Value[0]) + m.Value[1..]).ToList();
            if (clauses.Count != triggered.Count)
                continue;
            var sentences = System.Text.RegularExpressions.Regex.Matches(text, @"(?:^|(?<=[.!]\s))(?:When|Whenever|At)\b(?!\s+(?:you|they|that player) do\b)[^.]*", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                .Select(m => char.ToUpperInvariant(m.Value[0]) + m.Value[1..]).Select(x => x.Length > 90 ? x[..87].TrimEnd() + "…" : x).ToList();
            read.Add((triggered, clauses, sentences.Count == clauses.Count ? sentences : clauses));
        }
        // Two triggers printed alike ("When this creature enters, look at …" and "When this creature enters, sacrifice it unless
        // {w} was spent …", Court Hussar): each by its sentence, so the two are told apart.
        var alike = read.SelectMany(x => x.Clauses).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (triggered, clauses, sentences) in read)
            for (var i = 0; i < triggered.Count; i++)
            {
                var label = alike.Contains(clauses[i]) ? sentences[i] : clauses[i];
                Interpreter.TriggerText.AddOrUpdate(triggered[i].Effect, label);
                printed.Add(label);
            }
        // The card's triggers as read, effects rewritten since ("sacrifice it unless it escaped"): by their order, where as many
        // are still unnamed as the lines name.
        var unnamed = abilities.Select(x => x is LabeledAbility { Ability: var inner } ? inner : x).OfType<TriggeredAbility>()
            .Where(x => x.Effect is not null && !Interpreter.TriggerText.TryGetValue(x.Effect, out _)).ToList();
        var named = abilities.Select(x => x is LabeledAbility { Ability: var inner } ? inner : x).OfType<TriggeredAbility>()
            .Where(x => x.Effect is not null && Interpreter.TriggerText.TryGetValue(x.Effect, out var t) && printed.Contains(t)).Select(x => { Interpreter.TriggerText.TryGetValue(x.Effect, out var t); return t; }).ToList();
        var left = printed.ToList();
        foreach (var done in named)
            left.Remove(done);
        if (unnamed.Count > 0 && unnamed.Count == left.Count)
            for (var i = 0; i < unnamed.Count; i++)
                Interpreter.TriggerText.AddOrUpdate(unnamed[i].Effect, left[i]);
    }

    static void NoteAbilityTexts(IReadOnlyList<LineRules> lines, IReadOnlyList<Ability> abilities, string name = null)
    {
        // "{3}: remove an ice counter from {this}" offered as the card names itself (Dark Depths showed "{THIS}").
        string Named(string text) => name is null || text is null ? text : text.Replace("{this}", name.Split(" // ")[0], StringComparison.OrdinalIgnoreCase);
        // The engine's own nodes (a cost it rewrote a line's into) aren't the IR's to write: their kinds stand in.
        static string Json(object x)
        {
            if (x is null)
                return "";
            try
            {
                return System.Text.Json.JsonSerializer.Serialize(x, x.GetType(), MTGRulesIR.Model.IrJson.Options);
            }
            catch (NotSupportedException)
            {
                return x is System.Collections.IEnumerable many and not string ? "[" + string.Join(",", many.Cast<object>().Select(y => y?.GetType().Name)) + "]" : x.GetType().Name;
            }
        }
        static (string Cost, Effect Effect)? Key(Ability ability) => ability switch
        {
            ActivatedAbility activated => (Json(activated.Costs), activated.Effect),
            LoyaltyAbility loyalty => ("loyalty " + Json(loyalty.Change), loyalty.Effect),
            // From a graveyard or hand ("{r}{r}{r}: return this card from your graveyard to your hand", Shard Phoenix).
            ZoneAbility { Ability: var inner } => (Json(inner.Costs), inner.Effect),
            _ => null,
        };
        // (A loyalty line is its ability whatever else it holds: Narset of the Ancient Way's "[+1]: … spend this mana only to
        // cast a noncreature spell", "[−2]: … when you discard a nonland card this way, …".)
        // (With "activate only if an opponent controls more lands than you", "activate only as an instant" on the line too: Weathered Wayfarer, Lion's Eye Diamond.)
        // (Under an ability word, "threshold — {u}, {t}, sacrifice this land: …": Cephalid Coliseum. A reminder read as an effect
        // line after the ability, "{4}, {t}: surveil 1. (… you may put it into your graveyard.)": Sinister Hideout.)
        // (Under a flavor word too, "cold breath — {2}, {t}: …": the recursive Unlabeled below.)
        GrantedNames.Note(lines, abilities, Named);
        GrantedNames.NoteOffers(lines, abilities);
        // A spacecraft's or planet's "12+ | {g}, {t}: add {g} for each creature you control": the ability beside the number.
        lines = [.. lines.Select(x => x.Abilities is [StationThresholdRow { Ability: ActivatedAbility beside }, ..] && x.Text?.IndexOf('|') is > 0 and var bar
            ? x with { Abilities = [beside, .. x.Abilities.Skip(1)], Text = x.Text[(bar + 1)..].Trim() } : x)];
        var printed = lines.Where(x => !string.IsNullOrWhiteSpace(x.Text) && x.Abilities.Count > 0 && Unlabeled(x.Abilities[0]) is ActivatedAbility or LoyaltyAbility
                // (And "this ability costs {1} less to activate for each legendary creature you control" after it: Boseiju, Who Endures.)
                // (And the same ability again for another zone: "activate only if it is on the battlefield or in your graveyard", Skyblade's Boon.)
                // (And the lasting triggers it sets up, split off as lines of their own: Acidic Dagger's "{4}, {t}: whenever target
                // creature deals combat damage … this turn, …".)
                // (Or whatever else the line goes on to say, where it begins with the cost: Yuna, Grand Summoner.)
                && (x.Abilities[0] is LoyaltyAbility || System.Text.RegularExpressions.Regex.IsMatch(x.Text, @"^(?:[^—:"".]* — )?[^—:"".(]*:") && x.Abilities.Select(Unlabeled).OfType<ActivatedAbility>().Select(a => Json(a.Costs)).Distinct().Count() == 1
                    || x.Abilities.Skip(1).All(l => l is ActivatedAbility or ActivationLimits or EffectLine or TriggeredAbility or StaticAbility { Effect: CostModification { Spells: SelfAbility } or BecomesAspect { Negated: true, Aspects: [{ Value: "Prepared" }] } })))
            .Select(x => (Key: Key(Unlabeled(x.Abilities[0])).Value, Text: Interpreter.Recased(x.Text))).ToList();
        if (printed.Count == 0)
            return;
        // A line that is one of the abilities to the letter names no other of the same cost: "[+1]: Add {U}. Spend this mana only …", its two
        // sentences made one, was offered as "[+1]: Surveil 1. …" (Chandra, Chill of Compliance).
        var whole = abilities.Select(Key).Where(x => x is { Effect: not null }).Select(x => (x.Value.Cost, Effect: Json(x.Value.Effect))).ToHashSet();
        foreach (var ability in abilities)
        {
            if (Key(ability) is not { } key || key.Effect is null || Interpreter.Printed(key.Effect) is not null)
                continue;
            var effect = Json(key.Effect);
            var kind = key.Effect.GetType();
            IEnumerable<string> Matching(Func<(string Cost, Effect Effect), bool> test) => printed.Where(x => test(x.Key)).Select(x => x.Text).Distinct();
            bool Free((string Cost, Effect Effect) x) => x.Cost == key.Cost && !whole.Contains((x.Cost, Json(x.Effect)));
            var text = new[]
                {
                    Matching(x => x.Cost == key.Cost && Json(x.Effect) == effect),
                    Matching(x => x.Cost == key.Cost),
                    Matching(Free),
                    Matching(x => x.Cost == key.Cost && x.Effect?.GetType() == kind),
                    // (A zone ability's costs as the zone reads them: "discard this card" made DiscardThis.)
                    ability is ZoneAbility ? Matching(x => Json(x.Effect) == effect) : [],
                }
                .Select(x => x.ToList()).FirstOrDefault(x => x.Count == 1)?[0];
            if (text is not null)
                Interpreter.AbilityText.AddOrUpdate(key.Effect, Named(text));
        }
        // Still unnamed where the card's activated abilities and its printed lines for them are as many: by their order
        // (Acidic Dagger's ability was offered as "Sequence", its effect rewritten past matching its line).
        var keyed = abilities.Where(x => Key(x) is { Effect: not null }).ToList();
        if (keyed.Count == printed.Count)
            for (var i = 0; i < keyed.Count; i++)
                if (Key(keyed[i]) is { } key && Interpreter.Printed(key.Effect) is null)
                    Interpreter.AbilityText.AddOrUpdate(key.Effect, Named(printed[i].Text));
    }

    /// <summary>Whether what this card puts onto the battlefield attacking is said to attack "that player", so no planeswalker of theirs (Game.EnterAttacking).</summary>
    public bool AttacksThatPlayer { get; init; }

    /// <summary>
    /// The ability words on the card that name a state ("delirium", "threshold", "raid"), each with the condition its text
    /// gives it, so the table can show which hold now. The abilities themselves lose the word as they're read
    /// (<see cref="Unwrap"/>). A word for an event ("landfall") names none, whatever its ability asks besides.
    /// </summary>
    public ImmutableList<(string Word, Condition Holds)> States { get; init; } = [];

    static readonly HashSet<string> _stateWords =
    [
        "Celebration", "Corrupted", "Coven", "Delirium", "Descend4", "Descend8", "FatefulHour", "Ferocious", "Formidable", "Hellbent", "Infusion",
        "Metalcraft", "Morbid", "PackTactics", "Raid", "Revolt", "SpellMastery", "Survival", "Threshold", "Void",
    ];

    static ImmutableList<(string Word, Condition Holds)> StatesOf(CardRules rules)
    {
        var found = ImmutableList<(string, Condition)>.Empty;
        foreach (var labeled in rules.Lines.SelectMany(x => x.Abilities).OfType<LabeledAbility>().Where(x => _stateWords.Contains(x.Word) && found.All(f => f.Item1 != x.Word)))
        {
            // (An outcome, "if you do", or what a pronoun means can be asked only while the ability resolves.)
            var holds = MTGRulesIR.Lowering.NodeWalker.Nodes(labeled.Ability).OfType<Condition>()
                .FirstOrDefault(x => !MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is OutcomeCondition or Reference));
            // "Can't attack unless there are four or more card types …" is written as what forbids it.
            while (holds is Not negated)
                holds = negated.Condition;
            if (holds is not null)
                found = found.Add((labeled.Word, holds));
        }
        return found;
    }

    static LineRules FoldIntoMode(LineRules line)
    {
        // "• Put a +1/+1 counter on Riku. It gains trample until end of turn.": on a permanent the sentence after the mode's first is
        // an effect line, and the mode's all the same.
        if (line.Abilities is not [Mode mode, _, ..])
            return line;
        // "• Create two tokens that are copies of …. They gain haste. At the beginning of the next end step, sacrifice them." (Venser,
        // Fervent Forger): the haste is given by the mode to the tokens it made, and the sacrifice set up by it. Each had been an
        // ability of Venser's own, about nothing.
        if (line.Abilities.Any(x => x is StaticAbility or TriggeredAbility) && line.Abilities.Skip(1).All(x => x is SpellAbility or EffectLine
            or StaticAbility { While: null, Effect: Pump { Objects: Reference { Text: "they" or "it" }, Duration: null } }
            or TriggeredAbility { If: null, Trigger: PhaseEvent { At.Next: true } }))
            line = line with
            {
                Abilities = [mode, .. line.Abilities.Skip(1).Select(x => x switch
                {
                    StaticAbility { Effect: Pump given } => new EffectLine(given with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) }),
                    TriggeredAbility later => new EffectLine(new Delayed(later.Trigger, later.Effect)),
                    _ => x,
                })],
            };
        if (!line.Abilities.Skip(1).All(x => x is SpellAbility or EffectLine))
            return line;
        // "• Earthbend 3. (Target land you control becomes …. Put three +1/+1 counters on it. …)": the mode's reminder isn't done again
        // (Bumi got the land's counters as well as his own).
        var said = WithoutCastingReminders(line).ToList();
        if (said is not [Mode, _, ..])
            return line;
        var effect = InsteadRewrite.JoinStills(new Sequence([mode.Effect, .. said.Skip(1).Select(x => x is SpellAbility spell ? spell.Effect : ((EffectLine)x).Effect)]));
        return line with { Abilities = [mode with { Effect = effect }], Reminders = line.Reminders is null ? null : [] };
    }

    /// <summary>Whether the line's text puts the keyword's reminder right after it ("incubate 1. (create an incubator …)"), so what follows it is reminder.</summary>
    static bool ReminderFollows(string text, KeywordLine line) =>
        line.Keywords.Any(k => System.Text.RegularExpressions.Regex.IsMatch(text ?? "", $@"\b{System.Text.RegularExpressions.Regex.Escape(k.Keyword.ToLowerInvariant())}\b[^.(]*\.?\s*\(", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    /// <summary>
    /// "When you sacrifice this aura, search your library for up to two basic land cards, put them onto the battlefield tapped, then
    /// shuffle", "whenever you attack, draw a card, then discard a card": the lowering gives a permanent's "when …, X, then Y" as a
    /// sequence whose first step is the delayed "when …, X" and whose rest is Y; on a permanent it is one triggered ability doing
    /// X and then Y. A search followed by "put them (it) onto the battlefield" places what it found, and a "then shuffle" after
    /// that is the search's own shuffle.
    /// </summary>
    public static Ability FoldDelayedTrigger(Ability ability)
    {
        if (ability is not EffectLine { Effect: Sequence { Steps: { Count: > 1 } steps } } || steps[0] is not Delayed { When: { } when, Effect: { } first })
            return ability;
        var folded = new List<Effect> { first };
        folded.AddRange(steps.Skip(1));
        for (var i = 0; i + 1 < folded.Count; i++)
        {
            var search = folded[i] switch { SearchLibrary found => found, Optional { Effect: SearchLibrary found } => found, _ => null };
            if (search is null || search.Placement is not null || folded[i + 1] is not ChangeZone { Objects: Self or Reference or ObjectSelector { Quantifier: Quantifier.Those }, To.Zone: not "Hand" } placed)
                continue;
            var placing = search with { Placement = placed with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter()) } };
            folded[i] = folded[i] is Optional optional ? optional with { Effect = placing } : placing;
            folded.RemoveAt(i + 1);
            if (i + 1 < folded.Count && folded[i + 1] is Shuffle)
                folded.RemoveAt(i + 1);
        }
        return new TriggeredAbility(when, folded.Count == 1 ? folded[0] : new Sequence(folded));
    }

    /// <summary>
    /// "This creature has flying as long as a card exiled with it has flying. The same is true for first strike, double
    /// strike, …": the ability before, said once for each keyword named. Likewise "whenever this creature attacks, it gains
    /// flying until end of turn if you control a creature with flying. The same is true for …".
    /// </summary>
    /// <summary>"Manifest dread.", "Discover 4." as a sentence of an instant or sorcery: something done as it resolves, where the lowering read a keyword.</summary>
    public static Ability SpellKeywordAction(Ability ability) =>
        ability is KeywordLine { Keywords: { Count: > 0 } done, Other: null or { Count: 0 } } && done.All(k => KeywordActions.Supported.Contains(Normalize(k.Keyword)) && !MTGEngine.Core.Keywords.Handles(k.Keyword))
            ? new SpellAbility(new KeywordAction(done))
            : ability;

    /// <summary>
    /// "Target creature gets +1/+0 until end of turn. When that creature dies this turn, create a 3/2 … token", "{t}: this
    /// creature deals 1 damage to target creature …. When that creature dies this turn, flip this creature": a trigger for
    /// this turn about what an earlier ability of the line chose is a delayed trigger that ability sets up as it resolves
    /// (rule 603.7), not an ability of the card; "whenever that creature deals combat damage this turn, …" lasts the turn.
    /// </summary>
    public static IEnumerable<Ability> DelayedThisTurn(LineRules line, IEnumerable<Ability> abilities)
    {
        var list = TheOneBolstered.Named(abilities).ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            // "You may cast target creature card in a graveyard this turn. When you cast it this turn, ..." (Havengul Lich).
            if (list[i] is TriggeredAbility { If: null, Trigger: EffectEvent { Effect: PlayCard { Card: Reference { Text: "it" }, Duration: ThisTurn } } } castTrigger
                && list.FindLastIndex(i - 1, k => k is SpellAbility or ActivatedAbility or LoyaltyAbility or TriggeredAbility
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(k).Any(n => n is PlayCard)) is var playChooser and >= 0)
            {
                Effect laterCast = new Delayed(new ObjectEvent(new Reference(null, "it"), ["Cast"], Only: "ThisTurn"), castTrigger.Effect);
                list[playChooser] = list[playChooser] switch
                {
                    SpellAbility spell => spell with { Effect = new Sequence([spell.Effect, laterCast]) },
                    ActivatedAbility activated => activated with { Effect = new Sequence([activated.Effect, laterCast]) },
                    LoyaltyAbility loyalty => loyalty with { Effect = new Sequence([loyalty.Effect, laterCast]) },
                    TriggeredAbility triggered => triggered with { Effect = new Sequence([triggered.Effect, laterCast]) },
                    var other => other,
                };
                list.RemoveAt(i);
                continue;
            }
            // A spell's "whenever a creature dies this turn, you gain 1 life" (Death Frenzy), "when you discard a nonland card this way,
            // …" (Glacial Dragonhunt): an instant or sorcery is never on the battlefield for an ability of its own to trigger, so the
            // spell sets the trigger up as it resolves — for the turn, or once, for what it does.
            if (list[i - 1] is SpellAbility spellBefore && list[i] is TriggeredAbility { If: null } spellTrigger
                && (spellTrigger.Trigger is ObjectEvent { Only: "ThisTurn", Subject: not Reference, Other: not Reference }
                    || spellTrigger.Trigger is PlayerAction { FromHand: false } && line.Text?.Contains("this way", StringComparison.OrdinalIgnoreCase) == true))
            {
                var lasts = spellTrigger.Trigger is ObjectEvent && line.Text?.Contains("whenever ", StringComparison.OrdinalIgnoreCase) == true;
                Effect set = lasts ? new Lasting(new Delayed(spellTrigger.Trigger, spellTrigger.Effect), new ThisTurn()) : new Delayed(spellTrigger.Trigger, spellTrigger.Effect);
                // ("This way": set up before the spell does it, to see it happen; "a creature dealt damage this way" once it's dealt.)
                list[i - 1] = spellBefore with { Effect = lasts || DamagedThisWay.Named(spellTrigger.Trigger) ? new Sequence([spellBefore.Effect, set]) : new Sequence([set, spellBefore.Effect]) };
                list.RemoveAt(i);
                continue;
            }
            // "{1}{b}: Choose a color. Whenever this creature becomes blocked by a creature of that color this turn, destroy that creature" (Zombie Boa):
            // no ability of the card's own, but one set up for the turn.
            if (list[i - 1] is ActivatedAbility thenOn && list[i] is TriggeredAbility { If: null, Trigger: CombatEncounterEvent met } meets
                && line.Text is { } said && System.Text.RegularExpressions.Regex.IsMatch(said, @"\bwhenever [^.,]*\bblock(s|ed)\b[^.,]* this turn,", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                list[i - 1] = thenOn with { Effect = new Sequence([thenOn.Effect, new Lasting(new Delayed(met, meets.Effect), new ThisTurn())]) };
                list.RemoveAt(i);
                continue;
            }
            if (list[i] is not TriggeredAbility { If: null, Trigger: ObjectEvent { Only: "ThisTurn" } when } trigger
                || (when.Subject as Reference ?? when.Other as Reference) is not { Binding: { } binding } named)
                continue;
            var chooser = list.FindLastIndex(i - 1, k => k is SpellAbility or ActivatedAbility or LoyaltyAbility or TriggeredAbility
                && MTGRulesIR.Lowering.NodeWalker.Nodes(k).Any(n => n is ObjectSelector { Binding: var b } && b == binding || n is PlayerSelector { Binding: var p } && p == binding || TheOneBolstered.Names(n, binding)));
            if (chooser < 0)
                continue;
            var whenever = line.Text is { } text && named.Text is { } words && text.Contains("whenever " + words, StringComparison.OrdinalIgnoreCase);
            Effect later = whenever ? new Lasting(new Delayed(when, trigger.Effect), new ThisTurn()) : new Delayed(when, trigger.Effect);
            list[chooser] = list[chooser] switch
            {
                SpellAbility spell => spell with { Effect = new Sequence([spell.Effect, later]) },
                ActivatedAbility activated => activated with { Effect = new Sequence([activated.Effect, later]) },
                LoyaltyAbility loyalty => loyalty with { Effect = new Sequence([loyalty.Effect, later]) },
                TriggeredAbility triggered => triggered with { Effect = new Sequence([triggered.Effect, later]) },
                var other => other,
            };
            list.RemoveAt(i);
        }
        return list;
    }

    /// <summary>How long a trigger a spell sets up for "this turn" or "this combat" (Melee) lasts.</summary>
    static Duration As(ObjectEvent when) => when.Only == "ThisCombat" ? new UntilPhase(new PhaseRef("EndOfCombat")) : new ThisTurn();

    /// <summary>
    /// Folds permanent effect-line idioms into their underlying static/keyword abilities:
    /// "you may look at the cards exiled with this, and you may play lands and cast spells from among those cards" (Colfenor's Plans),
    /// and "equip—pay 1 life for each card in your hand" (Hand of Vecna).
    /// </summary>
    /// <summary>
    /// "When you cycle this card, you may pay {x}. If you do, create x 1/1 white soldier creature tokens", "at the beginning
    /// of your next upkeep, pay {3}{u}{u}. If you don't, you lose the game": on an instant or sorcery the lowering gives the
    /// "if you do" sentence after a trigger as a spell ability of its own, done whenever the spell resolves (Decree of
    /// Justice cast for X made the Soldiers too). It's the rest of that trigger.
    /// </summary>
    public static IEnumerable<Ability> OutcomeAfterTrigger(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        static bool OnOutcome(Effect effect) => effect is Conditional { If: OutcomeCondition } or Sequence { Steps: [Conditional { If: OutcomeCondition }, ..] };
        for (var i = list.Count - 1; i > 0; i--)
            if (list[i] is SpellAbility { Effect: { } rest } && OnOutcome(rest) && list[i - 1] is TriggeredAbility trigger)
            {
                list[i - 1] = trigger with { Effect = new Sequence([trigger.Effect, rest]) };
                list.RemoveAt(i);
            }
        return list;
    }

    /// <summary>
    /// "For each isolation counter on it, exile up to one target nonland permanent an opponent controls" (Quarantine Field): up to as many
    /// targets as there are counters, chosen as the ability is put on the stack.
    /// </summary>
    static Ability TargetForEachOf(Ability ability) =>
        ability is null ? null : (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
        {
            static bool Named(IrNode x) => x is ObjectSelector { Quantifier: Quantifier.Target } or PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent };
            return node is ForEachOf { Effect: { } each, Count: CountOf { Of: ObjectSelector { Filter.Kinds: not [{ Value: nameof(ObjectKind.Player) }] } } times }
                && MTGRulesIR.Lowering.NodeWalker.Nodes(each).Where(Named).ToList() is [ObjectSelector { UpTo: true, Count: null }]
                    ? MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(each, x => Named(x) ? (ObjectSelector)x with { Count = times } : x) : node;
        });

    /// <summary>
    /// "For each player, put a contested counter on target land that player controls" (Turf War, Nils, Battle at the Helvault): a target of
    /// yours and one of your opponent's, chosen as any targets are. ("For each other player", Kaya: your opponent's alone.)
    /// </summary>
    static Ability TargetForEachPlayer(Ability ability) =>
        ability is null ? null : TargetOfOpponent((Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not ForEachOf { Effect: { } each, Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Each, Filter: { Kinds: [{ Value: nameof(ObjectKind.Player) }], Qualifiers: null or { Count: 0 } } } players } })
                return node;
            static bool Theirs(IrNode x) => x is ObjectSelector { Quantifier: Quantifier.Target, Filter.Controller: { Negated: false, Player: Reference { Text: "that player" } } };
            if (MTGRulesIR.Lowering.NodeWalker.Nodes(each).Count(Theirs) != 1)
                return node;
            return MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(each, x =>
            {
                if (!Theirs(x))
                    return x;
                var target = (ObjectSelector)x;
                ObjectSelector Of(PlayerKind whose, string mark) => target with
                {
                    Filter = target.Filter with { Controller = target.Filter.Controller with { Player = new PlayerSelector(whose) } },
                    Binding = target.Binding is { } bound ? bound + mark : null,
                };
                return players.Other ? Of(PlayerKind.AnyOpponent, "") : new Union([Of(PlayerKind.You, ""), Of(PlayerKind.AnyOpponent, "'")], Connective.And);
            });
        }));

    /// <summary>
    /// "When this enchantment enters, for each opponent, exile up to one target nonland permanent that player controls" (Grasp of Fate):
    /// a target is chosen before any opponent is in hand, and "that player" in a trigger was then the trigger's own controller, who had to
    /// aim at their own permanents. It's the opponent's. (Also in the "when you do" after the step done for each opponent, Nihiloor.)
    /// </summary>
    static Ability TargetOfOpponent(Ability ability)
    {
        var opponents = MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<ForEachOf>().Select(x => (x.Count as CountOf)?.Of).OfType<ObjectSelector>()
            .Where(x => x is { Quantifier: Quantifier.Each, Filter: { Kinds: [{ Value: nameof(ObjectKind.Player) }], Qualifiers: [{ Quality: "Opponent", Negated: false }] } }).ToList();
        if (opponents.Count == 0)
            return ability;
        bool Theirs(Selector player) => player is Reference { Text: "that player" or "that opponent" or "they" } said
            && (said.Binding is { } bound ? opponents.Any(x => x.Binding == bound) : said.Antecedent is null or "opponent" or "opponents");
        return (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
            node is ObjectSelector { Quantifier: Quantifier.Target, Filter: { Controller: { Negated: false, Player: { } player } controlled } filter } target && Theirs(player)
                ? target with { Filter = filter with { Controller = controlled with { Player = new PlayerSelector(PlayerKind.AnyOpponent) } } } : node);
    }

    public static IEnumerable<Ability> FoldSpecialEffectLines(IEnumerable<Ability> abilities)
    {
        foreach (var ability in abilities)
        {
            // "As long as this creature is attacking, for each creature you control, you may have that creature assign its combat
            // damage as though it weren't blocked" (Siege Behemoth): the standing rule, for each of those creatures (Combat).
            if (ability is StaticAbility { Effect: ForEachOf { Effect: Optional { Effect: AssignsDamageAsThoughUnblocked { Duration: null, Objects: Reference } each }, Count: CountOf { Of: ObjectSelector those } } } eachOf)
            {
                yield return eachOf with { Effect = each with { Objects = those } };
                continue;
            }
            // "Polukranos enters with six +1/+1 counters on it. It escapes with twelve +1/+1 counters on it instead": the
            // escape's entering, a replacement of its own that the plain one gives way to (Game.EntryEffects).
            if (ability is EffectLine { Effect: Instead { Effect: EntersBattlefield { States: { } states } escapes } } && states.Contains("Escapes"))
            {
                yield return new ReplacementAbility(escapes);
                continue;
            }
            // "Exile the top card of your library. For as long as it remains exiled, it has 'you may cast this card from exile as long
            // as you've cast another spell this turn'" (Monk Class): the cards exiled with it, while that holds.
            if (ability is StaticAbility { Effect: GrantAbility { Objects: Reference, Ability: EffectLine { Effect: Optional { Effect: MayPlayFrom { Plays: [{ What: Self }], From.Zone: nameof(Zone.Exile), Duration: While { Condition: var given } } lent } } }, While: Did { Effect: Remains { State: "Exiled" } } })
            {
                var with = new ObjectSelector(Quantifier.Any, new ObjectFilter { With = [new Related(Relation.ExiledWith, new Self())] });
                yield return new StaticAbility(lent with { Plays = [lent.Plays[0] with { What = new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))])) }], From = null, Duration = null, Among = with }, given);
                continue;
            }
            if (ability is EffectLine { Effect: Sequence { Steps: [Optional { Effect: LookAt { What: var exiled } }, Optional { Effect: MayPlayFrom { Among: ObjectSelector { Quantifier: Quantifier.Those } } play }] } }
                && Game.ExiledWithThis(exiled))
            {
                yield return new StaticAbility(play with { Among = exiled });
                continue;
            }
            if (ability is EffectLine { Effect: ForEachOf { Count: { } count, Effect: KeywordAction { Actions: [{ Keyword: "Equip", Cost: ActionCost { Action: PayCost { Cost: PayLife { Amount: Fixed { Value: 1 } } } } }] } } })
            {
                yield return new KeywordLine([new KeywordInstance("Equip", Cost: new PayLife(count))]);
                continue;
            }
            // (The same where the cost itself says how often it's paid.)
            if (ability is KeywordLine { Keywords: [{ Keyword: "Equip", Cost: ActionCost { Action: PayCost { Cost: PayLife { Amount: Fixed { Value: 1 } }, PerEach: { } times } } } equip] })
            {
                yield return new KeywordLine([equip with { Cost = new PayLife(times) }]);
                continue;
            }
            yield return ability;
        }
    }

    public static IEnumerable<Ability> SameForKeywords(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 1; i < list.Count; i++)
        {
            // "Creatures you control are the chosen type. The same is true for creature spells you control and creature cards you
            // own that aren't on the battlefield": the same change, for those.
            if (list[i] is StaticAbility { Effect: SameIsTrueFor { Keywords: null or { Count: 0 }, Objects: { } elsewhere }, While: null }
                && list[i - 1] is StaticAbility { Effect: BecomesAspect { Negated: false, Duration: null } aspect } said && Characteristics.ReachesElsewhere(elsewhere))
            {
                list[i] = said with { Effect = aspect with { Objects = elsewhere } };
                continue;
            }
            // "Creatures you control are every creature type. The same is true for creature spells you control …" (Maskwood Nexus).
            if (list[i] is StaticAbility { Effect: SameIsTrueFor { Keywords: null or { Count: 0 }, Objects: { } alsoThese }, While: null }
                && list[i - 1] is StaticAbility { Effect: Animate { AllCreatureTypes: true, Duration: null } every } everyType && Characteristics.ReachesElsewhere(alsoThese))
            {
                list[i] = everyType with { Effect = every with { Objects = alsoThese } };
                continue;
            }
            if (list[i] is not StaticAbility { Effect: SameIsTrueFor { Keywords: { Count: > 0 } keywords, Objects: null }, While: null })
                continue;
            switch (list[i - 1])
            {
                case StaticAbility { Effect: Pump { Keywords: [var gained] } pump, While: HasKeywordsCondition { Keywords: [var had] } has } model when Normalize(gained.Keyword) == Normalize(had):
                    list.RemoveAt(i);
                    // (Hexproof and protection come as what the card has them from: Eater of Virtue, Urborg Scavengers.)
                    list.InsertRange(i, keywords.Select(k => Normalize(k.Keyword) is "Hexproof" or "Protection" && has.Object is ObjectSelector lenders
                        ? model with { Effect = new SharesKeywords(pump.Objects, lenders with { Quantifier = Quantifier.All }, [Normalize(k.Keyword)]), While = null }
                        : model with { Effect = pump with { Keywords = [k] }, While = has with { Keywords = [k.Keyword] } }));
                    break;
                case TriggeredAbility { Effect: Conditional { If: Controls { Objects: ObjectSelector { Filter.With: [HasKeywords { Keywords: [var had], Negated: false } having] } controlled } controls, Then: Pump { Keywords: [var gained] } pump, Else: null } conditional } trigger
                    when Normalize(gained.Keyword) == Normalize(had):
                    list[i - 1] = trigger with
                    {
                        Effect = new Sequence([conditional, .. keywords.Select(k => conditional with
                        {
                            If = controls with { Objects = controlled with { Filter = controlled.Filter with { With = [having with { Keywords = [k.Keyword] }] } } },
                            Then = pump with { Keywords = [k] },
                        })]),
                    };
                    list.RemoveAt(i);
                    break;
            }
        }
        return list;
    }

    /// <summary>
    /// A line's activated abilities, where they work and under what limits. "Channel — {x}{g}{g}, discard this card: …",
    /// "exile this card from your graveyard: …", "{b}: return this card from your graveyard to the battlefield",
    /// "forecast — {1}{u}, reveal this card from your hand: …" work from the hand or the graveyard and nowhere else (a
    /// <see cref="ZoneAbility"/>). The limits a label carries without saying so join the ability's own: a boast ability
    /// only if its creature attacked this turn and only once each turn, an exhaust or power-up ability only once, a
    /// forecast ability only during its owner's upkeep and only once each turn.
    /// </summary>
    static IEnumerable<Ability> InItsZone(LineRules line, IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var limits = i + 1 < list.Count ? list[i + 1] as ActivationLimits : null;
            var label = list[i] switch { LabeledAbility labeled => labeled.Word, FlavorAbility flavor => flavor.Name, _ => null };
            list[i] = Zoned(list[i], line.Text ?? "", limits);
            if (label is null || Unlabeled(list[i]) is not (ActivatedAbility or ZoneAbility))
                continue;
            IReadOnlyList<Timing> carried = label.ToLowerInvariant() switch
            {
                "boast" => [new Timing("Boast"), new Timing(nameof(TimingKind.OnceEachTurn))],
                "exhaust" => [new Timing("Exhaust")],
                // "Activate each power-up ability only once. Reduce the cost by its mana cost if it entered this turn" (Game.ActivationCost).
                "powerup" or "power-up" => [new Timing("PowerUp")],
                "forecast" => [new Timing(nameof(TimingKind.During), new PhaseRef("Upkeep", Whose: new PlayerSelector(PlayerKind.You))), new Timing(nameof(TimingKind.OnceEachTurn))],
                _ => [],
            };
            if (carried.Count == 0)
                continue;
            if (limits is not null)
                list[i + 1] = limits with { Timings = [.. carried, .. limits.Timings.Where(x => carried.All(c => c.Kind != x.Kind))] };
            else
                list.Insert(i + 1, new ActivationLimits(carried));
        }
        return list;
    }

    static Ability Unlabeled(Ability ability) =>
        ability switch { LabeledAbility labeled => Unlabeled(labeled.Ability), FlavorAbility flavor => Unlabeled(flavor.Ability), _ => ability };

    static bool IsThisCard(ObjectFilter filter) => filter?.With?.Any(x => x is Related { Relation: Relation.Is, To: Self }) == true;

    /// <summary>The ability, as one that works from the hand or the graveyard if its costs or its effect say it does.</summary>
    static Ability Zoned(Ability ability, string text, ActivationLimits limits)
    {
        switch (ability)
        {
            case LabeledAbility labeled:
                return labeled with { Ability = Zoned(labeled.Ability, text, limits) };
            case FlavorAbility flavor:
                return flavor with { Ability = Zoned(flavor.Ability, text, limits) };
            case ActivatedAbility:
                break;
            default:
                return ability;
        }
        var activated = (ActivatedAbility)ability;
        Zone? zone = null;
        List<Cost> costs = [];
        foreach (var cost in activated.Costs)
            switch (cost)
            {
                // "Discard this card": from the hand, and not a cycling.
                case ActionCost { Action: Discard { Filter: var thrown } } when IsThisCard(thrown):
                    zone = Zone.Hand;
                    costs.Add(new DiscardThis(Cycling: false));
                    break;
                case ActionCost { Action: Exile { Objects: ObjectSelector { Filter: { Zone.Zone: "Hand" or "Graveyard" } gone } } } when IsThisCard(gone):
                    zone = gone.Zone.Zone == "Hand" ? Zone.Hand : Zone.Graveyard;
                    costs.Add(new ActionCost(new Exile(new Self())));
                    break;
                case ActionCost { Action: Reveal { What: Self } } when text.Contains("from your hand"):
                    zone = Zone.Hand;
                    costs.Add(cost);
                    break;
                default:
                    costs.Add(cost);
                    break;
            }
        var nodes = MTGRulesIR.Lowering.NodeWalker.Nodes(activated.Effect).ToList();
        var movesItself = nodes.Any(x => x is ChangeZone { Objects: Self });
        // "Return this card from your graveyard or from exile to the battlefield tapped" (Mister Immortal), written as one
        // ability for each zone: the one limited to exile works there.
        if (zone is null && limits?.Timings.Any(x => x is { Kind: "If", If: IsInZone { Object: Self, Place: { Zone: "Exile", State: null } } }) == true)
            zone = Zone.Exile;
        if (zone is null && (nodes.Any(x => x is ObjectSelector { Filter: { Zone.Zone: "Graveyard" } named } && IsThisCard(named))
            || limits?.Timings.Any(x => x is { Kind: "If", If: IsInZone { Object: Self, Place.Zone: "Graveyard" } }) == true
            || movesItself && text.Contains("this card from your graveyard")))
            zone = Zone.Graveyard;
        if (zone is null && movesItself && text.Contains("this card from your hand"))
            zone = Zone.Hand;
        // "{5}{b/g}{b/g}: put this card from exile onto the battlefield tapped" (Torrent Elemental).
        if (zone is null && movesItself && text.Contains("this card from exile"))
            zone = Zone.Exile;
        // "Remove a time counter from this card. Activate only if this card is suspended": from exile.
        if (zone is null && limits?.Timings.Any(x => x is { Kind: "If", If: IsInZone { Object: Self, Place: { Zone: "Exile", State: "Suspended" } } }) == true)
            zone = Zone.Exile;
        return zone is { } works ? new ZoneAbility(works, activated with { Costs = costs }) : ability;
    }

    static readonly Condition _inItsGraveyard = new IsInZone(new Self(), new ZoneRef(nameof(Zone.Graveyard), new PlayerSelector(PlayerKind.You)));

    /// <summary>
    /// "Whenever an opponent is dealt damage by a red instant or sorcery spell you control, return this card from your
    /// graveyard to your hand": where the lowering kept only "return this", the line's own words say the card is in the
    /// graveyard, so the ability works there (Triggers.WorksFromGraveyard) and not on the battlefield.
    /// </summary>
    static IEnumerable<Ability> FromTheGraveyard(LineRules line, IEnumerable<Ability> abilities)
    {
        if (line.Text is not { } text || !(text.Contains("this card from your graveyard") || text.Contains("{this} from your graveyard")))
            return abilities;
        return abilities.Select(x => x is TriggeredAbility { Trigger: not ObjectEvent { Subject: Self } } trigger && !Triggers.WorksFromGraveyard(trigger)
            && MTGRulesIR.Lowering.NodeWalker.Nodes(trigger.Effect).Any(node => node is ChangeZone { Objects: Self })
            ? trigger with { If = trigger.If is null ? _inItsGraveyard : new And([trigger.If, _inItsGraveyard]) }
            : x);
    }

    /// <summary>An ability word or flavor word only labels the ability it introduces; the engine acts on the ability.</summary>
    public static Ability Unwrap(Ability ability) =>
        ability switch
        {
            LabeledAbility { Word: "MaxSpeed" } maxSpeed => Under(Unwrap(maxSpeed.Ability), new AtMaxSpeed()),
            // "Solved — {ability}": the Case's ability once it has been solved.
            FlavorAbility { Name: "solved" } solved => Under(Unwrap(solved.Ability), new IsSolved()),
            LabeledAbility labeled => Unwrap(labeled.Ability),
            FlavorAbility flavor => Unwrap(flavor.Ability),
            // "You may play lands from the top of your library", "you may cast this card from your graveyard as long as
            // you control a zombie": a permission that holds while its card is where it works (a static, read by Game).
            EffectLine { Effect: Optional { Effect: MayPlayFrom optional } } => PlayFromStatic(optional),
            EffectLine { Effect: MayPlayFrom permission } => PlayFromStatic(permission),
            // The same words on a sorcery (Their Number Is Legion) are no part of what it does as it resolves.
            SpellAbility { Effect: Optional { Effect: MayPlayFrom { Duration: null, Among: null, From.Zone: nameof(Zone.Graveyard), Plays: [{ Verb: "Cast", What: Self }] } always } } => PlayFromStatic(always),
            // "You may look at the top card of your library any time": a rule while its card is there, never asked (Game.RevealStandingCards).
            EffectLine { Effect: Optional { Effect: LookAt { AnyTime: true } looking } } => new StaticAbility(looking),
            // "As long as you control a giant, you may cast this card from your graveyard by paying {u} …": the same, said as a static.
            StaticAbility { Effect: Optional { Effect: MayPlayFrom { Plays: [{ What: Self }] } stated }, While: var holds } => PlayFromStatic(stated, holds),
            // "You may cast this card from your graveyard if you gained life this turn": the permission, under its condition.
            EffectLine { Effect: Conditional { If: var holds, Then: Optional { Effect: MayPlayFrom conditioned }, Else: null } } => PlayFromStatic(conditioned, holds),
            _ when OfferedAlternative(ability) is { } offered => offered,
            _ => ability,
        };

    /// <summary>"If you attacked this turn, you may pay {u} rather than pay this spell's mana cost": the alternative cost, under its condition.</summary>
    public static AlternativeCost OfferedAlternative(Ability ability)
    {
        var effect = ability switch
        {
            SpellAbility spell => spell.Effect,
            EffectLine line => line.Effect,
            _ => null,
        };
        return effect switch
        {
            AlternativeCostOffer { Alternative: { Replaces: "ThisSpellsManaCost" } alternative } => alternative,
            Conditional { If: var holds, Then: AlternativeCostOffer { Alternative: { Replaces: "ThisSpellsManaCost", If: null } alternative }, Else: null } => alternative with { If = holds },
            // "If an opponent controls a swamp and you control a plains, you may cast this spell without paying its mana cost": a free alternative, under its condition.
            Conditional { If: var holds, Then: Optional { Effect: PlayCard { Card: Self, Free: true } }, Else: null } => new AlternativeCost(null, "ThisSpellsManaCost", If: holds),
            _ => null,
        };
    }

    /// <summary>
    /// "Create a token that's a copy of target creature you control. It gains haste. Sacrifice it at the beginning of the next end
    /// step": after the copy is made, "it" is the token, though the lowering binds the pronoun to the creature copied. In a sequence,
    /// a later "it" or "them" naming what a token copy was made of names what the step before made instead ("that card", "that
    /// creature" still mean the original).
    /// </summary>
    static Ability TokenCopyPronouns(Ability ability) =>
        (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is not Sequence { Steps: var steps } sequence || !steps.Any(x => CopiedBy(x).Count > 0))
                return node;
            IReadOnlyList<string> copied = [];
            var changed = false;
            var rewritten = new List<Effect>();
            foreach (var step in steps)
            {
                var now = copied.Count == 0 ? step : (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(step, inner =>
                    inner is Reference { Text: "it" or "them" } pronoun && pronoun.Binding is { } about && (copied.Contains(about) || pronoun.Text == "them" && copied.Contains(EarlierOnes))
                        ? pronoun with { Binding = null, Antecedent = pronoun.Text == "them" ? null : pronoun.Antecedent } : inner);
                changed |= !ReferenceEquals(now, step);
                rewritten.Add(now);
                if (CopiedBy(step) is { Count: > 0 } bindings)
                    copied = bindings;
            }
            return changed ? sequence with { Steps = rewritten } : node;
        });

    /// <summary>Stands for whatever an earlier sentence named, where "for each of those creatures" gives it no name.</summary>
    const string EarlierOnes = "#earlier";

    /// <summary>
    /// The names of what a step's token copies are made of: the copying itself, "for each of those creatures, create a token
    /// that's a copy of that creature", "if you do, create …" where the copying comes last.
    /// </summary>
    static IReadOnlyList<string> CopiedBy(Effect step) => step switch
    {
        CreateTokens { Token: TokenCopy { Of: { } of } } => BindingOf(of) is { } binding ? [binding] : [],
        ForEachOf { Effect: CreateTokens { Token: TokenCopy } each, Count: CountOf { Of: { } counted } } => [.. CopiedBy(each), .. new[] { BindingOf(counted) ?? EarlierOnes }],
        Conditional { Then: { } then, Else: null } => CopiedBy(then),
        Sequence { Steps: [.., var last] } => CopiedBy(last),
        _ => [],
    };

    /// <summary>
    /// The same over a spell's sentences, each an ability of its own: "Exile target attacking creature. Create a token that's a
    /// copy of that creature. Exile it at the beginning of the next end step" (Nemesis Trap) exiles the token, and "exile them"
    /// (Hate Mirage, Kindred Charge) all the tokens.
    /// </summary>
    static ImmutableList<Ability> AcrossSentences(ImmutableList<Ability> abilities)
    {
        var sentences = abilities.OfType<SpellAbility>().ToList();
        if (sentences.Count < 2 || !sentences.SkipLast(1).Any(x => CopiedBy(x.Effect).Count > 0))
            return abilities;
        if (TokenCopyPronouns(new SpellAbility(new Sequence([.. sentences.Select(x => x.Effect)]))) is not SpellAbility { Effect: Sequence { Steps: var told } } || told.Count != sentences.Count)
            return abilities;
        var next = 0;
        return abilities.Select(x => x is SpellAbility sentence ? sentence with { Effect = told[next++] } : x).ToImmutableList();
    }

    static string BindingOf(Selector selector) => selector switch
    {
        ObjectSelector { Binding: { } binding } => binding,
        Reference { Binding: { } binding } => binding,
        _ => null,
    };

    /// <summary>What a granted ability calls the permanent granting it ("{this}" in an equipment's "equipped creature has '… unattach
    /// {this}: {this} deals 2 damage …'"), before it's given the granter's object (<see cref="FromGranter"/>).</summary>
    public const string GranterBinding = "#granter";

    /// <summary>A reference naming one object by its id ("#object:12"), as a granted ability names what grants it.</summary>
    public const string ObjectBindingPrefix = "#object:";

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ability, System.Collections.Concurrent.ConcurrentDictionary<(int, bool), Ability>> _fromGranter = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ability, object> _namesGranter = new();

    /// <summary>
    /// A granted ability as the object holding it has it, from <paramref name="granter"/>: "#granter" names that object; and when the
    /// granter is attached to the holder (an equipment's "equipped creature has '…, unattach {this}: …'"), "unattach {this}" as a cost
    /// is that equipment coming off, not every equipment on the creature.
    /// </summary>
    public static Ability FromGranter(Ability ability, ObjectId granter, bool attachedToHolder)
    {
        if (_namesGranter.GetValue(ability, a => NamesGranter(a) ? a : null) is null)
            return ability;
        return _fromGranter.GetOrCreateValue(ability).GetOrAdd((granter.Value, attachedToHolder), key =>
        {
            var named = new Reference(ObjectBindingPrefix + key.Item1, "{this}");
            var its = (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node => node switch
            {
                Reference { Binding: GranterBinding } => named,
                ActionCost { Action: Attach { Attachment: Self, To: null } unattach } cost when key.Item2 => cost with { Action = unattach with { Attachment = named } },
                _ => node,
            });
            // Its words are still the card's.
            if (ability is ActivatedAbility { Effect: var printed } && its is ActivatedAbility { Effect: var effect } && Interpreter.Printed(printed) is { } text)
                Interpreter.AbilityText.AddOrUpdate(effect, text);
            return its;
        });
    }

    static bool NamesGranter(Ability ability)
    {
        var found = false;
        MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(ability, node =>
        {
            if (node is Reference { Binding: GranterBinding } or ActionCost { Action: Attach { Attachment: Self, To: null } })
                found = true;
            return node;
        });
        return found;
    }

    /// <summary>
    /// A granted ability as a card's own is read: "the creature gains 'this creature doesn't untap during your untap step if it has a
    /// glyph counter on it'" is a static under that condition, as it would be printed (LastingUntaps).
    /// </summary>
    public static Ability AsGranted(Ability ability) =>
        // "This saga gains 'landfall — whenever a land you control enters, …'" (Down in the Valley): the ability the word introduces.
        ability is LabeledAbility or FlavorAbility ? AsGranted(Unwrap(ability))
            : ability is StaticAbility { Effect: DoesntUntap { If: { } condition } doesnt } statics && condition is not (Did or Controls { Objects: Self })
            ? new StaticAbility(doesnt with { If = null }, statics.While is null ? condition : new And([statics.While, condition]))
            // "Creature cards exiled this way gain 'you may cast this card from exile as long as you control a Lukka planeswalker'"
            // (Lukka, Coppercoat Outcast): a permission the card has, standing while its condition holds (it was never castable).
            : ability is EffectLine { Effect: var line } && (line is Optional { Effect: MayPlayFrom inner } ? inner : line as MayPlayFrom) is { Plays: { Count: > 0 } plays } may
                && plays.All(x => x.What is Self)
                ? new StaticAbility(may with { Duration = null }, may.Duration is While { Condition: var holds } ? holds : null)
                // "You may have this creature assign its combat damage as though it weren't blocked" (Proud Wildbonder), "this creature can
                // attack as though it didn't have defender" (Prison Barricade): the static it is as printed. (Damage prevented is read as
                // it's written: Game.Prevention.)
                : ability is EffectLine { Effect: not PreventDamage } ? _grantedLines.GetValue(ability, x => AsStatic(x) is StaticAbility printed ? printed : x)
                : ability;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Ability, Ability> _grantedLines = new();

    /// <summary>
    /// "Tap target creature. That creature doesn't untap during its controller's untap step for as long as this artifact
    /// remains tapped": the lowering gives the second sentence as a static of its own; it's part of the ability before
    /// it, lasting while its condition holds. "This land doesn't untap during your untap step if it has a depletion
    /// counter on it" is a static under that condition.
    /// </summary>
    static Effect Aimed(Effect effect, Selector at) =>
        effect switch { GrantAbility grant => grant with { Objects = at }, BecomesAspect becomes => becomes with { Objects = at }, _ => effect };

    static IEnumerable<Ability> LastingUntaps(IEnumerable<Ability> abilities)
    {
        Ability previous = null;
        foreach (var ability in abilities)
        {
            // "Put a bounty counter on target creature …. For as long as that creature has a bounty counter on it, it has '…'"
            // (Mathas, Fiend Seeker; Minas Morgul, Dark Fortress): part of the ability that chose it, for as long as it says.
            if (ability is StaticAbility { Effect: GrantAbility { Objects: Reference } or BecomesAspect { Objects: Reference }, While: HasCountersCondition { Holder: Reference { Binding: not null } } asLong } held
                && previous is ActivatedAbility or TriggeredAbility)
            {
                var given = new Lasting(Aimed(held.Effect, asLong.Holder), new While(asLong));
                previous = previous switch
                {
                    ActivatedAbility activated => activated with { Effect = new Sequence([activated.Effect, given]) },
                    TriggeredAbility triggered => triggered with { Effect = new Sequence([triggered.Effect, given]) },
                    _ => previous,
                };
                continue;
            }
            if (ability is StaticAbility { Effect: DoesntUntap { If: { } condition } doesnt } statics)
            {
                if (previous is ActivatedAbility or TriggeredAbility && condition is Did { Effect: Remains { Objects: Self } } or Controls { Objects: Self })
                {
                    previous = previous switch
                    {
                        ActivatedAbility activated => activated with { Effect = new Sequence([activated.Effect, doesnt]) },
                        TriggeredAbility triggered => triggered with { Effect = new Sequence([triggered.Effect, doesnt]) },
                        _ => previous,
                    };
                    continue;
                }
                // "Doesn't untap during your untap step if you control a Reflection": a static under that condition, like any but the two read with the ability before.
                if (condition is not (Did or Controls { Objects: Self }))
                {
                    if (previous is not null)
                        yield return previous;
                    previous = new StaticAbility(doesnt with { If = null }, statics.While is null ? condition : new And([statics.While, condition]));
                    continue;
                }
            }
            if (previous is not null)
                yield return previous;
            previous = ability;
        }
        if (previous is not null)
            yield return previous;
    }

    /// <summary>A permanent's effect line that states a continuous effect, as the static ability it is: "this creature attacks each combat if able", "as long as …, it gets +1/+1".</summary>
    /// <summary>
    /// A permanent's effect line as static abilities: <see cref="AsStatic"/>, or, for a sequence of continuous effects under
    /// one "as long as" condition with an "enters tapped" replacement alongside ("enters tapped and doesn't untap during your
    /// untap step", "gets +1/+1 and has trample as long as …"), the static for the continuous steps and the replacement.
    /// </summary>
    public static IEnumerable<Ability> AsStatics(Ability ability)
    {
        // "You may play cards exiled with {this}, and you may spend mana as though it were mana of any color to cast those spells": two permissions.
        if (ability is EffectLine { Effect: Sequence { Steps: [MayPlayFrom from, SpendManaAsThough spend] } })
            return [new StaticAbility(from), new StaticAbility(spend)];
        if (ability is EffectLine { Effect: var effect } && SplitStatic(effect) is { } split)
            return split;
        return [AsStatic(ability)];
    }

    static List<Ability> SplitStatic(Effect effect)
    {
        var steps = effect is Sequence sequence ? sequence.Steps.ToList() : [effect];
        if (steps.Count == 0)
            return null;
        List<Effect> continuous = [];
        List<Ability> alongside = [];
        Condition holds = null;
        foreach (var step in steps)
        {
            var (plain, condition) = WithoutWhile(step);
            if (plain is EntersBattlefield { Objects: null or Self } enters && condition is null)
            {
                alongside.Add(new ReplacementAbility(enters));
                continue;
            }
            if (plain is null || !Characteristics.IsContinuous(plain))
                return null;
            holds ??= condition;
            continuous.Add(plain);
        }
        if (continuous.Count == 0 || alongside.Count == 0 && holds is null)
            return null;
        List<Ability> parts = [new StaticAbility(continuous.Count == 1 ? continuous[0] : new Sequence(continuous), holds)];
        parts.AddRange(alongside);
        return parts;
    }

    /// <summary>An effect without a "for as long as …" duration, with that duration's condition; the effect itself and null when it has none.</summary>
    static (Effect Effect, Condition Condition) WithoutWhile(Effect effect)
    {
        var property = effect?.GetType().GetProperty("Duration");
        if (property?.GetValue(effect) is not While { Condition: { } condition })
            return (effect, null);
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, null);
        return (copy, condition);
    }

    public static Ability AsStatic(Ability ability) =>
        ability switch
        {
            EffectLine { Effect: var effect } when Characteristics.IsContinuous(effect) => new StaticAbility(effect),
            // "You may play an additional land on each of your turns": the "may" is the permission itself.
            EffectLine { Effect: Optional { Effect: ExtraLandPlays extra } } when Characteristics.IsContinuous(extra) => new StaticAbility(extra),
            // "As long as you control another elf, you may play an additional land on each of your turns": the same, under its condition.
            StaticAbility { Effect: Optional { Effect: ExtraLandPlays extra } } conditional when Characteristics.IsContinuous(extra) => conditional with { Effect = extra },
            // "You may cast creature spells as though they had flash": likewise; "any player may …" keeps its chooser (Game.RestrictionsOn).
            // "This is every creature type (even if this card isn't on the battlefield)" (Mistform Ultimus): changeling, everywhere.
            StaticAbility { Effect: Pump { Objects: Self, Power: null, Toughness: null, Duration: null, Remove: false, Keywords: [{ Keyword: "Changeling" }] every }, While: null } => new KeywordLine(every),
            EffectLine { Effect: Optional { Effect: CastAsThoughFlash, Chooser: PlayerSelector { Kind: PlayerKind.AnyPlayer } } anyone } => new StaticAbility(anyone),
            EffectLine { Effect: Optional { Effect: CastAsThoughFlash flash } } => new StaticAbility(flash),
            // "You may spend mana as though it were mana of any color": the "may" is the permission itself (Game.SpendsAsAny).
            EffectLine { Effect: Optional { Effect: SpendManaAsThough spend } } when Game.SpendRuleRead(spend) => new StaticAbility(spend),
            // "You may pay {x} rather than pay the mana cost for samurai spells you cast, where x is that spell's mana value" (Kentaro).
            EffectLine { Effect: LetVariable { Definition: CharacteristicOf { Characteristic: "ManaValue" }, Effect: AlternativeCostOffer { Alternative: { Cost: PayMana { Symbols: ["{x}"] }, Replaces: "Mana", Spells: ObjectSelector } } } letAlt } => new StaticAbility(letAlt),
            // "You may activate abilities of creatures you control as though those creatures had haste": likewise (Characteristics.AsThough).
            EffectLine { Effect: Optional { Effect: CanAsThough { Action: "Activate", Keyword: "Haste", Duration: null, During: null } asThoughHaste } } => new StaticAbility(asThoughHaste),
            // "You may activate equip abilities any time you could cast an instant": likewise (Game.ActivatesAnyTime).
            EffectLine { Effect: Optional { Effect: ActivateAnyTime anyTime } } when Game.AnyTimeRead(anyTime) => new StaticAbility(anyTime),
            // "You may activate the loyalty abilities of planeswalkers you control twice each turn rather than only once": likewise (Game.LoyaltyActivationsAllowed).
            EffectLine { Effect: Optional { Effect: ActivateTwice { Duration: null } twice } } when Game.TwiceRead(twice) => new StaticAbility(twice),
            // "If a source would deal damage to equipped creature, prevent x of that damage, where x is …": the replacement with its x (Game.ReplacementShields).
            EffectLine { Effect: LetVariable { Effect: Replacement } shielding } when Game.StatedShield(shielding) is not null || Game.StatedModifier(shielding) => new ReplacementAbility(shielding),
            // "If a creature you control would connive, instead you draw a card, then that creature connives": the replacement, done before the action (Game.BeforeActing).
            EffectLine { Effect: var beforeAction } when Game.BeforeAction(beforeAction) is { } before => new ReplacementAbility(before),
            // "Combat damage that would be dealt by creatures you control can't be prevented": a standing rule (Game.IsUnpreventable).
            EffectLine { Effect: DamageCantBePrevented { Duration: null } cantPrevent } => new StaticAbility(cantPrevent),
            // "If you cast it any time a sorcery couldn't have been cast, the controller of the permanent it becomes sacrifices it at the
            // beginning of the next cleanup step" (Grave Servitude): a trigger of the permanent's, which nothing had set up.
            EffectLine { Effect: Conditional { If: Not { Condition: WasCast { Spell: Self, During.Phase: "MainPhase" } untimely }, Then: Delayed { When: PhaseEvent { At.Phase: "Cleanup" }, Effect: Sacrifice { Objects: Self } }, Else: null } } =>
                new TriggeredAbility(new PhaseEvent(new PhaseRef("Cleanup", "Beginning")), new Sacrifice(new PlayerSelector(PlayerKind.You), new Self()),
                    If: new And([untimely with { During = null }, new Not(untimely with { During = new PhaseRef("SorceryTiming") })])),
            // "You may have this creature assign its combat damage as though it weren't blocked": always taken (Combat.DealCombatDamage).
            EffectLine { Effect: Optional { Effect: AssignsDamageAsThoughUnblocked { Duration: null } unblocked } } => new StaticAbility(unblocked),
            // "You may cast this spell as though it had flash if you control a faerie": the permission, under its condition (Game.AsThoughFlash).
            EffectLine { Effect: Conditional { If: var holds, Then: Optional { Effect: CastAsThoughFlash { Extra: null } conditioned }, Else: null } } => new StaticAbility(conditioned, holds),
            // "As long as you control a green or blue permanent, you may cast this spell as though it had flash": the permission, under its condition.
            StaticAbility { Effect: Optional { Effect: CastAsThoughFlash or MayPlayFrom or ActivateAnyTime } } conditioned => conditioned with { Effect = ((Optional)conditioned.Effect).Effect },
            // "Creatures can't attack you unless their controller pays {2} …": a tax read as attackers or blockers are declared (Game.CombatTaxes).
            EffectLine { Effect: UnlessPaid { Effect: CombatRestriction } tax } => new StaticAbility(tax),
            // "During your turn, this creature gets +2/+0", "during turns other than yours, spells you cast cost {1} less": a static while it's that turn.
            EffectLine { Effect: Lasting { Effect: var timed, Duration: DuringPhase { Phase: { Phase: "Turn" } phase } } } when Characteristics.IsContinuous(timed) || timed is CostModification => new StaticAbility(timed, new ItsPhase(phase)),
            // "If a creature an opponent controls attacks, all creatures that opponent controls attack if able" (War's Toll): the player the condition names.
            EffectLine { Effect: Conditional { If: Happened { Event: ObjectEvent { Subject: ObjectSelector { Filter.Controller.Player: PlayerSelector whose } } } attacked, Then: MustCombat must, Else: null } }
                => new StaticAbility((Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(must, x => x is Reference { Binding: null, Text: "that opponent" or "that player" } ? whose : x), attacked),
            EffectLine { Effect: Conditional { If: var holds, Then: var then, Else: null } } when then is not null && Characteristics.IsContinuous(then) => new StaticAbility(then, holds),
            // "If you control a creature, damage that would reduce your life total to less than 1 reduces it to 1 instead": a standing rule under its condition (Game.LifeLostToDamage).
            EffectLine { Effect: Conditional { If: var holds, Then: LifeTotalFloor floor, Else: null } } => new StaticAbility(floor, holds),
            // "Your opponents can't cast spells during your turn": the rule, while it's that turn (Game.RestrictionsOn).
            // "During each opponent's end step, you may cast spells as though they had flash" (Final-Word Phantom), "during your
            // turn, you may activate equip abilities any time you could cast an instant" (Forge Anew): the permission while it's that phase.
            EffectLine { Effect: Lasting { Effect: Optional { Effect: CastAsThoughFlash or ActivateAnyTime, Chooser: null or PlayerSelector { Kind: PlayerKind.You } } permitted, Duration: DuringPhase { Phase: var permittedPhase } } }
                => new StaticAbility(permitted.Effect, new ItsPhase(permittedPhase)),
            // "During your turn, spells you cast from your hand with mana value x or less have cascade, where x is the total amount of
            // life your opponents have lost this turn" (Abaddon): a keyword grant while it's your turn, x counted as each spell is checked.
            EffectLine { Effect: LetVariable { Effect: Pump { Duration: DuringPhase { Phase: { Phase: "Turn" } grantPhase }, Keywords.Count: > 0, Power: null, Toughness: null, PerEach: null } granted, Name: { } grantName, Definition: { } grantX } }
                => new StaticAbility((Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(granted with { Duration = null }, x => x is Variable { Name: var used } && used == grantName ? grantX : x), new ItsPhase(grantPhase)),
            // "Your opponents can't cast spells during your turn", "players can't cast spells during combat" (Basandra).
            EffectLine { Effect: CantPlay { Duration: DuringPhase { Phase: { Phase: "Turn" or "CombatPhase" } phase } } cant } => new StaticAbility(cant with { Duration = null }, new ItsPhase(phase)),
            // "As long as the top card of your library is an artifact or creature card, this creature has all activated abilities of that
            // card" (Skill Borrower, Conspicuous Snoop): "that card" is the one the condition is about.
            StaticAbility { While: IsKind { Object: ObjectSelector topCard }, Effect: GainAbilitiesOf { From: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null } } } gains } borrowed
                => borrowed with { Effect = gains with { From = topCard } },
            // "As long as this equipment is attached to a creature, your opponents can't cast spells during your turn" (Conqueror's Flail).
            StaticAbility { While: { } stands, Effect: CantPlay { Duration: DuringPhase { Phase: { Phase: "Turn" or "CombatPhase" } phase } } cant } => new StaticAbility(cant with { Duration = null }, new And([stands, new ItsPhase(phase)])),
            // "During your turn, your opponents can't cast spells or activate abilities of …", "during combat, players can't cast instant spells or …": likewise.
            EffectLine { Effect: Lasting { Effect: CantPlay { Duration: null } cant, Duration: DuringPhase { Phase: { Phase: "Turn" or "CombatPhase" } phase } } } => new StaticAbility(cant, new ItsPhase(phase)),
            // "Instant and sorcery spells you cast cost {x} less to cast, where x is this creature's power": a standing cost change with its x (Game.CostToCast, Game.AbilityCost).
            EffectLine { Effect: LetVariable { Effect: CostModification { Spells: not (Self or SelfAbility) } } changed } => new StaticAbility(changed),
            // "Skip your upkeep step if you have no cards in hand": the standing skip, under its condition.
            EffectLine { Effect: Conditional { If: var holds, Then: Skip { Phase: { } phase, Turns: null, Event: null } skip, Else: null } } when Game.SkippableStep(phase.Phase) is not null => new StaticAbility(skip, holds),
            // "Skip your draw step", "players skip their upkeep steps": a standing skip, read as each step would begin (Game.BeginStep).
            EffectLine { Effect: Skip { Phase: { } phase, Turns: null, Event: null } skip } when Game.SkippableStep(phase.Phase) is not null => new StaticAbility(skip),
            // "Equipped creature has base power and toughness x/x, where x is your life total" (Aettir and Priwen): the amount itself.
            EffectLine { Effect: LetVariable { Effect: Pump { Duration: null, Power: null, Toughness: null, BaseStats: { } stats } based, Definition: var amount } }
                => new StaticAbility(based with { BaseStats = new StatsMod(stats.Power is Variable { Name: "X" or "x" } ? amount : stats.Power, stats.Toughness is Variable { Name: "X" or "x" } ? amount : stats.Toughness) }),
            // "Enchanted creature gets -x/-x, where x is …": a pump of -1/-1 for each of what x counts.
            EffectLine { Effect: LetVariable { Effect: Pump { Duration: null, PerEach: null } pump, Definition: var x } } when PerX(pump.Power) is { } power && PerX(pump.Toughness) is { } toughness
                => new StaticAbility(pump with { Power = new Fixed(power), Toughness = new Fixed(toughness), PerEach = x, Keywords = KeywordsWithX(pump.Keywords, x) }),
            // "Equipped creature has first strike and gets +x/+0, where x is …": each pump of the sequence likewise.
            EffectLine { Effect: LetVariable { Effect: Sequence } several } when PumpPerX(several) is { } pumps => new StaticAbility(pumps),
            // "Equipped creature gets +x/+1, where x is the number of artifacts you control": +1/+0 for each, and +0/+1.
            EffectLine { Effect: LetVariable { Effect: Pump } mixed } when PumpPerX(mixed) is { } mixedPumps => new StaticAbility(mixedPumps),
            // "As long as it's your turn …, this creature gets +x/+0, where x is the number of mountains you control": the same, under its condition.
            StaticAbility { Effect: LetVariable variable } conditional when PumpPerX(variable) is { } pumped => conditional with { Effect = pumped },
            // "Creatures can't attack you … unless their controller pays {x} for each of those creatures, where x is …": the tax, its x read as it is paid (Game.CombatTaxes).
            EffectLine { Effect: LetVariable { Effect: UnlessPaid { Effect: CombatRestriction, Payment.Cost: PayMana } } taxed } => new StaticAbility(taxed),
            _ => ability,
        };

    /// <summary>
    /// "Gets +x/+0, where x is …" as the standing pump it is: +1/+0 for each of what x counts; a sequence of pumps has each
    /// of its pumps that names x read so and the others left as they are. Null when anything else is in it.
    /// </summary>
    public static Effect PumpPerX(LetVariable let)
    {
        Effect Read(Effect step) =>
            step is Pump { Duration: null, PerEach: null } pump && PerX(pump.Power) is { } power && PerX(pump.Toughness) is { } toughness
                ? power == 0 && toughness == 0 ? pump : pump with { Power = new Fixed(power), Toughness = new Fixed(toughness), PerEach = let.Definition }
                // "Has trample, attacks each combat if able, and gets +x/+0": the requirement stands beside the pumps.
                : step is MustCombat { Period: null or "EachCombat", Objects: ObjectSelector } ? step
                // "+x/+1": the x part per each of what x counts, the fixed part as it is.
                : step is Pump { Duration: null, PerEach: null } mixed && (PerX(mixed.Power), PerX(mixed.Toughness)) is var (p, t) && (p is null) != (t is null)
                    && (p is null ? mixed.Power : mixed.Toughness) is Fixed
                    ? new Sequence([
                        mixed with { Power = new Fixed(p ?? 0), Toughness = new Fixed(t ?? 0), PerEach = let.Definition },
                        mixed with { Power = p is null ? mixed.Power : new Fixed(0), Toughness = t is null ? mixed.Toughness : new Fixed(0), Keywords = null }])
                : null;
        switch (let.Effect)
        {
            case Pump only:
                return Read(only);
            case Sequence { Steps: { Count: > 0 } steps } sequence when steps.All(x => Read(x) is not null):
            {
                // "Enchanted creature has flying …, and it gets +x/+x": "it" is what the step before named.
                List<Effect> read = [];
                foreach (var step in steps.Select(Read).SelectMany(x => x is Sequence split ? split.Steps : [x]))
                    read.Add(step is Pump { Objects: Reference { Binding: var binding } } pump && read.OfType<Pump>().LastOrDefault(x => x.Objects is ObjectSelector named && (binding is null || named.Binding == binding)) is { } before
                        ? pump with { Objects = before.Objects }
                        : step);
                return sequence with { Steps = read };
            }
            default:
                return null;
        }
    }

    /// <summary>A pump amount as a multiple of x: x is 1, -x is -1, 0 is 0; null for any other.</summary>
    /// <summary>"Fumiko has bushido x, where x is the number of attacking creatures": the keyword's amount is what x counts, counted as the keyword's ability resolves.</summary>
    static IReadOnlyList<KeywordInstance> KeywordsWithX(IReadOnlyList<KeywordInstance> keywords, Quantity x) =>
        keywords?.Select(k => k.Amount is Variable { Name: "X" or "x" } ? k with { Amount = x }
            // "This creature has echo {x}, where x is your life total": the x its cost is paid with (KeywordAbilities, "Echo").
            : k is { Amount: null, Cost: PayMana { Symbols: var symbols } } && symbols.Any(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase)) ? k with { Amount = x }
            : k).ToList();

    static int? PerX(Quantity amount) =>
        amount switch
        {
            null or Fixed { Value: 0 } => 0,
            Variable { Name: "X" or "x" } => 1,
            Negated { Of: Variable { Name: "X" or "x" } } => -1,
            _ => null,
        };

    /// <summary>A "max speed —" ability, working only while its controller's speed is 4.</summary>
    /// <summary>An ability that works only while <paramref name="condition"/> holds: "max speed — …", "solved — …".</summary>
    static Ability Under(Ability ability, Condition condition)
    {
        return ability switch
        {
            StaticAbility statics => statics with { While = statics.While is null ? condition : new And([statics.While, condition]) },
            EffectLine line when AsStatic(line) is StaticAbility statics => statics with { While = statics.While is null ? condition : new And([statics.While, condition]) },
            TriggeredAbility trigger => trigger with { If = trigger.If is null ? condition : new And([trigger.If, condition]) },
            ActivatedAbility activated => new ActivatedAbility(activated.Costs, new Conditional(condition, activated.Effect)) is var gated ? gated : activated,
            ZoneAbility zoned => zoned with { Ability = new ActivatedAbility(zoned.Ability.Costs, new Conditional(condition, zoned.Ability.Effect)) },
            // "Solved — if one or more tokens would be created under your control, …": the replacement, while it holds.
            ReplacementAbility { Effect: Replacement } replaces => new StaticAbility(replaces.Effect, condition),
            _ => ability,
        };
    }

    static StaticAbility PlayFromStatic(MayPlayFrom permission, Condition under = null)
    {
        var lasting = permission.Duration is While holds ? holds.Condition : null;
        return new(permission with { Duration = null }, lasting is null ? under : under is null ? lasting : new And([lasting, under]));
    }

    /// <summary>
    /// "As this enchantment enters, choose khans or dragons." followed by "• khans — at the beginning of combat on your turn, …"
    /// and "• dragons — …": the choice is recorded as the permanent enters (ChooseOption), and each mode is the permanent's
    /// ability while that option is the one chosen: a delayed "at the beginning of …" as a triggered ability, a continuous
    /// effect as a static.
    /// </summary>
    static IEnumerable<Ability> ChosenModes(IEnumerable<Ability> abilities)
    {
        var list = abilities.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            yield return list[i];
            if (list[i] is not ReplacementAbility { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: ["Enters"] }, Effect: ChooseOption { Options: { Count: > 1 } options } } })
                continue;
            var modes = new List<Mode>();
            // (A mode's limit after it: "sultai — whenever …, draw a card. This ability triggers only once each turn", Hollowmurk Siege.)
            var limits = new Dictionary<int, ActivationLimits>();
            while (i + 1 < list.Count && (list[i + 1] is Mode && modes.Count < options.Count || list[i + 1] is ActivationLimits && modes.Count > 0))
            {
                if (list[++i] is Mode mode)
                    modes.Add(mode);
                else
                    limits[modes.Count - 1] = (ActivationLimits)list[i];
            }
            for (var m = 0; m < modes.Count; m++)
            {
                var chosen = new MTGRulesIR.Model.ChoiceMade(options[m].Value);
                switch (modes[m].Effect)
                {
                    case Delayed { When: { } when, Effect: { } effect }:
                        yield return new TriggeredAbility(when, effect, chosen);
                        break;
                    // "Jeskai — at the beginning of your upkeep, create a … token. It gains lifelink and haste until end of turn" (Windcrag
                    // Siege): the sentences after the trigger's first are its too.
                    case Sequence { Steps: { Count: > 1 } steps } when steps[0] is Delayed { When: { } when, Effect: { } first }:
                        yield return new TriggeredAbility(when, new Sequence([first, .. steps.Skip(1)]), chosen);
                        break;
                    // "Sultai — you may play lands from your graveyard" (Glacierwood Siege).
                    case Optional { Effect: MayPlayFrom permission }:
                        yield return PlayFromStatic(permission, chosen);
                        break;
                    // "Mardu — if a creature attacking causes a triggered ability … to trigger, …" (Windcrag Siege), "dragons — spells your
                    // opponents cast that target you … cost {2} more to cast" (Monastery Siege): standing rules, asked where they matter.
                    case var effect when effect is AdditionalTriggers or CostModification || Characteristics.IsContinuous(effect):
                        yield return new StaticAbility(effect, chosen);
                        break;
                    default:
                        continue;
                }
                if (limits.TryGetValue(m, out var limit))
                    yield return limit;
            }
        }
    }

    static ImmutableHashSet<string> PredefinedTypes(string predefined) =>
        predefined switch
        {
            "Treasure" or "Food" or "Clue" or "Blood" or "Powerstone" or "Vibranium" or "Gold" or "Map" or "Junk" or "Lander" or "Mutagen" or "Heartwood" => ["Artifact"],
            "Role" or "Shard" => ["Enchantment"],
            "Mutavault" => ["Land"],
            _ => ["Creature"],
        };

    static ImmutableHashSet<string> PredefinedSubtypes(string predefined) => predefined == "Mutavault" ? [] : [predefined];

    /// <summary>The rules text of the predefined tokens, as IR: treasure, food, clue.</summary>
    static ImmutableList<Ability> PredefinedAbilities(string predefined) =>
        predefined switch
        {
            "Treasure" => Noted([new ActivatedAbility([new TapSelf(), new ActionCost(new Sacrifice(new PlayerSelector(PlayerKind.You), new Self()))], new AddMana([new ManaChoice(new Fixed(1), "AnyColor")]))],
                "{T}, Sacrifice this token: Add one mana of any color."),
            // "{t}: add {c}. This mana can't be spent to cast a nonartifact spell." (A vibranium token has it too, and indestructible: FromToken.)
            "Powerstone" or "Vibranium" =>
            [
                new ActivatedAbility([new TapSelf()], new AddMana([new ManaAmount(["{c}"])])),
                new StaticAbility(new ManaRestriction("NotFor", [new Playable("Cast", new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))], Qualifiers: [new Qualifier("Artifact", Negated: true, Vocabulary: "CardType")])))])),
            ],
            "Food" => Noted([new ActivatedAbility([new PayMana(["{2}"]), new TapSelf(), new ActionCost(new Sacrifice(new PlayerSelector(PlayerKind.You), new Self()))], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(3)))],
                "{2}, {T}, Sacrifice this token: You gain 3 life."),
            "Clue" => Noted([new ActivatedAbility([new PayMana(["{2}"]), new ActionCost(new Sacrifice(new PlayerSelector(PlayerKind.You), new Self()))], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
                "{2}, Sacrifice this token: Draw a card."),
            // Blood, map, junk, lander, mutagen, gold, shard, heartwood, and the roles.
            _ => PredefinedTokens.Abilities(predefined),
        };

    /// <summary>A predefined token's ability with its reminder text, so its option reads as the line, not as the effect's kind ("GainLife").</summary>
    static ImmutableList<Ability> Noted(ImmutableList<Ability> abilities, string text)
    {
        foreach (var ability in abilities.OfType<ActivatedAbility>())
            Interpreter.AbilityText.AddOrUpdate(ability.Effect, text);
        return abilities;
    }

    public static ImmutableHashSet<string> Split(string text) =>
        string.IsNullOrWhiteSpace(text)
            ? ImmutableHashSet<string>.Empty
            : text.Split(_separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Normalize).ToImmutableHashSet();

    /// <summary>A type or keyword word as the vocabulary names it: "first strike" and "FirstStrike" both become "FirstStrike", "Urza's" is "Urzas".</summary>
    public static string Normalize(string word) =>
        string.IsNullOrEmpty(word) ? word : word is "Urza's" ? "Urzas" : string.Concat(word.Split([' ', '-', '\''], StringSplitOptions.RemoveEmptyEntries).Select(x => char.ToUpperInvariant(x[0]) + x[1..]));

    static int? Stat(string text) => int.TryParse(text, out var value) ? value : null;

    static int? Stat(Quantity quantity) => quantity is Fixed fixedValue ? fixedValue.Value : null;

    public bool IsCreature => Types.Contains("Creature");
    public bool IsLand => Types.Contains("Land");
    public bool IsInstant => Types.Contains("Instant");
    public bool IsSorcery => Types.Contains("Sorcery");
    public bool IsArtifact => Types.Contains("Artifact");
    public bool IsEnchantment => Types.Contains("Enchantment");
    public bool IsPlaneswalker => Types.Contains("Planeswalker");
    public bool IsAura => Subtypes.Contains("Aura");
    public bool IsEquipment => Subtypes.Contains("Equipment");

    /// <summary>A fortification: attached to a land as equipment is to a creature.</summary>
    public bool IsFortification => Subtypes.Contains("Fortification");
    public bool IsSaga => Subtypes.Contains("Saga");

    /// <summary>A saga's last chapter number; null when it has no chapters.</summary>
    public int? FinalChapter => Abilities.OfType<ChapterAbility>().SelectMany(x => x.Chapters).DefaultIfEmpty().Max() is var last and > 0 ? last : null;
    public bool IsPermanentCard => IsCreature || IsLand || IsArtifact || IsEnchantment || IsPlaneswalker || Types.Contains("Battle");
    public bool IsBasicLand => IsLand && Supertypes.Contains("Basic");

    /// <summary>The spell's effect(s) when it's an instant or sorcery: every spell ability's effect, in order.</summary>
    public IEnumerable<Effect> SpellEffects => Abilities.OfType<SpellAbility>().Select(x => x.Effect);

    /// <summary>Whether the back face is cast or played from the hand on its own: a modal card's, a split card's other half, a room's other door.</summary>
    public bool BackCastableFromHand => Layout is CardLayout.Modal or CardLayout.Split or CardLayout.Adventure or CardLayout.Omen or CardLayout.Room && Back is not null && !Back.Keywords.Contains("Aftermath");

    public override string ToString() => Name;
}

/// <summary>
/// How a two-faced card's faces relate. <see cref="Transform"/>: one object that turns over (transform, flip, daybound,
/// disturb). <see cref="Modal"/>: either face may be cast or played from the hand, and it turns over as well if told to. <see cref="Split"/>: two instant or
/// sorcery halves, either cast from the hand (both at once with fuse; the second only from the graveyard with aftermath).
/// <see cref="Adventure"/> and <see cref="Omen"/>: a permanent whose spell half may be cast first, after which the card is
/// exiled (and the permanent cast from there) or shuffled into the library. <see cref="Room"/>: a permanent cast as
/// either half, whose other door can be unlocked later. <see cref="Prepared"/>: a permanent whose spell half is cast only
/// as a copy while the permanent is prepared. <see cref="Meld"/>: half of a meld pair, whose back face is the permanent
/// it melds into with its partner (Game.MeldPair); it never transforms.
/// </summary>
public enum CardLayout { Single, Transform, Modal, Split, Adventure, Omen, Room, Prepared, Meld }

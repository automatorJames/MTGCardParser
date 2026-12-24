namespace MTGEngine.Core;

/// <summary>
/// The tokens the rules define by name, beyond treasure, food, clue and powerstone (see
/// <see cref="CardDefinition.FromToken"/>): a card that makes one says only "create a blood token" or "create a royal
/// role token attached to …", and its reminder text, which the lowering drops, is all that states what the token does.
/// Each is written here as the IR its rules text lowers to.
/// </summary>
public static class PredefinedTokens
{
    const string You = """{"$kind":"PlayerSelector","Kind":"You"}""";
    const string SacrificeThis = """{"$kind":"ActionCost","Action":{"$kind":"Sacrifice","Player":{"$kind":"PlayerSelector","Kind":"You"},"Objects":{"$kind":"Self"}}}""";
    const string AsASorcery = """{"$kind":"ActivationLimits","Timings":[{"Kind":"SorcerySpeed"}],"ForCasting":false}""";
    const string Enchanted = """{"$kind":"ObjectSelector","Quantifier":"Attached","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}],"Qualifiers":[{"Quality":"Enchanted","Negated":false,"Vocabulary":"AttachedBy"}]}}""";
    const string PlusOne = """{"$kind":"Pump","Objects":@Enchanted@,"Power":{"$kind":"Fixed","Value":1},"Toughness":{"$kind":"Fixed","Value":1}}""";

    static readonly Dictionary<string, string> _rules = new()
    {
        // "Sacrifice this token: add one mana of any color."
        ["Gold"] = """[{"$kind":"ActivatedAbility","Costs":[@SacrificeThis@],"Effect":{"$kind":"AddMana","Options":[{"$kind":"ManaChoice","Count":{"$kind":"Fixed","Value":1},"Choice":"AnyColor"}]}}]""",
        // "{1}, {t}, discard a card, sacrifice this token: draw a card."
        ["Blood"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{1}"]},{"$kind":"TapSelf"},{"$kind":"ActionCost","Action":{"$kind":"Discard","Player":@You@,"Count":{"$kind":"Fixed","Value":1}}},@SacrificeThis@],"Effect":{"$kind":"Draw","Player":@You@,"Count":{"$kind":"Fixed","Value":1}}}]""",
        // "{1}, {t}, sacrifice this token: target creature you control explores. Activate only as a sorcery."
        ["Map"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{1}"]},{"$kind":"TapSelf"},@SacrificeThis@],"Effect":{"$kind":"KeywordAction","Actions":[{"Keyword":"Explore"}],"Objects":{"$kind":"ObjectSelector","Quantifier":"Target","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}],"Controller":{"Player":@You@,"Relation":"Control"}},"Binding":"#1"}}},@AsASorcery@]""",
        // "{t}, sacrifice this token: exile the top card of your library. You may play that card this turn. Activate only as a sorcery."
        ["Junk"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"TapSelf"},@SacrificeThis@],"Effect":{"$kind":"Sequence","Steps":[{"$kind":"Exile","Objects":{"$kind":"ObjectSelector","Quantifier":"Count","Filter":{"Kinds":[{"Value":"Card","Vocabulary":"ObjectKind"}],"Qualifiers":[{"Quality":"Top","Negated":false,"Vocabulary":"Position"}],"Zone":{"Zone":"Library","Owner":@You@}},"Count":{"$kind":"Fixed","Value":1}}},{"$kind":"PlayCard","Player":@You@,"Card":{"$kind":"ObjectSelector","Quantifier":"Those","Filter":{}},"Duration":{"$kind":"ThisTurn"}}]}},@AsASorcery@]""",
        // "{2}, {t}, sacrifice this token: search your library for a basic land card, put it onto the battlefield tapped, then shuffle."
        ["Lander"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{2}"]},{"$kind":"TapSelf"},@SacrificeThis@],"Effect":{"$kind":"SearchLibrary","Searcher":@You@,"Zones":"Library","Wanted":[{"$kind":"ObjectSelector","Quantifier":"Count","Filter":{"Qualifiers":[{"Quality":"Basic","Negated":false,"Vocabulary":"Supertype"},{"Quality":"Land","Negated":false,"Vocabulary":"CardType"}],"Zone":{"Zone":"Library"}},"Count":{"$kind":"Fixed","Value":1}}],"Reveal":false,"Placement":{"$kind":"ChangeZone","Objects":{"$kind":"ObjectSelector","Quantifier":"Those","Filter":{"Kinds":[{"Value":"Card","Vocabulary":"ObjectKind"}],"Qualifiers":[{"Quality":"Found","Negated":false,"Vocabulary":"Provenance"}]}},"To":{"Zone":"Battlefield"},"Tapped":true},"Ending":{"$kind":"Shuffle"},"Optional":false}}]""",
        // "{1}, {t}, sacrifice this token: put a +1/+1 counter on target creature. Activate only as a sorcery."
        ["Mutagen"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{1}"]},{"$kind":"TapSelf"},@SacrificeThis@],"Effect":{"$kind":"PutCounters","Objects":{"$kind":"ObjectSelector","Quantifier":"Target","Filter":{"Kinds":[{"Value":"Creature","Vocabulary":"CardType"}]},"Binding":"#1"},"Counters":{"Kind":"+1/+1","Count":{"$kind":"Fixed","Value":1}}}},@AsASorcery@]""",
        // A red and green artifact with "{t}: add {r} or {g}."
        ["Heartwood"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"TapSelf"}],"Effect":{"$kind":"AddMana","Options":[{"$kind":"ManaAmount","Symbols":["{r}"]},{"$kind":"ManaAmount","Symbols":["{g}"]}]}}]""",
        // An enchantment with "{2}, sacrifice this token: scry 1, then draw a card."
        ["Shard"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{2}"]},@SacrificeThis@],"Effect":{"$kind":"Sequence","Steps":[{"$kind":"KeywordAction","Actions":[{"Keyword":"Scry","Amount":{"$kind":"Fixed","Value":1}}]},{"$kind":"Draw","Player":@You@,"Count":{"$kind":"Fixed","Value":1}}]}}]""",
        // A land with "{t}: add {c}" and "{1}: this token becomes a 2/2 creature with all creature types until end of turn. It's still a land."
        // An artifact with indestructible and "{t}: add {c}. This mana can't be spent to cast a nonartifact spell." (the keyword is KeywordsOf's).
        ["Vibranium"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"TapSelf"}],"Effect":{"$kind":"AddMana","Options":[{"$kind":"ManaAmount","Symbols":["{c}"]}]}},{"$kind":"StaticAbility","Effect":{"$kind":"ManaRestriction","Rule":"NotFor","Uses":[{"Verb":"Cast","What":{"$kind":"ObjectSelector","Quantifier":"Any","Filter":{"Kinds":[{"Value":"Spell","Vocabulary":"ObjectKind"}],"Qualifiers":[{"Quality":"Artifact","Negated":true,"Vocabulary":"CardType"}]}}}]}}]""",
        ["Mutavault"] = """[{"$kind":"ActivatedAbility","Costs":[{"$kind":"TapSelf"}],"Effect":{"$kind":"AddMana","Options":[{"$kind":"ManaAmount","Symbols":["{c}"]}]}},{"$kind":"ActivatedAbility","Costs":[{"$kind":"PayMana","Symbols":["{1}"]}],"Effect":{"$kind":"Sequence","Steps":[{"$kind":"Animate","Objects":{"$kind":"Self"},"Power":{"$kind":"Fixed","Value":2},"Toughness":{"$kind":"Fixed","Value":2},"Types":["Creature"],"AllCreatureTypes":true,"InAddition":false,"Duration":{"$kind":"UntilPhase","Phase":{"Phase":"EndOfTurn","Next":false}},"Transforms":false},{"$kind":"StillOfKind","Kinds":["Land"]}]}}]""",

        // The roles: aura tokens with "enchant creature".
        // "Enchanted creature has base power and toughness 1/1."
        ["Cursed"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"Pump","Objects":@Enchanted@,"BaseStats":{"Power":{"$kind":"Fixed","Value":1},"Toughness":{"$kind":"Fixed","Value":1}}}}]""",
        // "Enchanted creature gets +1/+1 and has trample."
        ["Monster"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"Sequence","Steps":[@PlusOne@,{"$kind":"Pump","Objects":@Enchanted@,"Keywords":[{"Keyword":"Trample"}]}]}}]""",
        // "Enchanted creature gets +1/+1 and has ward {1}."
        ["Royal"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"Sequence","Steps":[@PlusOne@,{"$kind":"Pump","Objects":@Enchanted@,"Keywords":[{"Keyword":"Ward","Cost":{"$kind":"PayMana","Symbols":["{1}"]}}]}]}}]""",
        // "Enchanted creature gets +1/+1 and has 'whenever this creature attacks, scry 1.'"
        ["Sorcerer"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"Sequence","Steps":[@PlusOne@,{"$kind":"GrantAbility","Objects":@Enchanted@,"Ability":{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["Attacks"]},"Effect":{"$kind":"KeywordAction","Actions":[{"Keyword":"Scry","Amount":{"$kind":"Fixed","Value":1}}]}}}]}}]""",
        // "Enchanted creature gets +1/+1 for each enchantment you control."
        ["Virtuous"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"Pump","Objects":@Enchanted@,"Power":{"$kind":"Fixed","Value":1},"Toughness":{"$kind":"Fixed","Value":1},"PerEach":{"$kind":"CountOf","Of":{"$kind":"ObjectSelector","Quantifier":"All","Filter":{"Kinds":[{"Value":"Enchantment","Vocabulary":"CardType"}],"Controller":{"Player":@You@,"Relation":"Control"}}}}}}]""",
        // "Enchanted creature gets +1/+1. When this token is put into a graveyard, each opponent loses 1 life."
        ["Wicked"] = """[{"$kind":"StaticAbility","Effect":@PlusOne@},{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["IsPutIntoAGraveyardFromTheBattlefield"]},"Effect":{"$kind":"LoseLife","Player":{"$kind":"PlayerSelector","Kind":"EachOpponent"},"Amount":{"$kind":"Fixed","Value":1}}}]""",
        // "Enchanted creature has 'whenever this creature attacks, if its toughness is 3 or less, put a +1/+1 counter on it.'"
        ["YoungHero"] = """[{"$kind":"StaticAbility","Effect":{"$kind":"GrantAbility","Objects":@Enchanted@,"Ability":{"$kind":"TriggeredAbility","Trigger":{"$kind":"ObjectEvent","Subject":{"$kind":"Self"},"Events":["Attacks"]},"Effect":{"$kind":"Conditional","If":{"$kind":"CompareCount","Count":{"$kind":"CharacteristicOf","Of":{"$kind":"Self"},"Characteristic":"Toughness"},"Comparison":"LessOrEqual","Threshold":{"$kind":"Fixed","Value":3}},"Then":{"$kind":"PutCounters","Objects":{"$kind":"Self"},"Counters":{"Kind":"+1/+1","Count":{"$kind":"Fixed","Value":1}}}}}}}]""",
    };

    /// <summary>
    /// The reminder text of each activated ability, in order, so an option to activate one reads as the line rather than as
    /// the effect's kind ("Draw", "SearchLibrary").
    /// </summary>
    static readonly Dictionary<string, string[]> _texts = new()
    {
        ["Gold"] = ["Sacrifice this token: Add one mana of any color."],
        ["Blood"] = ["{1}, {T}, Discard a card, Sacrifice this token: Draw a card."],
        ["Map"] = ["{1}, {T}, Sacrifice this token: Target creature you control explores. Activate only as a sorcery."],
        ["Junk"] = ["{T}, Sacrifice this token: Exile the top card of your library. You may play that card this turn. Activate only as a sorcery."],
        ["Lander"] = ["{2}, {T}, Sacrifice this token: Search your library for a basic land card, put it onto the battlefield tapped, then shuffle."],
        ["Mutagen"] = ["{1}, {T}, Sacrifice this token: Put a +1/+1 counter on target creature. Activate only as a sorcery."],
        ["Heartwood"] = ["{T}: Add {R} or {G}."],
        ["Vibranium"] = ["{T}: Add {C}. This mana can't be spent to cast a nonartifact spell."],
        ["Shard"] = ["{2}, Sacrifice this token: Scry 1, then draw a card."],
        ["Mutavault"] = ["{T}: Add {C}.", "{1}: This token becomes a 2/2 creature with all creature types until end of turn. It's still a land."],
    };

    static readonly Dictionary<string, ImmutableList<Ability>> _abilities = [];

    /// <summary>The token's abilities, or null for a name this table doesn't have.</summary>
    public static ImmutableList<Ability> Abilities(string predefined)
    {
        if (predefined is null || !_rules.TryGetValue(predefined, out var json))
            return null;
        lock (_abilities)
        {
            if (!_abilities.TryGetValue(predefined, out var abilities))
            {
                _abilities[predefined] = abilities = InsteadRewrite.Rewrite(IrJson.Deserialize<List<Ability>>(Whole(json))).ToImmutableList();
                if (_texts.TryGetValue(predefined, out var texts))
                    foreach (var (ability, text) in abilities.OfType<ActivatedAbility>().Zip(texts))
                        Interpreter.AbilityText.AddOrUpdate(ability.Effect, text);
            }
            return abilities;
        }
    }

    /// <summary>The rules with the parts they share written out.</summary>
    static string Whole(string json) =>
        json.Replace("@PlusOne@", PlusOne).Replace("@Enchanted@", Enchanted).Replace("@SacrificeThis@", SacrificeThis).Replace("@AsASorcery@", AsASorcery).Replace("@You@", You);

    /// <summary>The names this table gives rules to.</summary>
    public static IEnumerable<string> Names => _rules.Keys;

    /// <summary>The token's name as printed: "Young Hero".</summary>
    public static string NameOf(string predefined) => predefined == "YoungHero" ? "Young Hero" : predefined;

    /// <summary>The colors of a token that is defined with some: heartwood is red and green.</summary>
    public static ImmutableHashSet<Color> ColorsOf(string predefined) => predefined == "Heartwood" ? [Color.Red, Color.Green] : [];
}

using System.Text.RegularExpressions;
namespace MTGRulesIR.Lowering;

/// <summary>Lowers whole documents: each line's top-level glyphs to abilities, classified by the card's types where the glyph alone doesn't say what frame it is.</summary>
public sealed class CorpusLowering
{
    /// <summary>Parentheses that aren't reminder text: "costs {u} (or {1}) less to cast".</summary>
    static readonly Regex _aside = new(@"\(or |\)(?= [a-z{])", RegexOptions.IgnoreCase);

    readonly Lowerer _lowerer;
    readonly LineOverrides _overrides;

    /// <param name="overrides">Hand-written IR for literal-matched lines (see <see cref="LineOverrides"/>); the shipped set when null.</param>
    public CorpusLowering(Lowerer lowerer = null, LineOverrides overrides = null)
    {
        _lowerer = lowerer ?? new Lowerer();
        _overrides = overrides ?? LineOverrides.Default;
    }

    public Lowerer Lowerer => _lowerer;

    public LineOverrides Overrides => _overrides;

    public CardRules Lower(ProcessedDocument document) =>
        LowerWithOrigins(document).Rules;

    /// <summary>
    /// <paramref name="document"/> lowered, with where in each line's text each node came from, for the nodes whose
    /// source is known: the ones a glyph lowered to, and the line's roots.
    /// </summary>
    public (CardRules Rules, IReadOnlyList<LineOrigins> Origins) LowerWithOrigins(ProcessedDocument document)
    {
        var types = (document.Document as MTGGlyphs.Data.Card)?.Types ?? "";
        List<LineRules> lines = [];
        List<LineOrigins> origins = [];

        foreach (var line in document.Lines)
        {
            var (rules, lineOrigins) = LowerLineWithOrigins(document.Document, types, line);
            lines.Add(rules);
            origins.Add(lineOrigins);
        }

        return (new CardRules(document.Document.Name, types, XNotZero.SaidOfEachMode(lines), InfoOf(document.Document as MTGGlyphs.Data.Card)), origins);
    }

    static CardInfo InfoOf(MTGGlyphs.Data.Card card) =>
        card is null ? null : new CardInfo(
            card.ManaCost,
            card.Supertypes,
            card.Subtypes,
            card.Power,
            card.Toughness,
            card.Loyalty,
            string.IsNullOrEmpty(card.Keywords) ? null : card.Keywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            string.IsNullOrEmpty(card.Colors) ? null : card.Colors,
            string.IsNullOrEmpty(card.Defense) ? null : card.Defense);

    public LineRules LowerLine(IDocument document, string types, ProcessedLine line) =>
        LowerLineWithOrigins(document, types, line).Rules;

    /// <summary><paramref name="ability"/> with <paramref name="next"/> done after its effect, for the abilities that have one; null for any other.</summary>
    static readonly System.Text.RegularExpressions.Regex _opensWithWhen = new(@"^(?:[^—]*— )?(?:when|whenever) ", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>A line opening "when/whenever …, a, then b" read as a delayed trigger for a followed by b: the trigger with both.</summary>
    static Ability TriggerSplitByThen(Ability ability, string text) => ability switch
    {
        EffectLine { Effect: Sequence { Steps: [Delayed { When: not PhaseEvent and { } when, Effect: { } first }, ..] } split }
            when _opensWithWhen.IsMatch(text ?? "") => new TriggeredAbility(when, new Sequence([first, .. split.Steps.Skip(1)])),
        // "Whenever you sacrifice a food, target creature you control gets +x/+x …, where x is …": the "where x is" around the trigger.
        EffectLine { Effect: LetVariable { Effect: Delayed { When: not PhaseEvent and { } letWhen, Effect: { } letEffect } } let }
            when _opensWithWhen.IsMatch(text ?? "") => new TriggeredAbility(letWhen, let with { Effect = letEffect }),
        EffectLine { Effect: Delayed { When: not PhaseEvent and { } onlyWhen, Effect: { } onlyEffect } }
            when _opensWithWhen.IsMatch(text ?? "") => new TriggeredAbility(onlyWhen, onlyEffect),
        FlavorAbility flavor => flavor with { Ability = TriggerSplitByThen(flavor.Ability, text) },
        LabeledAbility labeled => labeled with { Ability = TriggerSplitByThen(labeled.Ability, text) },
        _ => ability,
    };

    /// <summary>Lines Commander-only from their first words (see the line's lowering).</summary>
    static readonly System.Text.RegularExpressions.Regex _commanderOnlyLine = new(
        @"^(?:commander creatures you own |(?:when|whenever) (?:your commander|you cast your commander|you attack with your commander)\b|lieutenant [—-] |when you cast this spell, copy it for each time you've cast your commander\b|when you cast this spell while you control your commander, copy this spell|.*: when you next cast .* copy it for each time you've cast your commander from the command zone this game)",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Lines that can never do anything where no one has a commander, whatever else happens: abilities of commanders ("commanders you control have
    /// ward {2}"), triggers on them or on a command zone that holds no card, conditions on controlling one, and activated abilities that need one to be activated
    /// ("activate only if you control your commander", "target commander", War Room's life "equal to the number of colors in your
    /// commanders' color identity": the rulings say it can't be paid without one). A line that still does part of what it says isn't here: Command
    /// Beacon can be sacrificed for nothing.
    /// </summary>
    static readonly System.Text.RegularExpressions.Regex _nothingWithoutCommander = new(
        @"^(?:[a-z' ]+ [—-] )?(?:(?:during your turn, )?commanders you control have |commander creatures you control (?:get|have) |commander spells you cast have |equip commander "
        + @"|whenever a commander (?:you control|an opponent controls) |spells your opponents cast that target one or more commanders you control cost "
        + @"|if [^,.]+ is your commander, choose a color before the game begins|as long as you control your commander, |this creature gets \S+ as long as you control a commander"
        + @"|at the beginning of your upkeep, if (?:[^,.]+ is in the command zone|you control a commander), "
        + @"|whe(?:n|never) this creature (?:enters|deals combat damage to a player), you may (?:put a commander you own|cast your commander) from the command zone"
        + @"|rather than pay \{2\} for each previous time you've cast this spell from the command zone|you may cast this spell as though it had flash if it targets a commander"
        + @"|(?:\{[^}]+\})+: put [^.:]+ onto the battlefield from the command zone|[^:]+: (?:return |choose )?target commander\b|[^:]+: [^:]+ activate only if you control your commander"
        + @"|[^:]+, pay life equal to the number of colors in your commanders' color identity: "
        + @"|(?:instant and sorcery spells you cast cost|when [^,.]+ enters, create|whenever [^,.]+ attacks, pirates you control get) [^.]+ for each time you've cast a commander from the command zone this game)",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>The keywords that are something done ("scry 1", "investigate") and not something a card has.</summary>
    internal static readonly HashSet<string> _keywordActions =
        ["Scry", "Surveil", "Investigate", "Proliferate", "Fateseal", "Populate", "Bolster", "Explore", "Adapt", "Learn", "Clash", "Incubate", "Earthbend", "Support", "Amass", "Empower", "Venture", "Discover", "ManifestDread", "TheRingTemptsYou", "TimeTravel", "BecomeTheMonarch", "TakeTheInitiative"];

    static Ability Continue(Ability ability, Effect next)
    {
        static Effect Then(Effect first, Effect then) =>
            first is Sequence sequence ? new Sequence([.. sequence.Steps, then]) : new Sequence([first, then]);

        // "{x}, {t}: draw a card. x is the number of cards in an opponent's hand.": the definition scopes the ability before it.
        if (next is LetVariable { Effect: null } definition)
            return ability switch
            {
                TriggeredAbility triggered => triggered with { Effect = new LetVariable(triggered.Effect, definition.Name, definition.Definition) },
                ActivatedAbility activated => activated with { Effect = new LetVariable(activated.Effect, definition.Name, OfTheExiledCard(activated.Effect, definition.Definition)) },
                LoyaltyAbility loyalty => loyalty with { Effect = new LetVariable(loyalty.Effect, definition.Name, definition.Definition) },
                SpellAbility spell => spell with { Effect = new LetVariable(spell.Effect, definition.Name, definition.Definition) },
                _ => null,
            };

        return ability switch
        {
            TriggeredAbility triggered => triggered with { Effect = Then(triggered.Effect, next) },
            ActivatedAbility activated => activated with { Effect = Then(activated.Effect, next) },
            LoyaltyAbility loyalty => loyalty with { Effect = Then(loyalty.Effect, next) },
            ChapterAbility chapter => chapter with { Effect = Then(chapter.Effect, next) },
            // "If damage would be dealt to this creature, prevent that damage. Remove a +1/+1 counter from it."
            ReplacementAbility { Effect: Replacement replacement } => new ReplacementAbility(replacement with { Instead = Then(replacement.Instead, next) }),
            LabeledAbility labeled when Continue(labeled.Ability, next) is { } inner => labeled with { Ability = inner },
            FlavorAbility flavor when Continue(flavor.Ability, next) is { } inner => flavor with { Ability = inner },
            _ => null,
        };
    }

    /// <summary>
    /// "{x}, {t}: create a token that's a copy of the exiled card. x is the mana value of that card.": a cost is paid before the ability has done
    /// anything, so "that card" is the exiled card the ability speaks of and not one it was done to.
    /// </summary>
    static Quantity OfTheExiledCard(Effect effect, Quantity definition) =>
        definition is CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null, Controller: null } } } of
            && NodeWalker.Nodes(effect).OfType<ObjectSelector>().FirstOrDefault(x => x.Filter?.With is [Related { Relation: Relation.ExiledWith }]) is { } exiled
            ? of with { Of = exiled } : definition;

    /// <summary>The abilities a hand-written line gives, as the lowering takes them.</summary>
    static List<Ability> AsWritten(IReadOnlyList<Ability> written, string text) =>
        // A written line's "whenever …, if …" is an intervening if as a lowered one's is.
        XNotZero.Restore(ClosingIf.Restore(CastNotPlay.Restore(NeverUntaps.Restore(DoneOnce.Restore(InterveningIf.Restore(QuotedLimits.Restore(WhoSearches.Restore(written.ToList(), text), text), text), text), text), text), text), text);

    /// <summary>
    /// A lowered line with a hand-written one in its place, as lowering the card again with that override would give it: for trying
    /// overrides on an already lowered corpus, without reading the card's text.
    /// </summary>
    public static LineRules Overridden(LineRules line, LineOverride written)
    {
        var abilities = AsWritten(written.Abilities, line.Text);
        return line with
        {
            Abilities = abilities, Opaque = abilities.SelectMany(OpaqueNodes.In).Select(x => x.Glyph).ToList(), Open = abilities.SelectMany(OpenSlots.In).ToList(),
            Reminders = line.Text?.Contains('(') == true ? [] : null,
        };
    }

    /// <summary>
    /// <paramref name="line"/> as lowering it in the words of its card-specific glyph gives it (<see cref="G.ICardSpecific.Reads"/>). The nodes come
    /// from those words and not from the line's own, so no origins are given.
    /// </summary>
    (LineRules Rules, LineOrigins Origins) LowerReworded(IDocument document, string types, ProcessedLine line, string reworded)
    {
        var card = document as MTGGlyphs.Data.Card;
        var again = ProcessedLine.GetAll(new MTGGlyphs.Data.Card { Name = document.Name, Text = reworded, Types = types, Subtypes = card?.Subtypes }, Glyphotype.StaticRegistry.GlyphGrammar.Default).Single();
        var (rules, origins) = LowerLineWithOrigins(document, types, again, reworded: true);
        // (What the other words leave out: PaidBeforehand.)
        return (rules with { Line = line.SourceText.LineIndex, Text = line.SourceText.FormattedText, Abilities = PaidBeforehand.Restore([.. rules.Abilities], line.SourceText.FormattedText) }, new LineOrigins(new Dictionary<IrNode, Glyphotype.Lowering.SourceSpan>(), origins.UnboundReferences));
    }

    (LineRules Rules, LineOrigins Origins) LowerLineWithOrigins(IDocument document, string types, ProcessedLine line, bool reworded = false)
    {
        var ctx = new LoweringContext(document, line);
        List<Ability> abilities = [];
        List<bool> reminders = [];

        foreach (var unit in line.Glyphs)
            switch (unit)
            {
                case ClauseBreak:
                    continue;

                // "(Then exile this card. You may cast the creature later from exile.)", "(for example, …)": text in a reminder's parentheses
                // that nothing matched only says again what the line and the rules say, and mustn't stand between two sentences that go together.
                case UnmatchedString unmatched when ctx.InParentheses(unmatched) || unmatched.CaptureValue?.TrimStart().StartsWith('(') == true:
                    continue;

                case UnmatchedString unmatched:
                    var unlowered = new OpaqueAbility(unmatched.CaptureValue, "Unmatched");
                    ctx.Record(unlowered, unmatched);
                    abilities.Add(unlowered);
                    reminders.Add(false);
                    continue;

                case Glyph glyph:
                    if (_lowerer.Lower(glyph, ctx) is { } node)
                    {
                        var ability = _lowerer.AsAbility(node, ctx, glyph);
                        var reminder = ctx.InParentheses(glyph);
                        // "Whenever …, you may discard a card. If you do, draw a card." The sentences after an ability's
                        // first continue its effect, on the same side of any reminder parenthesis.
                        // ("Whenever you attack with one or more zombies, draw that many cards, then discard that many cards. You
                        // gain that much life": the first sentence put back together as one trigger before the next goes on from it.)
                        if (ability is EffectLine && abilities.Count == 1 && reminders[0] == reminder)
                            abilities[0] = TriggerSplitByThen(abilities[0], line.SourceText.FormattedText);
                        if (ability is EffectLine continued && abilities.Count > 0 && reminders[^1] == reminder && Continue(abilities[^1], continued.Effect) is { } merged)
                        {
                            ctx.Record(merged, glyph);
                            abilities[^1] = merged;
                            continue;
                        }
                        // "Whenever {this} attacks, add x mana …. Spend this mana only to cast spells. Until end of turn, you don't lose this mana …"
                        // (Klauth, Unrivaled Ancient; Karn, Legacy Reforged): what is said of the mana between belongs to the trigger as well.
                        if (ability is EffectLine { Effect: ManaDoesntEmpty lasts } && abilities is [.., TriggeredAbility makes, StaticAbility { Effect: ManaRestriction only, While: null }]
                            && reminders[^1] == reminder && reminders[^2] == reminder && Continue(Continue(makes, only), lasts) is { } kept)
                        {
                            ctx.Record(kept, glyph);
                            abilities.RemoveAt(abilities.Count - 1);
                            reminders.RemoveAt(reminders.Count - 1);
                            abilities[^1] = kept;
                            continue;
                        }
                        // On an instant or sorcery the sentence reads as a spell's: after an ability on its line it continues that
                        // ability all the same (Geistblast's "{2}{u}, exile this card from your graveyard: copy target instant or
                        // sorcery spell you control. You may choose new targets for the copy" asked about a copy as it resolved).
                        if (ability is SpellAbility sentence && abilities.Count > 0 && reminders[^1] == reminder
                            && (abilities[^1] is LabeledAbility labeledBefore ? labeledBefore.Ability : abilities[^1]) is ActivatedAbility or TriggeredAbility or LoyaltyAbility && Continue(abilities[^1], sentence.Effect) is { } spellCarried)
                        {
                            ctx.Record(spellCarried, glyph);
                            abilities[^1] = spellCarried;
                            continue;
                        }
                        // "{2}{u}, sacrifice this case: put four +1/+1 counters on target noncreature artifact. It becomes a 0/0
                        // bird creature with flying in addition to its other types": what the next sentence makes of a thing
                        // the ability named is one of its steps, not a static ability of the card.
                        if (ability is StaticAbility { While: null } said
                            // ("It becomes a legendary spider hero in addition to its other types" is two such changes.)
                            && ((said.Effect is Sequence { Steps: [var first, .., BecomesAspect] } ? first : said.Effect) switch { Animate animate => animate.Objects, BecomesAspect becomes => becomes.Objects, Pump pump => pump.Objects, _ => null }) is Reference named
                            && (named.Binding is not null || named.Text?.StartsWith("that ", StringComparison.Ordinal) == true) && !reminder && abilities.Count > 0 && reminders[^1] == reminder && Continue(abilities[^1], said.Effect) is { } made)
                        {
                            ctx.Record(made, glyph);
                            abilities[^1] = made;
                            continue;
                        }
                        // "Whenever …, put a +1/+1 counter on this creature. Scry 1.", "• Draw a card. Empower Jace 2.": a keyword
                        // action after the first sentence of a permanent's ability or of a mode is one of its steps. (After a
                        // spell's sentence it stays a line of its own, which is carried out as the spell's in its place.)
                        if (ability is KeywordLine { Keywords: { Count: > 0 } actions } && actions.All(x => _keywordActions.Contains(x.Keyword)) && abilities.Count > 0 && reminders[^1] == reminder && !reminder
                            && (abilities[^1] is Mode mode ? mode with { Effect = new Sequence([.. mode.Effect is Sequence steps ? steps.Steps : [mode.Effect], new KeywordAction(actions)]) }
                                : Continue(abilities[^1], new KeywordAction(actions))) is { } acted)
                        {
                            ctx.Record(acted, glyph);
                            abilities[^1] = acted;
                            continue;
                        }
                        // "Flip a coin. When you win the flip, copy that spell." "Regenerate it. When it regenerates this way, …"
                        // A "when" on what the ability before it just did is part of that ability, not a state trigger.
                        if (ability is TriggeredAbility { Trigger: ConditionEvent { Condition: OutcomeCondition or WasAffectedThisWay } reflexive, If: null } whenDone
                            && abilities.Count > 0 && reminders[^1] == reminder && Continue(abilities[^1],
                                // ("When it connives this way, return up to one target nonland permanent to its owner's hand" (Psychic Pickpocket): a trigger of its own, its target chosen once it has.)
                                reflexive.Condition is WasAffectedThisWay { Action: "Connives" or "Exiled" } && NodeWalker.Nodes(whenDone.Effect).Any(x => x is ObjectSelector { Quantifier: Quantifier.Target })
                                    ? new WhenDone(new PlayerSelector(PlayerKind.You), whenDone.Effect, reflexive.Condition) : new Conditional(reflexive.Condition, whenDone.Effect)) is { } joined)
                        {
                            ctx.Record(joined, glyph);
                            abilities[^1] = joined;
                            continue;
                        }
                        // "Whenever …, exile up to one target nonland permanent. For as long as that card remains exiled, its owner
                        // may cast it": the permission is the ability's last step, held while the card stays exiled.
                        if (ability is StaticAbility { While: Did { Effect: Remains { State: "Exiled" } } held, Effect: Optional { Effect: PlayCard } or PlayCard } permitted
                            && abilities.Count > 0 && reminders[^1] == reminder && !reminder && abilities[^1] is ActivatedAbility or TriggeredAbility or LoyaltyAbility
                            && Continue(abilities[^1], new Lasting(permitted.Effect, new While(held))) is { } held2)
                        {
                            ctx.Record(held2, glyph);
                            abilities[^1] = held2;
                            continue;
                        }
                        // "Create a … token. It has '…'", "tap target creature. It doesn't untap during its controller's next
                        // untap step", "… at the beginning of the next end step, sacrifice it": sentences about what the ability
                        // before them did are its steps, not abilities of the card's own (Continuations).
                        if (abilities.Count > 0 && reminders[^1] == reminder && !reminder
                            && (ability is StaticAbility { While: null } stated ? Continuations.Stated(abilities[^1], stated.Effect, ctx.TextOf(glyph), Continue)
                                : Continuations.Later(abilities[^1], ability, ctx.TextOf(glyph), Continue)) is { } carried)
                        {
                            ctx.Record(carried, glyph);
                            abilities[^1] = carried;
                            continue;
                        }
                        ctx.Record(ability, glyph);
                        // A sentence of several abilities (AbilityGroup): each one in its turn.
                        foreach (var each in ability switch
                        {
                            AbilityGroup group => group.Abilities,
                            // Under a word of its own ("pray — once during each of your turns, …"): the first ability has it.
                            FlavorAbility { Ability: AbilityGroup { Abilities: { Count: > 1 } several } } flavored => [flavored with { Ability = several[0] }, .. several.Skip(1)],
                            LabeledAbility { Ability: AbilityGroup { Abilities: { Count: > 1 } many } } labeled => [labeled with { Ability = many[0] }, .. many.Skip(1)],
                            _ => [ability],
                        })
                        {
                            abilities.Add(each);
                            reminders.Add(reminder);
                        }
                    }
                    continue;
            }

        // A clause that says in what other words it can be read. (Once: the other words are no card's own clause.)
        if (!reworded && ctx.Reworded() is { } otherwise && !_overrides.TryGet(document.Name, line.SourceText.FormattedText, out _))
            return LowerReworded(document, types, line, otherwise);

        // "Create a royal role token attached to … (… enchanted creature gets +1/+1 and has ward {1}.)", "create a blood
        // token. (it's an artifact with …)": the reminder after a token known by its name states the token's rules,
        // which the engine has, and is no ability of the card that makes it.
        for (var i = abilities.Count - 1; i > 0; i--)
            if (reminders[i] && abilities.Take(i).Where((_, at) => !reminders[at]).Any(made => NodeWalker.Nodes(made).OfType<TokenSpec>().Any(token => token.Predefined is not null)))
            {
                abilities.RemoveAt(i);
                reminders.RemoveAt(i);
            }
        // "Auras, equipment, and modified creatures you control gain hexproof", "exile this, all creatures, and …" (StrandedNouns).
        abilities = StrandedNouns.Restore(abilities, line.SourceText.FormattedText, document.Name);
        // "Tap target creature. It doesn't untap …": a sentence about what the ability before it targeted is that ability's (BoundStatics).
        GrantedEscape.Restore(abilities, reminders);
        BoundStatics.Restore(abilities, reminders);
        // "Whenever you attack, draw a card, then discard a card": the "then" split the trigger's effect, leaving a delayed
        // trigger for the first step and the rest done at once. All of it is the trigger's.
        abilities = abilities.Select(x => TriggerSplitByThen(x, line.SourceText.FormattedText)).ToList();
        abilities = SelfReferenceRepair.RepairLine(abilities.Select(SelfReferenceRepair.Repair).ToList());
        abilities = SelfReferenceRepair.NamedSelf(abilities, document.Name);
        // "Exile the top card … and put a fetch counter on each of them" (OnEachOfThem).
        abilities = OnEachOfThem.Restore(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.Pronouns(abilities);
        abilities = SelfReferenceRepair.DamageToIt(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.SharedSubject(abilities, line.SourceText.FormattedText);
        // "Cleric, rogue, warrior, and wizard spells", "an enchantment creature or legendary creature" (TypeLists).
        abilities = TypeLists.Restore(abilities, line.SourceText.FormattedText);
        // "If you control a black permanent, destroy the creature instead": the target (PassingMentions).
        abilities = PassingMentions.Restore(abilities, line.SourceText.FormattedText);
        // "Except it's 1/1 and has toxic 1", "a card of an opponent's choice" (CopyExceptions).
        abilities = CopyExceptions.Restore(abilities, line.SourceText.FormattedText);
        // "A 1/1 white Spirit in addition to its other types": no other color (OtherTypesOnly).
        abilities = OtherTypesOnly.Restore(abilities, line.SourceText.FormattedText);
        // "Equipped creature has …, is …, and can't …" (SharedHost).
        abilities = SharedHost.Restore(abilities, line.SourceText.FormattedText);
        // "It gets +3/+1 instead as long as …": the first of the two only while that isn't so (InsteadWhile).
        abilities = InsteadWhile.Restore(abilities);
        // "The emerge cost is equal to its mana cost": the granted keyword's (KeywordCosts).
        abilities = KeywordCosts.Restore(abilities, reminders);
        // "X can't be greater than the amount of life you gained this turn": the payment's (BoundedPayment).
        abilities = BoundedPayment.Restore(abilities);
        // "… equal to the difference": between what the condition compares (Differences).
        abilities = Differences.Restore(abilities);
        // "An emblem with '…, it gains haste until end of turn and you draw two cards'": the emblem's to do (QuotedSteps). Before the
        // sentences after it, which would come first in the ability otherwise ("draw a card, then discard a card. That player loses …").
        abilities = SelfReferenceRepair.GrantedTail(QuotedSteps.Restore(abilities, line.SourceText.FormattedText), line.SourceText.FormattedText);
        // "Have '…. This ability triggers only once each turn'": the given ability's own (QuotedTail).
        abilities = QuotedTail.Restore(abilities, line.SourceText.FormattedText);
        // "Target creature gains '… draw that many cards'": you draw, not the creature (QuotedSteps.Yours).
        abilities = QuotedSteps.Yours(abilities);
        // "It has 'whenever …, draw a card'": you draw it, and not the creature (UnsaidSubjects).
        abilities = UnsaidSubjects.Restore(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.GranterSelf(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.ThatPlayerAdds(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.TargetPlayerAdds(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.UnlessTheyPay(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.EitherSubtype(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.UntilNextPhasePlay(abilities, line.SourceText.FormattedText);
        abilities = SelfReferenceRepair.ControlledReference(abilities);
        abilities = SelfReferenceRepair.ConditionSubject(abilities);
        abilities = SelfReferenceRepair.WhatItIs(abilities);
        abilities = SelfReferenceRepair.PaidWithLife(abilities);
        abilities = SelfReferenceRepair.ChosenAnyTarget(abilities);
        abilities = SelfReferenceRepair.KeywordsOfWhatWasNamed(abilities);
        // A number past twenty is one token with no value; the line's text says which it was (LargerNumbers).
        abilities = LargerNumbers.Restore(abilities, line.SourceText.FormattedText);
        // "Would be put into your graveyard": whose graveyard, which the event doesn't keep (GraveyardOwners).
        abilities = GraveyardOwners.Restore(abilities, line.SourceText.FormattedText);
        abilities = WhichKicker.Restore(abilities, line.SourceText.FormattedText);
        // "Whenever you activate an ability, if it isn't a mana ability, …": said of the trigger's abilities (ManaAbilityCondition).
        abilities = ManaAbilityCondition.Restore(abilities);
        // "For each color, return up to one target card of that color": five targets (ForEachColor).
        abilities = ForEachColor.Restore(abilities);
        // "Round up each time": every half in the line (HalfRounding).
        abilities = HalfRounding.Restore(abilities, line.SourceText.FormattedText);
        // "The second player" after "chooses target player": the one targeted (SecondPlayer).
        abilities = SecondPlayer.Restore(abilities);
        // "… has '{t}: … activate only as a sorcery.'": the limit goes with the quoted ability (QuotedLimits).
        abilities = QuotedLimits.Restore(abilities, line.SourceText.FormattedText);
        // "Create two Devil tokens. They have '…'": the quoted ability goes on the tokens (TokenAbilities).
        // "It deals 3 damage instead": the card, not the creature it deals damage to (DamageSourceIt).
        abilities = DamageSourceIt.Restore(abilities, line.SourceText.FormattedText);
        // "Another target creature blocks it this turn": the creature targeted before, not the card (BlocksWhom).
        abilities = BlocksWhom.Restore(abilities, line.SourceText.FormattedText);
        // "Blocks a creature, destroy both creatures" (BothOfThem). "When excess damage is dealt … this way" in a spell (WhenThisWay).
        abilities = WhenThisWay.Restore(BothOfThem.Restore(abilities, line.SourceText.FormattedText));
        // "That player reveals …, then draws a card": the player, not you (SharedSubject).
        abilities = SharedSubject.Restore(abilities, line.SourceText.FormattedText);
        // "If it was a creature": as it last was (PastTenseKind).
        abilities = PastTenseKind.Restore(abilities, line.SourceText.FormattedText);
        abilities = TokenAbilities.Restore(abilities, line.SourceText.FormattedText);
        // "Except they're 3/3 dragon creatures in addition to their other types, and they have flying":
        // even when parsed as separate steps, both changes belong to the tokens' copiable values.
        if (line.SourceText.FormattedText.Contains("except they're", StringComparison.OrdinalIgnoreCase)
            && line.SourceText.FormattedText.Contains("and they have", StringComparison.OrdinalIgnoreCase))
            abilities = abilities.Select(a => (Ability)SelfReferenceRepair.Rewrite(a, node =>
                node is Sequence { Steps: [
                    CreateTokens { Token: TokenCopy { Exceptions: null } copy } create,
                    Animate { Objects: ObjectSelector { Quantifier: Quantifier.Those }, InAddition: true, Duration: null } animate,
                    Pump { Objects: Self, Keywords.Count: > 0, Duration: null } pump] }
                    ? create with { Token = copy with { Exceptions = [animate with { Objects = new Reference(null, "it") },
                        pump with { Objects = new Reference(null, "it") }] } }
                    : node)).ToList();
        // "A token with '… . If you can't, …'": the quote's later sentences go on the token's ability (TokenAbilities.RestoreTail).
        abilities = TokenAbilities.RestoreTail(abilities, line.SourceText.FormattedText);
        // "Create a token. Put a +1/+1 counter on it": the token, not this card, which the rest of the line never names (ItIsTheOther).
        abilities = ItIsTheOther.Restore(abilities, line.SourceText.FormattedText, document.Name);
        // "Exile the top card of your library. If it's a land card, …": that card, not what the trigger is about (WhatWasMade).
        abilities = WhatWasMade.Restore(abilities, line.SourceText.FormattedText);
        // "Search target player's library", "… where X is …, put them onto the battlefield, then shuffle" (WhoSearches).
        abilities = WhoSearches.Whole(WhoSearches.Restore(abilities, line.SourceText.FormattedText), line.SourceText.FormattedText);
        // "A creature card with greater mana value": than the one exiled before (ComparedWithWhat).
        abilities = ComparedWithWhat.Restore(abilities);
        // "All other cards revealed this way": the rest (RevealedRest).
        abilities = RevealedRest.Restore(abilities);
        // "Otherwise, you lose that much life" (OtherwiseThatMuch).
        abilities = OtherwiseThatMuch.Restore(abilities);
        // "They put it onto the battlefield", "its controller reveals …, puts that card onto the battlefield": them, not you (TheyPut).
        abilities = TheyPut.Restore(abilities, line.SourceText.FormattedText);
        // "Flip a coin at end of combat. If you lose the flip, …": asked when the coin is flipped (AskedLater).
        abilities = AskedLater.Restore(abilities, line.SourceText.FormattedText);
        // "That creature" tied to an artifact, "it" tied to a player (ReferenceKinds).
        abilities = ReferenceKinds.Restore(abilities);
        // "One of those cards … if it has the same name as a permanent", "it enters tapped and attacking": asked of the card picked (AskedOfThePick).
        abilities = AskedOfThePick.Restore(abilities);
        // "This effect reduces only the amount of colored mana you pay" (ReductionLimits).
        abilities = ReductionLimits.Restore(abilities, line.SourceText.FormattedText);
        // "Sacrifice another creature or an artifact": one of either (EitherOne). "If you control an artifact and an enchantment": one of each (OneOfEach).
        abilities = OneOfEach.Restore(EitherOne.Restore(abilities));
        // "Until end of turn, target creature gets …, gains …, and becomes …" (SharedUntil).
        abilities = SharedUntil.Restore(abilities, line.SourceText.FormattedText);
        // A card's own name in what it gives a token (NamedInTokens). "A creature or basic land card" (KindOrNarrowerKind).
        abilities = KindOrNarrowerKind.Restore(NamedInTokens.Restore(abilities, document.Name), line.SourceText.FormattedText);
        // "Each Spider and legendary creature you control": one or the other (EachOfEither).
        abilities = EachOfEither.Restore(abilities, line.SourceText.FormattedText);
        // "At the beginning of the upkeep of enchanted creature's controller, …, untap that creature" (EnchantedOnes).
        abilities = EnchantedOnes.Restore(abilities);
        // "Unless they pay …", "unless any player pays …": who is asked (WhoPays).
        abilities = WhoPays.Restore(abilities, line.SourceText.FormattedText);
        // "Unless you sacrifice three creatures, pay 3 life, and have target opponent draw three cards": all of it (WholePrice).
        abilities = WholePrice.Restore(abilities, line.SourceText.FormattedText);
        // "Firebending X, where X is …", "you get twice that many {E} instead" (StatedAmounts).
        abilities = StatedAmounts.Restore(abilities, line.SourceText.FormattedText);
        // "The player or planeswalker it's attacking" (WhatItAttacks).
        abilities = WhatItAttacks.Restore(abilities, line.SourceText.FormattedText);
        // "Whenever …, if …": the condition is the trigger's, not the effect's (InterveningIf).
        abilities = InterveningIf.Restore(abilities, line.SourceText.FormattedText);
        // "X can't be 0": a limit of the ability or the spell (XNotZero).
        abilities = XNotZero.Restore(abilities, line.SourceText.FormattedText);
        // "Do this only once each turn": a limit on doing it, not on triggering (DoneOnce).
        abilities = DoneOnce.Restore(abilities, line.SourceText.FormattedText);
        // "Tap all … or untap all …": one of the two is done (OneDeedOrAnother).
        abilities = OneDeedOrAnother.Restore(abilities);
        // "This aura from its owner's graveyard" (ItsOwnOwner).
        abilities = ItsOwnOwner.Restore(abilities);
        // "Draw a card if you control a Demon": asked as the ability resolves only (ClosingIf).
        abilities = ClosingIf.Restore(abilities, line.SourceText.FormattedText);
        // "Sorin deals 13 damage" on Sorin the Mirthless: this planeswalker (OwnFirstName).
        abilities = OwnFirstName.Restore(abilities, document.Name);
        // "You may cast that card": not a land (CastNotPlay).
        abilities = CastNotPlay.Restore(abilities, line.SourceText.FormattedText);
        // "Can't become untapped": not by an effect either (NeverUntaps).
        abilities = NeverUntaps.Restore(abilities, line.SourceText.FormattedText);
        // "Search for up to X …, where X is the number of lands you control, put them …": the cards found (OnlyMentioned).
        abilities = OnlyMentioned.Restore(abilities, line.SourceText.FormattedText);
        // "Each player chooses six lands they control. Destroy all other permanents": than those chosen (OthersThanTheChosen).
        abilities = OthersThanTheChosen.Restore(abilities, line.SourceText.FormattedText);
        // A line written by hand replaces whatever the grammar's literal gave; it is checked for closure like any other.
        // Which abilities came from reminder text (the passes above change no ability's place).
        var fromReminders = reminders.Select((reminder, at) => (reminder, at)).Where(x => x.reminder).Select(x => x.at).ToList();
        // "When you play a card this way, …", "whenever you attack this turn, …": set up by the ability before it (SetUpLater).
        abilities = SetUpLater.Restore(abilities, merge: fromReminders.Count == 0);
        // "When that creature dies this turn, you gain 3 life. Target creature you control fights that creature" (AfterItIsSetUp).
        abilities = AfterItIsSetUp.Restore(abilities, line.SourceText.FormattedText);
        // "The token enters tapped and attacking": the one just made, not every token from then on (HowTheTokenEnters).
        abilities = HowTheTokenEnters.Restore(abilities, merge: fromReminders.Count == 0);
        // "If you do, create a token. It gains haste. Exile it …": said under the same "if" (UnderTheSameIf).
        abilities = UnderTheSameIf.Restore(abilities, merge: fromReminders.Count == 0);
        // "Each opponent attacking that player does the same" (DoTheSame). "… as it resolves. If you do, …" (AsItResolves).
        abilities = TargetWorthWhatIsPaid.Restore(AsItResolves.Restore(DoTheSame.Restore(abilities)));
        // "For each player, choose friend or foe. Each friend …. Each foe …" (FriendsAndFoes).
        abilities = FriendsAndFoes.Restore(abilities);
        // "… if a creature you control has flying. The same is true for first strike, …" (SameForKeywords).
        abilities = SameForKeywords.Restore(abilities);
        // "The new target must be a player" (NewTargets).
        if (fromReminders.Count == 0)
            abilities = NewTargets.Restore(abilities);
        // Whom an attack is on, where a counter goes, how a permanent enters: words given to the wrong part of the sentence (SaidInTheSameBreath).
        abilities = SaidInTheSameBreath.Restore(abilities, line.SourceText.FormattedText);
        // "You may search …, then shuffle", "…, where X is …": said of the whole sentence (SaidOfTheWhole).
        abilities = SaidOfTheWhole.Restore(abilities);
        // "If X is 2 or less, it enters tapped", "otherwise, it enters with three …", "exile the tokens at …" (AlsoAsItEnters).
        abilities = AlsoAsItEnters.Restore(abilities, merge: fromReminders.Count == 0);
        // "Put a creature card … onto the battlefield. That creature gains haste", "sacrifice another creature" (WhichOneIsMeant).
        abilities = SelfReferenceRepair.OrAToken(WhichOneIsMeant.Restore(abilities, line.SourceText.FormattedText), line.SourceText.FormattedText);
        // "During your turn, you may play cards from your graveyard": a permission that stands (StandingPermissions).
        abilities = StandingPermissions.Restore(abilities, split: fromReminders.Count == 0);
        // "When you next cast an instant or sorcery spell this turn, …" standing alone: the delayed trigger of the spell
        // or of the ability before it (NextCast). It joins abilities, so not where some are told apart as reminder text.
        abilities = NextCast.Restore(abilities, merge: fromReminders.Count == 0);
        // "Whenever an assassin you control attacks this turn, …": every time, not once (WheneverThisTurn).
        abilities = WheneverThisTurn.Restore(abilities, line.SourceText.FormattedText, merge: fromReminders.Count == 0);
        if (fromReminders.Count == 0)
            abilities = ExiledPlayMana.Restore(abilities);
        // "Exile one of them, then put the rest on the bottom. You may play that card": the one exiled (OneOfThem).
        abilities = OneOfThem.Restore(abilities);
        // "Target player looks at the top three cards of their library, puts one of them back": they choose it (PutsOneBack).
        abilities = PutsOneBack.Restore(abilities, line.SourceText.FormattedText);
        // "Look at the top X cards, where X is the number of Forests. You may reveal a creature card from among them" (FromAmongThem).
        abilities = FromAmongThem.Restore(abilities);
        // "You may pay X life, where X is its power. If you do, draw X cards": the same X (StillX).
        abilities = StillX.Restore(abilities, line.SourceText.FormattedText);
        // "You may pay {U} to end this effect" (PaidToEnd).
        if (fromReminders.Count == 0)
            // "A spell cast this way costs {2} more to cast" (ThisWay).
            abilities = ThisWay.Restore(PaidToEnd.Restore(abilities));
        // "The exiled card's owner may cast that card" (TheirOwnCard).
        abilities = TheirOwnCard.Restore(abilities);
        // "Each creature you control deals damage … to that creature": the one chosen (WhoIsMeant). "That player" attacked (AttackedPlayer).
        abilities = AttackedPlayer.Restore(WhoIsMeant.Restore(abilities), line.SourceText.FormattedText);
        // "For each opponent, … target creature card from that player's graveyard" (ThatPlayersGraveyard).
        abilities = ThatPlayersGraveyard.Restore(abilities);
        // "Each opponent exiles a creature with the greatest power among creatures that player controls" (OneOfTheirStrongest).
        abilities = OneOfTheirStrongest.Restore(abilities);
        // "Clash with an opponent. … Otherwise, that player gains control" (ClashedWith).
        abilities = ClashedWith.Restore(abilities, line.SourceText.FormattedText);
        // "Whenever a Mountain you control enters, if you control at least five other Mountains": than that one (OthersThanTheOneEntering).
        abilities = OthersThanTheOneEntering.Restore(abilities);
        // "Support 2" (SupportTargets).
        abilities = SupportTargets.Restore(abilities, line.SourceText.FormattedText);
        // "You may sacrifice a Blood token. If you do, it gets +2/+2" (ItInATrigger).
        abilities = ItInATrigger.Restore(abilities);
        // The piles, the creatures counted, the chosen one and the token that an earlier sentence brought up.
        abilities = NamedEarlier.Restore(abilities, line.SourceText.FormattedText);
        abilities = OwnerReturnedTo.Restore(abilities, line.SourceText.FormattedText);
        // What an "instead" is instead of, whose a word is, a process repeated, and other wordings read as they are printed (ReadAsPrinted).
        abilities = ReadAsPrinted.Restore(abilities, line.SourceText.FormattedText);
        // "When you search your library this way, …", "that creature is a black Zombie" (LaterSentence).
        // (One reminder at the end may stay told apart, a place earlier for each sentence joined: Sandstorm Crasher.)
        var before = abilities.Count;
        abilities = LaterSentence.Restore(abilities, line.SourceText.FormattedText, own: fromReminders.Count == 0 ? before : fromReminders[0] == before - 1 ? before - 1 : 0);
        if (abilities.Count < before && fromReminders.Count > 0)
            fromReminders = [abilities.Count - 1];
        // "10—19 | Exile the top two cards of your library. You may play them this turn.": all of it is that row's (DieRows).
        abilities = DieRows.Restore(abilities, fromReminders, line.SourceText.FormattedText,
            (document as MTGGlyphs.Data.Card)?.Subtypes is { } subtypes && (subtypes.Contains("Spacecraft") || subtypes.Contains("Planet")));
        // "2+ | {1}, {t}, sacrifice a land: draw two cards. You may play an additional land this turn": both are that row's (StationRows).
        abilities = StationRows.Restore(abilities, fromReminders);
        abilities = abilities.Select(TokensOwn.Restore).ToList();
        // "A card from each graveyard", "otherwise, scry 2, then draw two cards", "if this spell was cast from a graveyard, exile it" (SaidInTurn).
        abilities = SaidInTurn.Restore(abilities, line.SourceText.FormattedText);
        // "Each player puts a vow counter on a creature they control and sacrifices the rest" (KeepsTheOne).
        abilities = KeepsTheOne.Restore(abilities);
        // "If it has seven or more ember counters on it, remove them", "if they don't, they can't attack you" (WhatTheConditionAsked).
        abilities = WhatTheConditionAsked.Restore(abilities, line.SourceText.FormattedText);
        var byHand = _overrides.TryGet(document.Name, line.SourceText.FormattedText, out var written);
        // A card's own class that holds the whole line says all of it, as an override does.
        var handWritten = byHand ? written.Abilities : line.Glyphs.Where(x => x is not ClauseBreak).ToList() is [G.ICardSpecific { Means: Ability means }] ? means is AbilityGroup { Abilities: { } parts } ? parts : [means] : null;
        if (handWritten is not null)
        {
            byHand = true;
            abilities = AsWritten(handWritten, line.SourceText.FormattedText);
            fromReminders = [];
        }
        // A line that opens with Commander-only text (CommanderOnlyText) is nothing to its end: the later sentences of a background's
        // quoted ability, a trigger on your commander or a lieutenant ability, which would otherwise be read as the card's own.
        if (line.SourceText.FormattedText is { } commanderLine && (_commanderOnlyLine.IsMatch(commanderLine) || _nothingWithoutCommander.IsMatch(commanderLine) || BeforeTheGame.Says(commanderLine)))
        {
            abilities = [];
            fromReminders = [];
        }
        if (CompanionLine.Read(line.SourceText.FormattedText) is { } companion)
        {
            abilities = [new StaticAbility(companion)];
            fromReminders = [];
        }
        // Reminder text restates rules the engine has: what of it stayed opaque or open is nothing the line lacks.
        var ownAbilities = abilities.Where((_, at) => !fromReminders.Contains(at)).ToList();
        var opaque = ownAbilities.SelectMany(OpaqueNodes.In).Select(x => x.Glyph).ToList();
        var open = ownAbilities.SelectMany(OpenSlots.In).ToList();
        // "Create a creature token with those characteristics. • 2/2 white fox with vigilance" (ThoseCharacteristics).
        if (!reworded && !byHand && ThoseCharacteristics.Whole((document as MTGGlyphs.Data.Card)?.Text, line.SourceText.FormattedText) is { } whole
            && LowerReworded(document, types, line, whole) is { Rules: { Opaque.Count: 0, Open.Count: 0 } } entire)
            return entire;
        var own = document.Name?.Split(" // ")[0].Split(',')[0];
        // A copy that differs in more ways than were read (CopyDiffers), and a permission that gives what is played an ability each time,
        // not once as the line is read (PermissionApart).
        var gives = PermissionApart.Gives(line.SourceText.FormattedText);
        if (!reworded && !byHand && (gives || opaque.Count + open.Count == 0 && CopyDiffers.Misses(line.SourceText.FormattedText, ownAbilities)))
        {
            LineOrigins from = null;
            List<Ability> Said(string part)
            {
                if (LowerReworded(document, types, line, part) is not { Rules: { Opaque.Count: 0, Open.Count: 0 } rules } it)
                    return null;
                from = it.Origins;
                return [.. rules.Abilities];
            }
            if ((gives ? PermissionApart.Read(line.SourceText.FormattedText, Said) : CopyDiffers.Read(line.SourceText.FormattedText, own, part => Said(part) ?? Quoted.Read(part, Said))) is { } apart)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, apart, [], [], line.SourceText.FormattedText.Contains('(') ? [] : null), from);
        }
        // The card called by its short name, where the line isn't read with it (OwnName).
        // And then in the order the grammar reads (OtherWords).
        if (!reworded && !byHand && opaque.Count + open.Count > 0)
        {
            var asThis = OwnName.AsThis(document as MTGGlyphs.Data.Card, line.SourceText.FormattedText);
            foreach (var inOtherWords in OtherWords.Of(asThis ?? line.SourceText.FormattedText).Prepend(asThis))
                if (inOtherWords is not null && LowerReworded(document, types, line, inOtherWords) is { Rules: { Opaque.Count: 0, Open.Count: 0 } } again)
                    return again;
            // "{this} target creature", "enchanted creature has {this}ing": the card's name is the word for what it does.
            if (Regex.IsMatch(line.SourceText.FormattedText ?? "", @"\{this\}(?:s |ing\b|d\b| target\b| a\b| cost\b)|\bgains? \{this\}|\bfor its \{this\}|\bhave \{this\}") && document.Name is { } word && !word.Contains(',')
                && line.SourceText.FormattedText.Replace("{this}", word.Split(" // ")[0].ToLowerInvariant()) is var asWord)
                foreach (var words in OtherWords.Of(asWord).Prepend(asWord))
                    if (LowerReworded(document, types, line, words) is { Rules: { Opaque.Count: 0, Open.Count: 0 } } spelledOut)
                        return spelledOut;
            // And then with the ability it quotes read on its own (Quoted).
            LineOrigins origins = null;
            List<Ability> InWords(string part)
            {
                foreach (var words in OtherWords.Of(part).Prepend(part))
                    if (LowerReworded(document, types, line, words) is { Rules: { Opaque.Count: 0, Open.Count: 0 } rules } it)
                    {
                        origins = it.Origins;
                        // (What its reminder text says is no ability of the line: Henzie "Toolbox" Torre's blitz.)
                        return [.. rules.Abilities.Where((_, at) => rules.Reminders?.Contains(at) != true)];
                    }
                return null;
            }
            // And then in the words of a sentence for each thing said (OneAtATime).
            var plain = asThis ?? line.SourceText.FormattedText;
            // And at the very last without its reminder text, which only says again what the rules and the line say. (What stands inside a
            // sentence is no reminder: "costs {u} (or {1}) less to cast". A keyword read as a deed is not what the line means.)
            List<Ability> WithoutReminder()
            {
                if (plain is null || _aside.IsMatch(plain))
                    return null;
                var bare = Regex.Replace(plain, @" ?\([^()]*\)", "");
                if (bare.Length == 0 || bare == plain)
                    return null;
                var said = InWords(bare) ?? OneAtATime.In(bare).Select(InWords).FirstOrDefault(x => x is not null);
                return said?.SelectMany(NodeWalker.Nodes).Any(x => x is EffectLine { Effect: KeywordAction or LetVariable { Effect: KeywordAction } }) == true ? null : said;
            }
            if ((Quoted.Read(plain, InWords)
                ?? OneAtATime.In(plain).Select(part => InWords(part) ?? Quoted.Read(part, InWords)).FirstOrDefault(x => x is not null)) is { } together)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, TokensOfCards.Costed(ReadApart.GainedAtOnce(together), line.SourceText.FormattedText), [], []), origins);
            var unread = ownAbilities.SelectMany(OpaqueNodes.In).Select(x => x.Text).ToList();
            // And then once for each of the things it is said of (Coordinated).
            if (Coordinated.Read(plain, unread, part => InWords(part) ?? Quoted.Read(part, InWords)) is { } eachOf)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, TokensOfCards.Costed(eachOf, line.SourceText.FormattedText), [], []), origins);
            // And then a copy apart from what it differs in (CopyDiffers).
            List<Ability> Copies(string part) => InWords(part) ?? Quoted.Read(part, x => InWords(x) ?? CopyDiffers.Read(x, own, Copies));
            if (CopyDiffers.Read(plain, own, Copies) is { } copied)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, copied, [], [], line.SourceText.FormattedText?.Contains('(') == true ? [] : null), origins);
            // And then what is created in the place of tokens (TokensInstead).
            if (TokensInstead.Read(plain, InWords) is { } replaced)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, replaced, [], [], line.SourceText.FormattedText?.Contains('(') == true ? [] : null), origins);
            // And then a permission to play cards apart from what is paid and how often (PermissionApart).
            if (PermissionApart.Read(plain, InWords) is { } permitted)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, permitted, [], [], line.SourceText.FormattedText?.Contains('(') == true ? [] : null), origins);
            // And then once with each of two things joined with "or" or "and" (Halves).
            List<Ability> Whole(string part) => LowerReworded(document, types, line, part) is { Rules: { Opaque.Count: 0, Open.Count: 0 } rules } it && Remember(it.Origins)
                ? [.. rules.Abilities.Where((_, at) => rules.Reminders?.Contains(at) != true)] : null;
            foreach (var said in new[] { asThis, line.SourceText.FormattedText }.Where(x => x is not null).Distinct())
                if ((Halves.Read(said, unread, document.Name, Whole) ?? ConditionApart.Read(said, part => Whole(part) ?? Halves.Read(part, [part], document.Name, Whole))) is { } halves)
                    return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, ReadApart.AttachedToTheOthers(halves), [], [], line.SourceText.FormattedText?.Contains('(') == true ? [] : null), origins);
            if (WithoutReminder() is { } withoutReminder)
                return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, TokensOfCards.Costed(withoutReminder, line.SourceText.FormattedText), [], []), origins);

            bool Remember(LineOrigins these)
            {
                origins = these;
                return true;
            }
        }
        // A line with parentheses always says which of its abilities are reminder text, if only that none is (LineRules.Reminders).
        var marked = fromReminders.Count > 0 || line.SourceText.FormattedText?.Contains('(') == true ? fromReminders : null;
        return (new LineRules(line.SourceText.LineIndex, line.SourceText.FormattedText, abilities, opaque, open, marked), new LineOrigins(ctx.Origins, ctx.UnboundReferences));
    }

}

/// <summary>Where one line's nodes came from in its text (see <see cref="LoweringContext.Origins"/>), and how many references stayed unbound.</summary>
public sealed record LineOrigins(IReadOnlyDictionary<IrNode, Glyphotype.Lowering.SourceSpan> Spans, int UnboundReferences);

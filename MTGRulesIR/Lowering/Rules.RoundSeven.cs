namespace MTGRulesIR.Lowering;

/// <summary>
/// The seventh round: casting without paying, searching to the top, "with different", what a spell targets, cards
/// revealed this way, mana spent of a color, paired subjects, exiling graveyards, trigger events on their own,
/// transformed types, extra turns, looking any time, "also a" types, pairs and groups of objects, combat relations,
/// mana in any combination, controlling none, "unless" conditions, extra land plays, all abilities, creating a token
/// if none, no spells last turn, shared and compared characteristics, any number of targets, abilities of a source,
/// one or more cards, the Jace token, station rows, role tokens, and damage dealt by a source.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundSeven()
    {
        // Text restating a keyword's rules.
        Rule<G.ForetellCast>((g, ctx) => null);
        Rule<G.PlotCast>((g, ctx) => null);
        Rule<G.DisguiseTurnFaceUp>((g, ctx) => null);
        Rule<G.SpeedIncreases>((g, ctx) => null);
        Rule<G.MaxSpeed>((g, ctx) => null);
        Rule<G.SiegeAttackable>((g, ctx) => null);
        Rule<G.SiegeDefeated>((g, ctx) => null);
        Rule<G.CreatureAgainIfUnattached>((g, ctx) => null);
        Rule<G.WarpExile>((g, ctx) => null);

        // Effects.
        Rule<G.CascadeTail>((g, ctx) => new Optional(new PlayCard(Actor(ctx), new Reference(null, "it"), Free: true), Actor(ctx)));
        Rule<G.SearchLibraryToTop>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            var found = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(Provenance.Found)]));
            Effect search = new SearchLibrary(you, "Library", Wanted(g.Wanted, ctx), g.Revealed,
                new ChangeZone(found, new ZoneRef("Library", you, nameof(Position.Top))), new Shuffle(you));
            return g.May ? new Optional(search, you) : search;
        });
        Rule<G.BothSubjectsDoComma>((g, ctx) => Seq(LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.OtherwiseDone>((g, ctx) => new Otherwise(LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.AlsoDone>((g, ctx) => BothDone(LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.AlsoDoneToo>((g, ctx) => (LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)) switch
        {
            // "… becomes a hero with base power and toughness 3/4 and gains flying and vigilance": one more keyword gained, not a thing done.
            (Sequence { Steps: [.., Pump { Keywords.Count: > 0 } gains] } before, KeywordAction { Actions: [{ Cost: null }] keywords, Objects: null }) when g.Second.Item is not G.KeywordActionInstruction =>
                new Sequence([.. before.Steps.SkipLast(1), gains with { Keywords = [.. gains.Keywords, .. keywords] }]),
            // "You may draw a card and proliferate": both or neither.
            (Optional may, KeywordAction { Objects: null } also) => may with { Effect = Seq(may.Effect, also) },
            var (first, second) => BothDone(first, second),
        });
        static Effect BothDone(Effect one, Effect other) => (one, other) switch
        {
            // "Spend this mana only to cast a legendary spell, and that spell can't be countered": what comes with the mana.
            (ManaRestriction { Uses: [{ Verb: "Cast", What: { } spell }] } only, CantBeTargeted { By: ["Countered"] } safe) => Seq(only, new ManaSpentRider(spell, safe)),
            // "If a goblin is sacrificed this way, that player creates two tokens, and those tokens gain haste": all of it if so.
            (Conditional { Else: null } so, var also) => so with { Then = Seq(so.Then, also) },
            // "Clues you control are equipment … and have "equipped creature gets +2/+0" and equip {2}": a keyword with a cost is an ability they have.
            (GrantAbility or Sequence { Steps: [.., GrantAbility] }, KeywordAction { Actions: [{ Cost: not null }], Objects: null } keyword) =>
                Seq(one, new GrantAbility((one as GrantAbility ?? (GrantAbility)((Sequence)one).Steps[^1]).Objects, new KeywordLine(keyword.Actions))),
            (Otherwise not, var also) => not with { Effect = Seq(not.Effect, also) },
            (WhenDone done, var also) => done with { Effect = Seq(done.Effect, also) },
            var (first, second) => Seq(first, second),
        };
        Rule<G.ExileGraveyard>((g, ctx) =>
        {
            var whose = g.Whose.GetResolvedValue();
            var owner = whose switch
            {
                G.Whose.All => new PlayerSelector(PlayerKind.EachPlayer),
                G.Whose named => PlayerOf(named),
                _ => LowerAs<Selector>(g.Whose, ctx),
            };
            return new Exile(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef("Graveyard", owner))));
        });
        Rule<G.TransformedType>((g, ctx) =>
            Seq(
                new BecomesAspect(new Reference(null, "it"), TermsOf(g.CardType.Items, ctx), Verb: nameof(G.Assertion.Is)),
                g.PowerToughness is null ? null : LowerAs<Effect>(g.PowerToughness, ctx)));
        Rule<G.WithPowerToughnessEqual>((g, ctx) => new SetStats(new Reference(null, "it"), g.PowerAndOrToughness.ToString(), LowerAs<Quantity>(g.Measure, ctx)));
        Rule<G.ExtraTurn>((g, ctx) => new ExtraTurn(ctx.Subject ?? Actor(ctx), g.AfterThisOne, ctx.TextOf(g)?.Contains("two extra turns", StringComparison.OrdinalIgnoreCase) == true ? new Fixed(2) : null));
        Rule<G.LookAtAnyTime>((g, ctx) => new LookAt(Actor(ctx), LowerAs<Selector>(g.What, ctx), AnyTime: true));
        Rule<G.ItsAlsoType>((g, ctx) => new BecomesAspect(new Reference(null, "it"), [new Term(g.Kind.ToString(), nameof(G.PermanentKind))], InAddition: true, Verb: nameof(G.Assertion.Is)));
        Rule<G.EffectUnlessCondition>((g, ctx) => new Conditional(new Not(LowerAs<Condition>(g.Condition, ctx)), LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.PlayAdditionalLands>((g, ctx) =>
        {
            var count = g.Count?.GetResolvedValue();
            return new ExtraLandPlays(
                ctx.Subject ?? Actor(ctx),
                count switch { G.UpToCount upTo => LowerAs<Quantity>(upTo.Count, ctx), G.Quantity quantity => QuantityOf(quantity), _ => new Fixed(1) },
                g.Period?.GetResolvedValue() is G.OnEachTurn,
                g.Period?.GetResolvedValue() is G.ThisPeriod period ? new ThisTurn(period.Period.ToString()) : null);
        });
        Rule<G.CreateFirstIfNone>((g, ctx) =>
        {
            var token = Lower(g.Token, ctx);
            return new Conditional(
                new Not(new Controls(new PlayerSelector(PlayerKind.You), LowerAs<Selector>(g.Missing, ctx))),
                new CreateTokens(TokenOf(token, ctx, g.Token), token is TokenSpecWithCount counted ? counted.Count : null));
        });
        Rule<G.EmpowerJaceToken>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            var jace = new ObjectFilter(Kinds: [Kind(G.CardType.Planeswalker)], Qualifiers: [Q("Jace", nameof(G.PlaneswalkerType))]);
            return new Conditional(
                new Not(new Controls(you, new ObjectSelector(Quantifier.Any, jace))),
                new CreateTokens(new TokenSpec([nameof(G.CardType.Planeswalker)], ["Jace"], [nameof(G.ManaColor.Blue)], Abilities:
                [
                    new LoyaltyAbility(new Fixed(-1), new KeywordAction([new KeywordInstance("Surveil", new Fixed(1))])),
                    new LoyaltyAbility(new Fixed(-3), new Draw(you, new Fixed(1))),
                ])));
        });
        Rule<G.CreateRoleToken>((g, ctx) =>
            new CreateTokens(new TokenSpec([nameof(G.CardType.Enchantment)], ["Aura", "Role"], Predefined: g.Role.ToString(), AttachedTo: LowerAs<Selector>(g.AttachedTo, ctx))));
        Rule<G.YouControlEnchanted>((g, ctx) => new GainControl(new PlayerSelector(PlayerKind.You), LowerAs<Selector>(g.Enchanted, ctx)));

        // Events.
        Rule<G.PermanentTriggerEvent>((g, ctx) =>
            ObjectEventOf(g.Event, LowerAs<Selector>(g.Subject, ctx), g.Under is null ? null : LowerAs<Selector>(g.Under.Whose, ctx), null, g.While is null ? null : LowerAs<Condition>(g.While.Condition, ctx), ctx));

        // Frames.
        Rule<G.StationThresholdRow>((g, ctx) => new StationThresholdRow(g.Threshold.Low, AsAbility(Lower(g.Ability, ctx), ctx, g.Ability)));

        // Selectors and predicates.
        Rule<G.CardOfKind>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] }));
        Rule<G.WithDifferent>((g, ctx) => new Distinct(g.Characteristic.ToString()));
        Rule<G.CardsRevealedThisWay>((g, ctx) =>
        {
            var count = g.Count?.GetResolvedValue();
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.Bound]);
            return new ObjectSelector(
                count switch { G.UpToCount or G.Quantity => Quantifier.Count, _ => Quantifier.All },
                filter with { Kinds = [Kind("card")], Qualifiers = [.. filter.Qualifiers ?? [], Q(g.How + "ThisWay", nameof(AffectedThisWay))] },
                Count: count switch { G.UpToCount upTo => LowerAs<Quantity>(upTo.Count, ctx), G.Quantity quantity => QuantityOf(quantity), _ => null },
                UpTo: count is G.UpToCount);
        });
        Rule<G.ObjectAndOthers>((g, ctx) => new Union([LowerAs<Selector>(g.Object, ctx), LowerAs<Selector>(g.Others, ctx)], Connective.And));
        Rule<G.PermanentPair>((g, ctx) => new Union([LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)], Connective.And));
        Rule<G.CombatRelation>((g, ctx) =>
        {
            var text = ctx.TextOf(g) ?? "";
            var relation = text.StartsWith("blocking or") ? CombatRelation.BlockingOrBlockedBy
                : text.StartsWith("blocked by") ? CombatRelation.BlockedBy
                : text.StartsWith("attacking") ? CombatRelation.Attacking
                : CombatRelation.Blocking;
            return new InCombatWith(LowerAs<Selector>(g.Other, ctx), relation.ToString());
        });
        Rule<G.AllAbilities>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Ability)])));
        Rule<G.AbilitiesOf>((g, ctx) =>
        {
            if (g.Chosen is null && g.Source.GetResolvedValue() is not G.IndefiniteDeterminer)
                return new Related(Relation.AbilityOf, LowerAs<Selector>(g.Source, ctx));
            // "Of a source of the chosen type", "of a creature source of the chosen type": whatever is of what was chosen.
            var source = g.Source.GetResolvedValue() is G.IndefiniteDeterminer or null ? new ObjectSelector(Quantifier.Any, new ObjectFilter()) : Lower(g.Source, ctx);
            return g.Chosen is { } chosen && source is ObjectSelector objects
                ? new Related(Relation.AbilityOf, objects with { Filter = (objects.Filter ?? new ObjectFilter()) with { With = [.. objects.Filter?.With ?? [], new OfChosen(chosen.ToString())] } })
                : new OpaquePredicate(ctx.TextOf(g), nameof(G.AbilitiesOf));
        });
        // "Equip abilities", "an equip ability": abilities of that keyword.
        Rule<G.KeywordAbilities>((g, ctx) => g.Keyword.GetResolvedValue() is G.AbilityKindWord word ? new Qualifier(word.ToString(), Vocabulary: nameof(G.AbilityWord)) : Q((G.Keyword)g.Keyword.GetResolvedValue()));
        Rule<G.SameCharacteristicAs>((g, ctx) => new SharesCharacteristic(g.Characteristic.ToString(), LowerAs<Selector>(g.Other, ctx)));
        Rule<G.WithCharacteristicComparedTo>((g, ctx) =>
            new CharacteristicCompared(
                g.Characteristic.ToString(),
                g.Comparison == G.Comparison.Less ? (g.OrEqual ? Comparison.LessOrEqual : Comparison.Less) : g.OrEqual ? Comparison.GreaterOrEqual : Comparison.Greater,
                // "When Plagon enters, draw a card for each creature you control with toughness greater than its power": the creature's own power, and
                // not that of the one the trigger is about, which "its" was taken for.
                LowerAs<Selector>(g.Object, ctx) is var than && than is Self && g.Object.GetResolvedValue() is Its && g.OtherCharacteristic != g.Characteristic ? new Reference(null, "its") : than,
                g.OtherCharacteristic.ToString()));
        Rule<G.AnyNumberOfRecipients>((g, ctx) =>
            LowerAs<Selector>(g.Recipients, ctx) is ObjectSelector objects
                ? objects with { Quantifier = Quantifier.Target, Count = new Special("AnyNumber") }
                : LowerAs<Selector>(g.Recipients, ctx));
        Rule<G.TargetsOfKind>((g, ctx) =>
            new ObjectSelector(Quantifier.Target, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.With])));
        Rule<G.OneOrMoreCards>((g, ctx) =>
            new ObjectSelector(Quantifier.Count, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] }, Count: new Special("OneOrMore"), Other: g.Other));
        Rule<G.DamageDealtBy>((g, ctx) => new Related(Relation.DealtDamageBy, LowerAs<Selector>(g.Source, ctx)));

        // Mana.
        Rule<G.ManaInAnyCombination>((g, ctx) =>
            new ManaChoice(QuantityOf(g.Quantity), nameof(ManaChoiceKind.AnyCombination),
                OrNull(LowerAll(g.Colors.GetResolvedValue() is G.ManaAndOr either ? new object[] { either.First, either.Second } : g.Colors, ctx).OfType<ManaAmount>().SelectMany(x => x.Symbols).ToList())));

        // Conditions.
        // "Your life total can't change" ("until end of turn, …" holds it for the turn).
        Rule<G.PlatinumEmperionRule>((g, ctx) => new PlayerCant(new PlayerSelector(PlayerKind.You), "ChangeLifeTotal"));
        // "Whenever you cast your second spell each turn, copy it, except the copy isn't legendary": the spell copied, then the copy made
        // nonlegendary (as "copy that spell, except the copy isn't legendary" reads).
        Rule<G.TheCloneSagaEffect>((g, ctx) => Seq(new CopySpell(new Reference(null, "it", "spell")),
            new BecomesAspect(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Copy)])), [new Term("Legendary", nameof(G.Supertype))], InAddition: false, Negated: true)));
        // "{4}: put this card from your hand onto the battlefield": an ability activated from the hand, moving the card itself.
        Rule<G.UrbanRetreatEffect>((g, ctx) => new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield))));
        // "Counter all other spells": every spell on the stack but this one.
        Rule<G.SwiftSilenceRule>((g, ctx) => new CounterSpell(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Spell), nameof(ObjectKind))]), Other: true)));
        // "Switch each creature's power and toughness until end of turn".
        Rule<G.MannichiTheFeveredDreamEffect>((g, ctx) => new SwitchStats(new ObjectSelector(Quantifier.Each, new ObjectFilter(Kinds: [new Term(nameof(G.CardType.Creature), nameof(G.CardType))])), new UntilPhase(new PhaseRef("EndOfTurn"))));
        // "Flip a coin until you lose a flip": "for each flip you won" the amount after it.
        Rule<G.MirrorMarchEffect>((g, ctx) => new FlipCoin(new PlayerSelector(PlayerKind.You), UntilLost: true));
        Rule<G.IfItTargets>((g, ctx) => new Targets(new Reference(null, "it"),
            Narrow(g.DealtDamageThisTurn == true ? Narrow(LowerAs<Selector>(g.Target, ctx), Q(DamageHistory.DealtDamageThisTurn), ctx) : LowerAs<Selector>(g.Target, ctx), Lower(g.Bound, ctx), ctx)));
        Rule<G.ManaWasSpent>((g, ctx) =>
            g.Mana.GetResolvedValue() switch
            {
                G.ManaCost { Items.Count: 1 } cost => new ManaSpent(new Fixed(1), LowerAs<Selector>(g.Use, ctx), ColorOf(SymbolText(cost.Items[0]))),
                // "{w}{w} was spent", "{b}{r} was spent": so much of each color.
                G.ManaCost cost when cost.Items.Select(x => ColorOf(SymbolText(x))).ToList() is var colors && colors.All(c => c != OpenSlots.Placeholder) =>
                    colors.GroupBy(c => c).Select(same => (Condition)new ManaSpent(new Fixed(same.Count()), LowerAs<Selector>(g.Use, ctx), same.Key)).ToList() is var parts && parts.Count == 1 ? parts[0] : new And(parts),
                G.ManaFromSource source => new ManaSpent(null, LowerAs<Selector>(g.Use, ctx), From: LowerAs<Selector>(source.Source, ctx)),
                _ => Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.ManaWasSpent)),
            });
        Rule<G.PlayerControlsNone>((g, ctx) => new Controls(LowerAs<Selector>(g.Controller, ctx), LowerAs<Selector>(g.Permanents, ctx), Negated: true));
        Rule<G.NoSpellsCastLastTurn>((g, ctx) =>
            new Not(new Happened(
                new PlayerAction(new PlayerSelector(PlayerKind.AnyPlayer), nameof(G.PastPlayerAction.Cast), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("spell")]))),
                nameof(EventSpan.LastTurn))));
    }

    /// <summary>
    /// An event glyph as the event it names, on <paramref name="subject"/>: a combat encounter, a graveyard event
    /// with its owner, or the named permanent events; anything the lowering can't name is an opaque event.
    /// </summary>
    Event ObjectEventOf(object eventGlyph, Selector subject, Selector under, string only, Condition whileCondition, LoweringContext ctx)
    {
        if ((eventGlyph as OneOfBase)?.GetResolvedValue() is G.CombatEncounter encounter)
            return new CombatEncounterEvent(subject, encounter.Encounter.ToString(), LowerAs<Selector>(encounter.Other, ctx));

        if (LowerAll(eventGlyph, ctx) is [ObjectEvent partial])
            return partial with { Subject = subject, UnderControlOf = under, Only = only, While = whileCondition };

        List<IrNode> details = [];
        var events = Terms(eventGlyph, ctx, details);
        return details.Count > 0 || events.Count == 0
            ? (Event)Opaque(typeof(Event), ctx.TextOf(eventGlyph), (eventGlyph as OneOfBase)?.GetResolvedType()?.Name ?? eventGlyph?.GetType().Name)
            : new ObjectEvent(subject, events, under, only, whileCondition);
    }

    /// <summary>The color a mana symbol stands for, as the vocabulary names it.</summary>
    static string ColorOf(string symbol) =>
        symbol switch
        {
            "{w}" => nameof(G.ManaColor.White),
            "{u}" => nameof(G.ManaColor.Blue),
            "{b}" => nameof(G.ManaColor.Black),
            "{r}" => nameof(G.ManaColor.Red),
            "{g}" => nameof(G.ManaColor.Green),
            "{c}" => nameof(G.ManaColor.Colorless),
            "{s}" => "Snow",
            _ => OpenSlots.Placeholder,
        };
}

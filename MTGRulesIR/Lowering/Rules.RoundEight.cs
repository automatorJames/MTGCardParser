namespace MTGRulesIR.Lowering;

/// <summary>
/// The eighth round: abilities that can't be activated, same-name and shared-aspect predicates, phasing, moving and
/// distributing and doubling counters, amounts "this way", shuffling zones into libraries, tap-for-mana and
/// counters-put and next-spell and door triggers, copy descriptions, intervening-if triggers, basic land types among,
/// any player activating, designations, repeating, transforming into, paired creatures, party creatures, counted
/// player actions, getting counters, damage that would be dealt, casting choices, extreme characteristics, attached
/// hosts, counters removed this way, whose turn it is, attacking with, additional phases, no maximum hand size,
/// scaled amounts, must-block, having keywords, and piles. Mutate, explore, clash and splice reminders lower to nothing.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundEight()
    {
        // Text restating a keyword's rules.
        Rule<G.ExploreNonlandRule>((g, ctx) => null);
        Rule<G.MutateMerge>((g, ctx) => null);
        Rule<G.ClashWinner>((g, ctx) => null);
        Rule<G.AddThisCardsEffects>((g, ctx) => null);

        // Effects.
        // "Its activated abilities with {t} in their costs can't be activated".
        Rule<G.CantBeActivated>((g, ctx) => ctx.Subject is ObjectSelector { Filter: { Qualifiers: { } marks } those } tapping && marks.Any(x => x.Quality == ByTapping)
            ? new CantBeActivated(tapping with { Filter = those with { Qualifiers = marks.Where(x => x.Quality != ByTapping).ToList() } }, g.ExceptMana, TapCostOnly: true, DurationOf(Lower(g.Duration, ctx)))
            : DurationOf(Lower(g.Duration, ctx)) is { } lasts
            ? new Lasting(new CantBeActivated(ctx.Subject ?? new SelfAbility(), g.ExceptMana), lasts)
            : new CantBeActivated(ctx.Subject ?? new SelfAbility(), g.ExceptMana));
        Rule<G.PhasesOutOrIn>((g, ctx) => new Phasing(ctx.Subject ?? new Self(), g.Direction.ToString(), DurationOf(Lower(g.Duration, ctx))));
        Rule<G.MoveCounters>((g, ctx) =>
            Lower(g.Counters, ctx) is CounterSpec counters
                ? new MoveCounters(counters, LowerAs<Selector>(g.Source, ctx), LowerAs<Selector>(g.Destination, ctx))
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MoveCounters)));
        Rule<G.ShuffleZoneIntoLibrary>((g, ctx) =>
        {
            var owner = PlayerOf(g.Whose);
            // The zone words lower to ZoneRefs, not vocabulary terms ("their hand and graveyard" is two zones).
            var zones = LowerAll(g.Zones, ctx).OfType<ZoneRef>().Select(zone => (Selector)new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(zone.Zone, owner)))).ToList();
            return new ShuffleInto(zones.Count == 1 ? zones[0] : new Union(zones, Connective.And), Lower(g.Library, ctx) as ZoneRef ?? new ZoneRef("Library", owner));
        });
        Rule<G.CopyIsDescribed>((g, ctx) =>
        {
            var stats = Lower(g.Stats, ctx) as StatsMod;
            List<IrNode> other = [];
            List<KeywordInstance> keywords = [];
            if (g.With is not null)
                TokenAbilitiesOf([Lower(g.With, ctx)], keywords);
            var types = g.Types is null ? null : Terms(g.Types.Items, ctx, other);
            // "Except they're 3/3 dragon creatures in addition to their other types".
            if (g.Creatures)
                (types ??= []).Add(nameof(G.CardType.Creature));
            var subtypes = g.Subtypes is null ? null : Terms(g.Subtypes.Items, ctx, other);
            var colors = Terms(g.Colors, ctx, other);
            return other.Count > 0 || g.NoManaCost
                ? Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyIsDescribed))
                : IsLegendaryToo(g.Legendary, new Animate(new Reference(null, "it"), stats?.Power, stats?.Toughness, OrNull(colors), subtypes is null ? null : OrNull(subtypes), types is null ? null : OrNull(types), Keywords: OrNull(keywords), InAddition: g.Additional is not null));
        });
        Rule<G.TransformsInto>((g, ctx) =>
        {
            var stats = Lower(g.Stats, ctx) as StatsMod;
            List<IrNode> other = [];
            var types = g.Types is null ? null : Terms(g.Types.Items, ctx, other);
            var subtypes = g.Subtypes is null ? null : Terms(g.Subtypes.Items, ctx, other);
            return other.Count > 0
                ? Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.TransformsInto))
                : new Animate(ctx.Subject ?? new Self(), stats?.Power, stats?.Toughness, null, subtypes is null ? null : OrNull(subtypes), types is null ? null : OrNull(types), Transforms: true);
        });
        Rule<G.AnyPlayerMayActivate>((g, ctx) => new ActivationLimits([new Timing(nameof(TimingKind.AnyPlayer)), .. TimingsOf(g.But, ctx)]));
        Rule<G.OpponentsMayActivate>((g, ctx) => new ActivationLimits([new Timing("OpponentsOnly"), .. TimingsOf(g.Limit, ctx)]));
        Rule<G.RepeatProcess>((g, ctx) =>
            new Repeat(
                g.Times?.GetResolvedValue() switch
                {
                    G.RepeatCount count => new Special(count.ToString()),
                    G.MoreTimes more => QuantityOf(more.Count),
                    _ => null,
                },
                g.ForEach is null ? null : LowerAs<Selector>(g.ForEach.Items, ctx)));
        Rule<G.DistributeCounters>((g, ctx) =>
            Lower(g.Counters, ctx) is CounterSpec counters
                ? g.Other != true ? new DistributeCounters(counters, LowerAs<Selector>(g.Among, ctx), g.Range.ToString(), g.Targeted)
                    : LowerAs<Selector>(g.Among, ctx) is ObjectSelector among ? new DistributeCounters(counters, among with { Other = true }, g.Range.ToString(), g.Targeted)
                    : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.DistributeCounters))
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.DistributeCounters)));
        Rule<G.GetsCounters>((g, ctx) =>
            Lower(g.Counters, ctx) is CounterSpec counters
                ? new PutCounters(ctx.Subject ?? new Self(), counters)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.GetsCounters)));
        Rule<G.AdditionalPhase>((g, ctx) =>
            new AdditionalPhase(g.Phase.ToString(), g.Before?.ToString(), g.Count.ToString(), g.After == true, g.FollowedByMainPhase));
        Rule<G.NoMaximumHandSize>((g, ctx) => new NoMaximumHandSize(ctx.Subject ?? Actor(ctx), DurationOf(Lower(g.Duration, ctx))));
        Rule<G.DoubleCounters>((g, ctx) =>
            new DoubleCounters(
                g.Kind.GetResolvedValue() is G.CounterType kind ? PatternOf(kind) : null,
                LowerAs<Selector>(g.Place.Permanent, ctx),
                g.Kind.GetResolvedValue() is G.EachKindOfCounter));
        Rule<G.MustBlockAll>((g, ctx) => new MustBlock(LowerAs<Selector>(g.Blockers, ctx), LowerAs<Selector>(g.Attacker, ctx), g.Duration is null ? null : new ThisTurn(g.Duration.Period.ToString())));

        // Triggers and events.
        Rule<G.TapForManaTrigger>((g, ctx) =>
            new TriggeredAbility(
                new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), [nameof(G.PermanentEvent.IsTappedForMana)], Actor: Player(g.Player)),
                LowerAs<Effect>(g.Effect, ctx),
                g.While is null ? null : LowerAs<Condition>(g.While.Condition, ctx)));
        Rule<G.InterveningIfTrigger>((g, ctx) =>
            new TriggeredAbility(LowerAs<Event>(g.Event, ctx), LowerAs<Effect>(g.Effect, ctx), LowerAs<Condition>(g.Condition, ctx)));
        Rule<G.CountersPutTrigger>((g, ctx) =>
        {
            if (Lower(g.Counters, ctx) is not CounterSpec counters)
                return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.CountersPutTrigger));
            // "When the seventh plan counter is put on this enchantment": the counters reaching that many.
            var period = g.Period?.GetResolvedValue();
            return new TriggeredAbility(
                new ObjectEvent(
                    LowerAs<Selector>(g.Permanent, ctx),
                    [g.Movement == G.CounterMovement.PutOn ? nameof(ObjectEventKind.CountersPut) : nameof(ObjectEventKind.CountersRemoved)],
                    Only: period switch { G.ThisPeriod turn => "This" + turn.Period, G.PlayerEventTiming timing => timing.ToString(), _ => null },
                    Counters: counters),
                LowerAs<Effect>(g.Effect, ctx));
        });
        Rule<G.NextSpellCastTrigger>((g, ctx) =>
            new TriggeredAbility(
                new SpellCastEvent(new PlayerSelector(PlayerKind.You), g.Narrowed is null ? LowerAs<Selector>(g.Spell, ctx) : Narrow(LowerAs<Selector>(g.Spell, ctx), Lower(g.Narrowed, ctx), ctx, g.Narrowed), NextThisTurn: true),
                LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.QualifiedSpellNoun>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("spell")] }));
        Rule<G.DoorOrLevelTrigger>((g, ctx) =>
            new TriggeredAbility(
                g.Event.Unlock is not null
                    ? new NamedEvent(nameof(EventKind.UnlockThisDoor))
                    : new NamedEvent(nameof(EventKind.ClassBecomesLevel), int.TryParse(new string((ctx.TextOf(g.Event.Level) ?? "").Where(char.IsDigit).ToArray()), out var level) ? new Fixed(level) : null),
                LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.DamageWouldBeDealt>((g, ctx) =>
            new WouldHappen(null, new DealDamage(null, [new DamagePortion(null, LowerAs<Selector>(g.Recipient, ctx))], Kind: g.Kind?.ToString()), g.While is null ? null : LowerAs<Condition>(g.While, ctx)));
        // "Whenever two or more creatures you control attack a player": you attack with them, and those that attack a planeswalker
        // or battle don't count; "whenever two or more creatures attack": anyone does.
        Rule<G.CreaturesAttackTogether>((g, ctx) =>
            (ctx.TextOf(g)?.EndsWith("attack a player", StringComparison.OrdinalIgnoreCase) == true ? Attacking(LowerAs<Selector>(g.Attackers, ctx), new PlayerSelector(PlayerKind.AnyPlayer)) : LowerAs<Selector>(g.Attackers, ctx)) is var attackers && attackers is ObjectSelector { Filter.Controller: { Relation: "Control", Negated: false, Player: PlayerSelector { Kind: PlayerKind.You } } }
                ? new PlayerAction(new PlayerSelector(PlayerKind.You), nameof(G.PastPlayerAction.AttackedWith), attackers)
                : new PlayerAction(new PlayerSelector(PlayerKind.AnyPlayer), nameof(G.PastPlayerAction.AttackedWith), attackers));
        Rule<G.PlayerAttacksWith>((g, ctx) =>
            // "Whenever a player attacks enchanted player with one or more creatures": the curse's player is attacked.
            g.Defender == G.AttackedDefender.EnchantedPlayer && g.Attackers.GetResolvedValue() is G.OneOrMorePermanents
                ? new PlayerEvent(new PlayerSelector(PlayerKind.EnchantedPlayer), nameof(G.PlayerEventKind.IsAttacked))
                : new PlayerAction(Player(g.Player), nameof(G.PastPlayerAction.AttackedWith), Against(g.Defender, LowerAs<Selector>(g.Attackers, ctx))));
        Rule<G.NOrMorePermanents>((g, ctx) => Group(g.Permanents, Quantifier.Count, ctx, count: new Bound(QuantityOf(g.Count), Comparison.GreaterOrEqual)));

        // Selectors and predicates.
        Rule<G.WithSameName>((g, ctx) => new SharesCharacteristic(nameof(G.Characteristic.Name), LowerAs<Selector>(g.Object, ctx)));
        Rule<G.SharesCreatureType>((g, ctx) => new SharesCharacteristic(g.Aspect.ToString(), LowerAs<Selector>(g.With, ctx)));
        Rule<G.NamesakeTarget>((g, ctx) => new ObjectSelector(Quantifier.Target, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifier, controller: g.Controller)));
        Rule<G.NamesakePermanent>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifier, controller: g.Controller), Other: g.Determiner == G.IndefiniteDeterminer.Another));
        Rule<G.NamesakeCard>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("card")], Zone: Lower(g.Zone, ctx) as ZoneRef), Other: g.Determiner == G.IndefiniteDeterminer.Another));
        Rule<G.PairedCreatures>((g, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)])));
        Rule<G.PartyCreatures>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [new Related(Relation.InPartyOf, PlayerOf(g.Whose))])));
        Rule<G.WithExtremeCharacteristic>((g, ctx) =>
            new HasExtreme(g.Characteristic.ToString(), g.Extreme.ToString(), g.Among is null ? null : LowerAs<Selector>(g.Among, ctx)));
        Rule<G.AmongGroup>((g, ctx) => new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind, controller: g.Scope)));
        Rule<G.AttachedToHost>((g, ctx) => new Related(Relation.AttachedTo, LowerAs<Selector>(g.Host, ctx)));
        // "Remove X ki counters: for each counter removed, …" (Blademane Baku): this way, where that isn't said too.
        Rule<G.CountersRemovedThisWay>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(
                Kinds: [Kind("counter")],
                Qualifiers: [.. g.CounterType is { } kind ? [Q(PatternOf(kind), "CounterKind")] : Array.Empty<Qualifier>(), Q(AffectedThisWay.RemovedThisWay)])));
        Rule<G.OneOfTwoPiles>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(ObjectKind.Pile)]), Count: new Fixed(1)));
        // "Target permanent or suspended card" (Timebender), "each permanent and each suspended card" (Dust of Moments): the
        // suspended cards in exile too, as one target or one choice with the permanent.
        Rule<G.CounterPlace>((g, ctx) =>
        {
            var place = LowerAs<Selector>(g.Permanent, ctx);
            if (!g.OrSuspendedCard || place is not ObjectSelector permanent)
                return place;
            var suspended = new ZoneRef(nameof(Zone.Exile), ctx.TextOf(g)?.Contains("card you own", StringComparison.OrdinalIgnoreCase) == true ? new PlayerSelector(PlayerKind.You) : null, State: "Suspended");
            return new Union([permanent, new ObjectSelector(permanent.Quantifier, new ObjectFilter(Kinds: [Kind("card")], Zone: suspended), Binding: permanent.Quantifier == Quantifier.Target ? permanent.Binding : null)],
                permanent.Quantifier is Quantifier.Each or Quantifier.All ? Connective.And : Connective.Or);
        });

        // Quantities.
        Rule<G.BasicLandTypesAmong>((g, ctx) => new DistinctCount(nameof(G.CountedAspect.BasicLandTypes), LowerAs<Selector>(g.Lands, ctx)));
        Rule<G.ScaledAmountExact>((g, ctx) => new Scaled(LowerAs<Quantity>(g.Base, ctx), g.Factor.ToString()));

        // Conditions.
        Rule<G.PlayerHasDesignation>((g, ctx) => new HasDesignation(Player(g.Player), g.Designation.ToString()));
        Rule<G.PlayerActionCount>((g, ctx) =>
            new Happened(
                new PlayerAction(
                    g.Player?.GetResolvedValue() is G.WhichPlayer which ? Player(which) : new PlayerSelector(g.Player?.GetResolvedValue() is G.PerfectSubject.They ? PlayerKind.ThatPlayer : PlayerKind.You),
                    g.Action.ToString(),
                    LowerAs<Selector>(g.What, ctx),
                    Count: new Bound(QuantityOf(g.Amount), Comparison.GreaterOrEqual)),
                nameof(G.TurnSpan.ThisTurn)));
        Rule<G.CastingChoiceMade>((g, ctx) => new ChoiceMade(g.Choice.ToString()));
        Rule<G.WhoseTurnCondition>((g, ctx) => new ItsPhase(new PhaseRef(g.Phase.ToString(), Whose: PlayerOf(g.Whose)), g.Copula == G.TurnCopula.IsNot));
        Rule<G.ObjectHasKeyword>((g, ctx) =>
            // "If a creature you control has flying", "if a creature card in your graveyard has flying": whether there is one that has it.
            g.Subject.GetResolvedValue() is not G.PermanentPhrase && LowerAs<Selector>(g.Subject, ctx) is ObjectSelector { Filter: { } among } any && ctx.TextOf(g)?.Contains(" has ") == true
                ? any with { Filter = among with { With = [.. among.With ?? [], new HasKeywords(Terms(g.Keywords, ctx))] } } is var having && among.Controller is { Player: PlayerSelector { Kind: PlayerKind.You } you, Negated: false, Relation: "Control" }
                    ? new Controls(you, having with { Filter = having.Filter with { Controller = null } }) : new ThereAre(having)
                : new HasKeywordsCondition(LowerAs<Selector>(g.Subject, ctx), Terms(g.Keywords, ctx), (ctx.TextOf(g) ?? "").Contains("n't")));
    }
}

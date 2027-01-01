namespace MTGRulesIR.Lowering;

/// <summary>Effects: the predicates of a subject, and the imperatives a spell or ability states.</summary>
public sealed partial class Lowerer
{
    static readonly System.Text.RegularExpressions.Regex _bareAction = new(@"\band (investigate|proliferate|populate|learn|explore)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    void RegisterEffects()
    {
        Rule<G.DestroyTarget>((g, ctx) =>
        {
            var objects = LowerAs<Selector>(g.Destroyed, ctx);
            var manner = g.Manner?.ToString();

            Effect effect = g.Verb == G.RemovalVerb.Exile
                ? new Exile(objects, g.UntilThisLeaves is null ? null : new UntilThisLeaves(), g.WithCounters is null ? null : CountersOf(Lower(g.WithCounters, ctx)), manner)
                : new Destroy(objects, manner);

            return g.AtEndOfCombat ? new Delayed(new PhaseEvent(new PhaseRef("EndOfCombatStep", "End")), effect) : effect;
        });

        Rule<G.DrawOrDiscardCards>((g, ctx) =>
        {
            var count = LowerAs<Quantity>(g.Quantity, ctx);
            if (g.PlusOne)
                count = new Adjusted(count, Adjustment: new Fixed(1));

            if (g.CardVerb == G.CardVerb.Draw)
                return new Draw(Actor(ctx), count, g.UpTo == true, g.Additional == true, ExceptFirstDraw: g.ExceptFirst is null ? null : true);

            var filter = g.Qualifier is null && g.Chosen is null ? null : FilterOf(ctx, qualifiers: g.Qualifier, narrowing: [g.Chosen]);
            return new Discard(Actor(ctx), count, filter, g.AtRandom, g.UpTo == true);
        });

        Rule<G.TapOrUntap>((g, ctx) =>
        {
            var objects = LowerAs<Selector>(g.Permanent, ctx);
            var during = g.During is null ? null : DurationOf(Lower(g.During, ctx));
            // "Tap enchanted permanent and investigate" (Hold for Questioning): any one word could be a card's short name, so the
            // keyword action had been read as a second thing to tap, this card.
            if (objects is Union { Members: [var first, Self] } && _bareAction.Match(ctx.TextOf(g) ?? "") is { Success: true } also)
            {
                var action = new KeywordAction([new KeywordInstance(char.ToUpperInvariant(also.Groups[1].Value[0]) + also.Groups[1].Value[1..].ToLowerInvariant())]);
                return new Sequence([g.Action == G.TapAction.Untap ? new Untap(first, during) : new Tap(first, during), action]);
            }

            return g.Action switch
            {
                G.TapAction.Tap => new Tap(objects, during),
                G.TapAction.Untap => new Untap(objects, during),
                _ => new TapOrUntap(objects, during),
            };
        });

        Rule<G.GainsBuffs>((g, ctx) =>
        {
            var duration = DurationOf(Lower(g.Duration, ctx));
            var perEach = g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx);
            List<Effect> pumps = [];

            foreach (var node in LowerAll(g.Buffs, ctx))
                pumps.Add(node is BuffGroup group ? PumpOf(group, duration, perEach, ctx) : EffectOf(node));

            foreach (var node in g.Further is null ? [] : LowerAll(g.Further.Buffs, ctx))
                pumps.Add(node is BuffGroup group ? PumpOf(group, duration, null, ctx) : EffectOf(node));

            return Seq([.. pumps]);
        });

        Rule<G.GainedOrLostBuff>((g, ctx) =>
            new BuffGroup(g.PermanentVerb, LowerAll(g.Buff, ctx), g.Additional == true, EitherOf: g.Buff.GetResolvedValue() is ManyOf<G.Buff> { Conjunction: Glyphotype.Conjunction.Or }));

        Rule<G.PowerToughnessMod>((g, ctx) =>
            new StatsMod(Signed(g.PowerSign, QuantityOf(g.PowerValue)), Signed(g.ToughnessSign, QuantityOf(g.ToughnessValue))));

        Rule<G.PowerToughness>((g, ctx) => new StatsMod(QuantityOf(g.Power), QuantityOf(g.Toughness)));

        Rule<G.DealDamage>((g, ctx) =>
        {
            var portions = LowerAll(g.Portions, ctx).Select(x => x as DamagePortion ?? new DamagePortion((Quantity)Opaque(typeof(Quantity), (x as IOpaque)?.Text ?? x.ToString(), x.GetType().Name), null)).ToList();
            // A portion's kind ("combat damage") is the damage's kind.
            var kind = portions.Select(x => x.Kind).FirstOrDefault(x => x is not null);
            return new DealDamage(ctx.Subject ?? new Self(), kind is null ? portions : portions.Select(x => x with { Kind = null }).ToList(), Kind: kind);
        });

        Rule<G.DamageTo>((g, ctx) =>
            // "Whenever a creature deals combat damage to that player this turn": the span of a trigger, which a portion of damage can't hold.
            g.ThisTurn && !ctx.TextBefore(g).Contains("would deal") ? Opaque(typeof(Quantity), ctx.TextOf(g), nameof(G.DamageTo))
            // "Would deal combat damage to a player": no amount, but a kind.
            : g.Amount.GetResolvedValue() is G.AnyDamage any && g.EqualTo is null
                ? new DamagePortion(null, LowerAs<Selector>(g.Recipient, ctx), any.Kind?.ToString())
                : new DamagePortion(g.EqualTo is null ? LowerAs<Quantity>(g.Amount, ctx) : LowerAs<Quantity>(g.EqualTo, ctx), LowerAs<Selector>(g.Recipient, ctx)));

        Rule<G.DamageAmount>((g, ctx) => QuantityOf(g.Quantity));

        Rule<G.GainOrLoseLife>((g, ctx) =>
        {
            var amount = Multiply(LowerAs<Quantity>(g.Amount, ctx), g.Multiplier is null ? null : LowerAs<Quantity>(g.Multiplier, ctx));
            return g.GainOrLose == G.GainOrLose.Gain ? new GainLife(Actor(ctx), amount) : new LoseLife(Actor(ctx), amount);
        });

        Rule<G.LifeQuantity>((g, ctx) => QuantityOf(g.Quantity));

        Rule<G.PlaceCounters>((g, ctx) =>
        {
            var objects = g.Place is null ? ctx.Subject ?? new Self() : LowerAs<Selector>(g.Place, ctx);
            // "Put your choice of a reach counter, a vigilance counter, or a trample counter on it": one of them.
            if (g.Action != G.CounterAction.Remove && g.Counters.GetResolvedValue() is G.ChoiceOfCounters choice
                && WrappedItems(choice.Options).Select(x => Lower(x, ctx)).ToList() is { Count: > 1 } kinds && kinds.All(x => x is CounterSpec))
                return new ChoiceOf([.. kinds.Select(x => (Effect)new PutCounters(objects, (CounterSpec)x))]);
            // "Put your choice of a reach, menace, trample, or haste counter on target dinosaur": the same, the kinds named once.
            if (g.Action != G.CounterAction.Remove && g.Counters.GetResolvedValue() is G.ChoiceOfCounterKinds named
                && named.Kinds.Items.OfType<G.CounterType>().ToList() is { Count: > 1 } named2)
                return new ChoiceOf([.. named2.Select(x => (Effect)new PutCounters(objects, new CounterSpec(PatternOf(x), new Fixed(1), false, null, null)))]);
            if (Lower(g.Counters, ctx) is not CounterSpec counters)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlaceCounters));
            // "Remove one or more +1/+1 counters from among creatures you control": as many as you like, and at least one.
            if (g.Action == G.CounterAction.Remove && counters is { Count: Fixed { Value: 1 }, Bound: nameof(G.CountComparison.OrMore) })
                counters = counters with { Count = new Special("OneOrMore"), Bound = null };
            return g.Action == G.CounterAction.Remove ? new RemoveCounters(objects, counters) : new PutCounters(objects, counters);
        });

        Rule<G.Counters>((g, ctx) =>
        {
            var kind = g.Kind?.GetResolvedValue() switch
            {
                G.CounterType type => PatternOf(type),
                G.PowerToughnessMod mod => ctx.TextOf(mod),
                _ => null,
            };

            // "Put another +1/+1 counter on it": one more.
            var count = g.Quantity.GetResolvedValue() is G.CounterSet.Another ? new Fixed(1) : LowerAs<Quantity>(g.Quantity, ctx);
            return new CounterSpec(kind, count, g.Additional, g.Bound?.ToString(), g.Prefix?.ToString());
        });

        Rule<G.CreateToken>((g, ctx) =>
        {
            var token = Lower(g.Token, ctx);
            var count = g.EqualTo is not null ? LowerAs<Quantity>(g.EqualTo, ctx) : token is TokenSpecWithCount withCount ? withCount.Count : null;
            // "Its controller creates a 3/3 green beast creature token", "target opponent creates …": the clause's subject where it is a player other than you.
            var creator = ctx.Subject switch
            {
                PlayerSelector { Kind: PlayerKind.You } => null,
                PlayerSelector or Reference => ctx.Subject,
                // "You and that player each create an x/x green treefolk creature token" (Sylvan Offering): both, where only you did.
                Union { Members: var makers } when makers.All(x => x is PlayerSelector or Reference) => ctx.Subject,
                // "Each opponent who voted for a choice you voted for creates a treasure token": players picked out by what they did.
                ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } => ctx.Subject,
                _ => null,
            };
            var made = TokenOf(token, ctx, g.Token);
            // "Create a tapped and attacking token that's a copy of it", "… a copy of another target attacking creature and that's tapped and attacking".
            if (made is TokenCopy copied && (ctx.TextOf(g) ?? "") is var said && System.Text.RegularExpressions.Regex.IsMatch(said, @"\b(that's|that are|and) (tapped and )?attacking\b|\btapped and attacking token"))
                made = copied with { Attacking = true, Tapped = copied.Tapped || said.Contains("tapped and attacking", StringComparison.OrdinalIgnoreCase) };
            return new CreateTokens(made, count, g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx), creator);
        });

        Rule<G.TokenDescription>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.With, ctx, other);
            var stats = Lower(g.Stats, ctx) as StatsMod;
            var name = g.Name ?? g.NameAfterKeywords;
            var types = Terms(g.Types.Items, ctx, other);
            var subtypes = g.Subtypes is null ? null : Terms(g.Subtypes.Items, ctx, other);
            // "A 2/2 elemental creature token that's all colors": said after the token.
            var colors = g.Colored is null ? Terms(g.Colors, ctx, other)
                : g.Colored.Colors.GetResolvedValue() is G.SetColor set ? (set == G.SetColor.AllColors ? [.. _allColors] : [])
                : Terms(g.Colored.Colors, ctx, other);
            var abilities = TokenAbilitiesOf(other, keywords);

            return new TokenSpecWithCount(
                new TokenSpec(
                    OrNull(types),
                    subtypes is null ? null : OrNull(subtypes),
                    OrNull(colors),
                    stats?.Power,
                    stats?.Toughness,
                    name is null ? null : ctx.TextOf(name)?.Replace("named ", "").Trim(),
                    OrNull(keywords),
                    OrNull(abilities),
                    // "Two 1/1 white soldier creature tokens that are tapped and attacking": said after the token too.
                    g.Tapped is G.EntryState.Tapped or G.EntryState.TappedAndAttacking || g.Attacking is G.EntersAttacking.TappedAndAttacking,
                    g.Tapped is G.EntryState.TappedAndAttacking || g.Attacking is not null,
                    ChosenColor: g.OfChosen is G.TokenOfChosen.ColorAndType or G.TokenOfChosen.Color,
                    ChosenType: g.OfChosen is G.TokenOfChosen.ColorAndType or G.TokenOfChosen.Type),
                QuantityOf(g.Quantity));
        });

        // A walker is a creature, not one of the predefined artifacts: a 2/2 black Zombie named Walker.
        Rule<G.PredefinedTokens>((g, ctx) =>
            new TokenSpecWithCount(g.Kind == G.PredefinedToken.Walker
                ? new TokenSpec(Types: ["Creature"], Subtypes: ["Zombie"], Colors: ["Black"], Power: new Fixed(2), Toughness: new Fixed(2), Name: "walker", Tapped: g.Tapped)
                : new TokenSpec(Predefined: g.Kind.ToString(), Tapped: g.Tapped), QuantityOf(g.Quantity)));

        Rule<G.Sacrifice>((g, ctx) =>
            new Sacrifice(Actor(ctx), g.ChosenBy is null ? LowerAs<Selector>(g.Sacrificed, ctx) : Narrow(LowerAs<Selector>(g.Sacrificed, ctx), Lower(g.ChosenBy, ctx), ctx, g.ChosenBy)));

        Rule<G.ReturnCard>((g, ctx) =>
            new ChangeZone(Sparing(LowerAs<Selector>(g.Returned, ctx), g.Except, ctx), ZoneOf(g.Destination, ctx)));

        Rule<G.PutIntoZone>((g, ctx) =>
        {
            var destination = g.Destination.GetResolvedValue();
            var zone = ZoneOf(destination, ctx) ?? new ZoneRef("?");
            var tapped = g.Tapped == true;
            var moved = ItselfOr(g.Moved, g.Moved.GetResolvedValue(), ctx);

            if (destination is G.ToTheBattlefieldUnderControl battlefield)
                return ToBattlefield(moved, battlefield, ctx) with { Tapped = tapped || (battlefield.State is G.EntryState.Tapped or G.EntryState.TappedAndAttacking || battlefield.StateAfterControl is G.EntryState.Tapped or G.EntryState.TappedAndAttacking) };

            List<Effect> with = [];
            if (destination is not G.IntoZone and not null)
                with.AddRange(EffectsOf(LowerAll(destination, ctx).Where(x => x is not ZoneRef)));

            return new ChangeZone(moved, zone, tapped, With: OrNull(with));
        });

        Rule<G.AddMana>((g, ctx) =>
            // "{B} or one mana of the chosen color": the two options side by side.
            g.Mana.GetResolvedValue() is G.ManaOrChosenColor either
                ? new AddMana([ManaOptionOf(Lower(either.Mana, ctx)), ManaOptionOf(Lower(either.Chosen, ctx))], g.Amount?.ToString())
                : new AddMana(LowerAll(g.Mana, ctx).Select(ManaOptionOf).ToList(), g.Amount?.ToString()));

        Rule<G.ManaCost>((g, ctx) => new ManaAmount(g.Items.Select(SymbolText).ToList()));
        Rule<G.ManaSymbol>((g, ctx) => new Term(SymbolText(g), nameof(G.ManaSymbol)));

        Rule<G.CantBeTargeted>((g, ctx) =>
        {
            List<IrNode> rest = [];
            var by = Terms(g.By, ctx, rest);
            List<Qualifier> qualifiers = [];
            QualifierChoice either = null;
            // "Aura spells", "abilities from artifact sources": the kind with its qualifiers (see TargetingObjects).
            foreach (var node in rest.ToList())
                if (node is ObjectFilter { Kinds: { } kinds } qualified)
                {
                    by.AddRange(kinds.Select(x => x.Value));
                    qualifiers.AddRange(qualified.Qualifiers ?? []);
                    either ??= qualified.With?.OfType<QualifierChoice>().FirstOrDefault();
                    rest.Remove(node);
                }
            if (by.Count == 0 || rest.Count > 0)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CantBeTargeted));
            var whose = g.Whose is null ? null : Lower(g.Whose, ctx) as Controlled;
            var period = g.Period is null ? null : new ThisTurn(g.Period.Period.ToString());
            // "Can't be the target of blue or black spells": of blue spells, and of black spells.
            if (either is { Options.Count: > 1 })
                return new Sequence(either.Options.Select(option => (Effect)new CantBeTargeted(ctx.Subject ?? new Self(), by, whose, period, [.. qualifiers, option])).ToList());
            return new CantBeTargeted(ctx.Subject ?? new Self(), by, whose, period, OrNull(qualifiers));
        });

        Rule<G.CombatRestriction>((g, ctx) =>
        {
            List<IrNode> rest = [];
            var actions = Terms(g.Action, ctx, rest);
            Selector by = null;
            string recipient = null;
            List<string> modifiers = [];
            List<Condition> conditions = [];

            foreach (var part in new object[] { g.Attacked, g.OrAction, g.By, g.AndOr, g.Blocked, g.Blockee, g.Condition })
                foreach (var node in LowerAll(part, ctx))
                    switch (node)
                    {
                        case Selector selector:
                            by = by is null ? selector : new Union([by, selector], Connective.Or);
                            break;
                        case Term { Vocabulary: nameof(G.CombatAction) } action:
                            actions.Add(action.Value);
                            break;
                        case Condition condition:
                            conditions.Add(condition);
                            break;
                        case Term { Vocabulary: nameof(G.AttackRecipient) } term:
                            recipient = term.Value;
                            break;
                        case Term { Vocabulary: nameof(G.CombatRestriction) } term:
                            modifiers.Add(term.Value);
                            break;
                        default:
                            rest.Add(node);
                            break;
                    }

            if (rest.Count > 0)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CombatRestriction));
            if (g.Alone)
                modifiers.Add("Alone");
            if (g.Except)
                modifiers.Add("Except");

            var duration = DurationOf(Lower(g.Duration ?? (object)g.LaterDuration ?? g.Blockee?.Duration, ctx));
            return new CombatRestriction(ctx.Subject ?? new Self(), actions, by, recipient, OrNull(modifiers), conditions.Count == 0 ? null : conditions.Count == 1 ? conditions[0] : new And(conditions), duration);
        });

        // "Where x is the number of cards looked at while scrying this way": what the scry that triggered the ability looked at.
        Rule<G.CardsLookedAtWhileScrying>((g, ctx) => new Special("ThatMany"));
        Rule<G.ForEach>((g, ctx) => Lower(g.Counted, ctx) is Quantity counted ? counted : new CountOf(LowerAs<Selector>(g.Counted, ctx)));
        Rule<G.EqualTo>((g, ctx) => LowerAs<Quantity>(g.Measure, ctx));
        Rule<G.NumberOf>((g, ctx) =>
            g.DifferentlyNamed == true ? new DistinctCount("Name", LowerAs<Selector>(g.Counted, ctx))
            : Lower(g.Counted, ctx) is Quantity counted ? counted
            : new CountOf(g.Other == true ? Narrow(LowerAs<Selector>(g.Counted, ctx), Q(Distinction.Other), ctx) : LowerAs<Selector>(g.Counted, ctx)));
        Rule<G.UpToCount>((g, ctx) => LowerAs<Quantity>(g.Count, ctx));
        Rule<G.AtLeastCount>((g, ctx) => LowerAs<Quantity>(g.Count, ctx));
        Rule<G.EntersWithCounters>((g, ctx) =>
        {
            // "With your choice of a reach counter or a vigilance counter on it": one of them, chosen as it enters.
            if (g.Counters.GetResolvedValue() is G.ChoiceOfCounters choice && WrappedItems(choice.Options).Select(x => Lower(x, ctx)).ToList() is { Count: > 1 } kinds && kinds.All(x => x is CounterSpec))
                return new ChoiceOf([.. kinds.Select(x => (Effect)new PutCounters(null, (CounterSpec)x))]);
            // "With a +1/+1 counter, a flying counter, a deathtouch counter, and a shield counter on it": each of them.
            // ("With two +1/+1 counters and a trample counter on it and with haste": the keyword as well.)
            if (g.Counters.GetResolvedValue() is ManyOf<G.Counters> several && g.PerEach is null
                && several.Items.Select(x => Lower(x, ctx)).ToList() is { Count: > 1 } specs && specs.All(x => x is CounterSpec))
                return g.AlsoWith is null
                    ? new Sequence([.. specs.Select(x => (Effect)new PutCounters(null, (CounterSpec)x))])
                    : Lower(g.AlsoWith.With, ctx) is HasKeywords { Keywords.Count: > 0 } alsoKeywords
                    ? new Sequence([.. specs.Select(x => (Effect)new PutCounters(null, (CounterSpec)x)), new Pump(new Self(), Keywords: alsoKeywords.Keywords.Select(x => new KeywordInstance(x)).ToList())])
                    : new OpaqueEffect(ctx.TextOf(g), nameof(G.EntersWithCounters));
            if (Lower(g.Counters, ctx) is not CounterSpec spec)
                return new OpaqueEffect(ctx.TextOf(g), nameof(G.EntersWithCounters));
            var counters = new PutCounters(null, spec with { Count = Multiply(spec.Count, g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx)) });
            // "… enters with two +1/+1 counters on it and with flying": the keyword is its own for as long as it stays.
            return g.AlsoWith is { } also && Lower(also.With, ctx) is HasKeywords { Keywords.Count: > 0 } has
                ? new Sequence([counters, new Pump(new Self(), Keywords: has.Keywords.Select(x => new KeywordInstance(x)).ToList())])
                : counters;
        });
    }

    /// <summary>The buffs a verb gives, before they're folded into a <see cref="Pump"/>.</summary>
    /// <remarks><paramref name="EitherOf"/>: one of them, joined with "or".</remarks>
    sealed record BuffGroup(G.PermanentVerb Verb, List<IrNode> Buffs, bool Additional, bool EitherOf = false) : IrNode;

    /// <summary>A token description with the count it was written with ("two 1/1 … tokens"), before the count moves to <see cref="CreateTokens"/>.</summary>
    sealed record TokenSpecWithCount(Token Token, Quantity Count) : IrNode;

    /// <summary>A buff group as a pump - stats, keywords, base stats - followed by any buff that is an effect of its own (becoming a type, say), each given the group's duration where it has none.</summary>
    Effect PumpOf(BuffGroup group, Duration duration, Quantity perEach, LoweringContext ctx)
    {
        // "Gets +1/-1 or -1/+1", "gets +x/+x or -x/-x", "has base power 1 or base toughness 1": the one or the other, chosen as it's done.
        if (group is { EitherOf: true, Buffs.Count: > 1 } && (group.Buffs.All(x => x is StatsMod) || group.Buffs.All(x => x is Term { Vocabulary: nameof(G.BasePowerToughness) })))
            return new ChoiceOf([.. group.Buffs.Select(x => PumpOf(group with { Buffs = [x], EitherOf = false }, duration, perEach, ctx))]);

        Quantity power = null, toughness = null;
        StatsMod baseStats = null;
        List<KeywordInstance> keywords = [];
        IReadOnlyList<KeywordInstance> choiceOf = null;
        List<Effect> other = [];

        foreach (var buff in group.Buffs)
            switch (buff)
            {
                case StatsMod stats:
                    power = stats.Power;
                    toughness = stats.Toughness;
                    break;
                case KeywordInstance keyword:
                    keywords.Add(keyword);
                    break;
                case KeywordChoice choice:
                    choiceOf = choice.Options;
                    break;
                case Term { Vocabulary: nameof(G.Keyword) } term:
                    keywords.Add(new KeywordInstance(term.Value));
                    break;
                case Term { Vocabulary: nameof(G.BasePowerToughness) } term when BaseStatsOf(term) is { } parsed:
                    baseStats = parsed;
                    break;
                case BecomesAspect { Duration: null } becomes:
                    other.Add(becomes with { Duration = duration });
                    break;
                case ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Ability) }] }:
                    other.Add(duration is null ? new LoseAllAbilities(ctx.Subject) : new Lasting(new LoseAllAbilities(ctx.Subject), duration));
                    break;
                // "Gains all creature types", "loses all creature types".
                case Animate { AllCreatureTypes: true } animate:
                    other.Add(group.Verb == G.PermanentVerb.Lose
                        ? new BecomesAspect(ctx.Subject, [new Term("AllCreatureTypes", nameof(CardAspectWord))], Negated: true, Duration: duration)
                        : animate with { Objects = ctx.Subject ?? animate.Objects, Duration = duration });
                    break;
                default:
                    other.Add(EffectOf(buff));
                    break;
            }

        var pump = new Pump(ctx.Subject, power, toughness, OrNull(keywords), baseStats, duration, group.Verb == G.PermanentVerb.Lose, perEach, choiceOf);
        return other.Count == 0 ? pump : Seq([pump, .. other]);
    }
}

namespace MTGRulesIR.Lowering;

/// <summary>The third round of rules, from the opaque report after the second: choices, playing cards, type and color changes, control, copies, replacements, forced combat, and more conditions and selectors.</summary>
public sealed partial class Lowerer
{
    void RegisterRoundThree()
    {
        // Glue and frames.
        Rule<G.ActionAndSubjectDoes>((g, ctx) => Joined(ctx.TextOf(g.First), LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.EffectForEach>((g, ctx) => WithSubject(ctx, g.Subject, () => TimesOf(LowerAs<Effect>(g.Effect, ctx), LowerAs<Quantity>(g.PerEach, ctx))));
        Rule<G.ForEachLeading>((g, ctx) => new ForEachOf(LowerAs<Effect>(g.Effect, ctx), LowerAs<Quantity>(g.Multiplier, ctx)));
        Rule<G.Otherwise>((g, ctx) => WithSubject(ctx, g.Subject, () => new Otherwise(LowerAs<Effect>(g.Predicate, ctx))));
        Rule<G.PredicateInstead>((g, ctx) => new Instead(LowerAs<Effect>(g.Predicate, ctx)));
        Rule<G.EffectThenInstead>((g, ctx) => new Instead(LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.AsLongAs>((g, ctx) =>
            new StaticAbility(
                LowerAs<Effect>(g.Effect, ctx),
                AspectsOf([Lower(g.Aspect, ctx)]) is { } aspects
                    ? new ObjectIs(LowerAs<Selector>(g.Subject, ctx), aspects, g.Assertion is G.Assertion.Isnt or G.Assertion.Wasnt, g.Assertion is G.Assertion.Was or G.Assertion.Wasnt ? "Was" : "Is")
                    : (Condition)Opaque(typeof(Condition), ctx.TextOf(g.Aspect), nameof(G.AsLongAs))));
        Rule<G.AlternativeCost>((g, ctx) =>
        {
            var alternative = Lower(g.Replaced, ctx) switch
            {
                Term replaced => new AlternativeCost(LowerAs<Cost>(g.Cost, ctx), replaced.Value, g.AdditionalCost is null ? null : CostOf(Lower(g.AdditionalCost, ctx), g.AdditionalCost, ctx), g.Provided is null ? null : LowerAs<Condition>(g.Provided, ctx)),
                // "Rather than pay the mana cost for spells you cast", "rather than pay cycling costs": a cost replaced on other spells or abilities.
                AlternativeCost forOthers => forOthers with { Cost = LowerAs<Cost>(g.Cost, ctx), Additional = g.AdditionalCost is null ? null : CostOf(Lower(g.AdditionalCost, ctx), g.AdditionalCost, ctx), If = g.Provided is null ? null : LowerAs<Condition>(g.Provided, ctx) },
                _ => Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.AlternativeCost)),
            };
            // "Once each turn, you may pay {0} rather than pay the mana cost for a colorless spell you cast from your hand": the
            // permanent's alternative, usable once a turn ("once during each of your turns": and only on yours).
            // "The first equip ability you activate during each of your turns": the offer stands on your turns.
            if (alternative is AlternativeCost { Replaces: "FirstCycling" or "Equip" or "PowerUp", Spells: null } first && g.Replaced.GetResolvedValue() is G.ReplacedKeywordCost { Scope: not null } replacedFirst
                && replacedFirst.Scope.GetResolvedValue() is G.FirstCardCycled or G.FirstAbilityEachTurn { Turns: G.FirstDrawTurns.EachOfYourTurns })
                return new StaticAbility(new AlternativeCostOffer(first),
                    While: replacedFirst.Scope.GetResolvedValue() is G.FirstAbilityEachTurn ? new ItsPhase(new PhaseRef("Turn", Whose: new PlayerSelector(PlayerKind.You))) : null);
            if (g.Once is not { } once || alternative is not AlternativeCost { Spells: not null } granted)
                return alternative;
            if (once == G.OncePerTurnWindow.EachOfYourTurns)
                granted = granted with { If = new ItsPhase(new PhaseRef("Turn", Whose: new PlayerSelector(PlayerKind.You))) };
            return new AbilityGroup([granted, new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true)]);
        });
        Rule<G.BecomesTargetTrigger>((g, ctx) =>
            new TriggeredAbility(
                new ObjectEvent(LowerAs<Selector>(g.Subject, ctx), ["BecomesTarget"], Only: g.FirstTime ? "FirstTimeEachTurn" : null, By: Lower(g.Source, ctx) is Term source ? source.Value : null, ByController: Lower(g.Controller, ctx) as Controlled),
                LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.DieReplacement>((g, ctx) =>
        {
            var dying = LowerAs<Selector>(g.Dying, ctx);
            return new Replacement(new ObjectEvent(dying, [g.Event.ToString()]), new Exile(dying, Manner: g.Anywhere ? "InsteadOfAnywhereElse" : null), g.Period is null ? null : new ThisTurn(g.Period.Period.ToString()));
        });
        Rule<G.WouldHappen>((g, ctx) =>
        {
            var subject = LowerAs<Selector>(g.Subject, ctx);
            var previous = ctx.Subject;
            ctx.Subject = subject;
            try
            {
                // "Would die", "would be put into a graveyard": an event of the subject's rather than an effect.
                var what = Lower(g.Predicate, ctx);
                if (what is ObjectEvent { Subject: null } happening)
                    return happening with { Subject = subject };
                return new WouldHappen(subject, Coerce<Effect>(what, g.Predicate, ctx));
            }
            finally
            {
                ctx.Subject = previous;
            }
        });
        Rule<G.LevelUpRestriction>((g, ctx) => new ActivationLimits([new Timing(nameof(TimingKind.SorcerySpeed), Keyword: g.Keyword.ToString())]));
        Rule<G.SagaSacrificeAfter>((g, ctx) => null);
        Rule<G.ScryOneLook>((g, ctx) => new LookAt(new PlayerSelector(PlayerKind.You), TopOfLibrary(new Fixed(1), new PlayerSelector(PlayerKind.You))));
        Rule<G.QuotedAbility>((g, ctx) => AsAbility(Lower(g.Ability, ctx), ctx, g.Ability));

        // Effects.
        Rule<G.Choose>((g, ctx) =>
        {
            // "Choose a card at random in your graveyard".
            if ((g.Choices.GetResolvedValue() is OneOfBase inner ? inner.GetResolvedValue() : g.Choices.GetResolvedValue()) is G.CardAtRandom && LowerAs<Selector>(g.Choices, ctx) is ObjectSelector { Filter: { } lot } one)
                return new ChooseEffect(Actor(ctx), ["RandomObject"], [one with { Filter = lot with { Qualifiers = null } }]);
            // "Choose a player at random": either player, chosen by no one.
            if (g.AtRandom == true && ctx.TextOf(g)?.Contains("choose a player at random") == true)
                return new ChooseEffect(Actor(ctx), ["RandomPlayer"]);
            // "Choose a creature at random": one of the objects named, by lot.
            if (g.AtRandom == true && LowerAll(g.Choices, ctx) is [ObjectSelector randomFrom])
                return new ChooseEffect(Actor(ctx), ["RandomObject"], [randomFrom]);
            // "As this creature enters, choose a basic land type at random."
            if (g.AtRandom == true && ctx.TextOf(g)?.Contains("choose a basic land type at random") == true)
                return new ChooseEffect(Actor(ctx), ["BasicLandType"], AtRandom: true);
            // "Choose an opponent at random": with two players, the one opponent; anything else chosen at random isn't read.
            if (g.AtRandom == true && ctx.TextOf(g)?.Contains("choose an opponent at random") != true)
                return new OpaqueEffect(ctx.TextOf(g), nameof(G.Choose));
            // "Choose a creature card from among them".
            if (g.Choices.GetResolvedValue() is G.ChoosableThing thing && thing.GetResolvedValue() is G.CardsFromAmong some && LowerAs<Selector>(some, ctx) is ObjectSelector { UpTo: false, Filter: { } wanted } those)
                return new ChooseCards(Actor(ctx), those.Count ?? new Fixed(1), wanted with { With = OrNull(wanted.With.Where(x => x is not Related { Relation: Relation.Among }).ToList()) }, LowerAs<Selector>(some.Among, ctx));
            List<string> kinds = [];
            List<Selector> from = [];
            // "An artifact, a creature, an enchantment, and a planeswalker from among the nonland permanents they control": one of each, all from those.
            if (g.Choices.GetResolvedValue() is G.KindsFromAmong among && LowerAs<Selector>(among.Pool, ctx) is ObjectSelector pool)
                from.AddRange(among.Kinds.Items.Select(x => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: TermsOf(x.Kind, ctx), With: [new Related(Relation.Among, pool with { Quantifier = Quantifier.All })]))));
            else foreach (var choice in LowerAll(g.Choices, ctx))
                if (choice is Term term)
                    kinds.Add(term.Value);
                else
                    from.Add(Coerce<Selector>(choice, g.Choices, ctx));
            var except = g.Except is null ? null : Lower(g.Except, ctx) switch { TermSet set => set.Members.Select(x => x.Value).ToList(), Term term => [term.Value], _ => [ctx.TextOf(g.Except)] };
            // "Choose a number between 0 and 13": a number, within those bounds.
            if (kinds is ["NumberInRange"] && System.Text.RegularExpressions.Regex.Match(ctx.TextOf(g) ?? "", @"between ([0-9]+) and ([0-9]+)") is { Success: true } range)
                return new ChooseEffect(Actor(ctx), ["Number"], OrNull(from), except, [int.Parse(range.Groups[1].Value), int.Parse(range.Groups[2].Value)]);
            return new ChooseEffect(Actor(ctx), OrNull(kinds), OrNull(from), except);
        });
        // (Energy is paid beside the mana, which is none.)
        Rule<G.PlayCard>((g, ctx) => g.ByPaying?.GetResolvedValue() is G.ByPayingOther { Payment: G.InsteadOfMana.EnergyEqualToManaValue }
            ? new PlayCard(Actor(ctx), LowerAs<Selector>(g.Card, ctx), g.From?.ToString(), false, new PayMana(["{0}"]), DurationOf(Lower(g.Period, ctx)), Extra: new PayEnergy(new CharacteristicOf(new Self(), "ManaValue")))
            : new PlayCard(Actor(ctx), LowerAs<Selector>(g.Card, ctx), g.From?.ToString(), g.Free is not null, g.ByPaying is null ? null : LowerAs<Cost>(g.ByPaying, ctx),
                // ("You may play them this turn without paying their mana costs": the period is said before the price.)
                DurationOf(Lower(g.Period, ctx)) ?? DurationOf(Lower(g.Free?.Period, ctx))));
        Rule<G.IsOfType>((g, ctx) =>
        {
            List<IrNode> nodes = LowerAll(g.Kind, ctx);
            // "Becomes a legendary 8/12 spirit creature with trample until end of turn": what it becomes, and legendary beside it.
            if (g.Legendary == true && nodes is [TokenSpec described])
            {
                var lasts = DurationOf(Lower(g.Duration, ctx));
                // (Legendary first: "it's still a land" follows what it becomes.)
                return Seq(new BecomesAspect(ctx.Subject ?? new Self(), [new Term("Legendary", nameof(G.Supertype))], InAddition: true, Duration: lasts),
                    AnimateOf(described, ctx.Subject ?? new Self(), g.InAddition, lasts));
            }
            if (g.Legendary == true)
                nodes.Insert(0, new Term("Legendary", nameof(G.Supertype)));
            return BecomesOf(nodes, g.InAddition, DurationOf(Lower(g.Duration, ctx)), g.Verb.ToString(), ctx, g);
        });
        Rule<G.BecomesCharacteristic>((g, ctx) => g.Value.GetResolvedValue() is G.LostDesignation.Unprepared
            ? new BecomesAspect(ctx.Subject ?? new Self(), [new Term(nameof(G.PermanentDesignation.Prepared), nameof(G.PermanentDesignation))], Negated: true, Duration: DurationOf(Lower(g.Duration, ctx)), Verb: g.Verb.ToString())
            : BecomesOf([Lower(g.Value, ctx)], g.InAddition, DurationOf(Lower(g.Duration, ctx)), g.Verb.ToString(), ctx, g));
        Rule<G.PayLifeOrEnergy>((g, ctx) =>
            new PayCost(g.Amount.GetResolvedValue() switch
            {
                G.LifeQuantity life => new PayLife(QuantityOf(life.Quantity)),
                G.ManaCost energy => new PayMana(energy.Items.Select(SymbolText).ToList()),
                G.EnergyAmount energy => EnergyCostOf(energy, ctx),
                var other => CostOf(Lower(other, ctx) is Quantity amount ? new PayLife(amount) : Lower(other, ctx), other, ctx),
            }, ctx.Subject, PerEach: g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx)));
        // "It explores, then it explores again": the "again" is the same action once more, already its own step.
        Rule<G.PerformsKeywordAction>((g, ctx) =>
            new KeywordAction([new KeywordInstance(g.Action.ToString(), g.Amount is { } amount ? QuantityOf(amount) : null,
                // "Amasses goblins 2": what kind the army becomes.
                Parameter: g.Action == G.CreatureKeywordAction.Amass && ctx.TextOf(g)?.Split(' ') is [_, var army, ..] ? char.ToUpperInvariant(army[0]) + army[1..] : null)]));
        Rule<G.GainControl>((g, ctx) => new GainControl(Actor(ctx), LowerAs<Selector>(g.Permanent, ctx), DurationOf(Lower(g.Duration, ctx))));
        Rule<G.ManaSpendingRestriction>((g, ctx) =>
            LowerAll(g.Uses, ctx).Select(x => x as Playable).ToList() is var uses && uses.All(x => x is not null)
                // "A creature spell of the chosen type or a legendary creature spell": either is a use of its own.
                ? new ManaRestriction(g.Rule.ToString(), uses.SelectMany(use => use.What is Union { Conjunction: Connective.Or } either ? either.Members.Select(what => use with { What = what }) : [use]).ToList())
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ManaSpendingRestriction)));
        Rule<G.CopySpell>((g, ctx) => ForEachOther(g.Times?.GetResolvedValue() as G.ForEachOtherTarget, ctx) is var eachOther ?
            new CopySpell(
                LowerAs<Selector>(g.Spell, ctx),
                g.Times is null || eachOther is not null ? null : Lower(g.Times, ctx) switch
                {
                    Term { Value: "Twice" } => new Fixed(2),
                    Term { Value: "XTimes" } => new Variable("x"),
                    Quantity times => times,
                    var other => Coerce<Quantity>(other, g.Times, ctx),
                },
                g.NewTargets,
                g.Except is null ? null : Lower(g.Except, ctx),
                ForEachTarget: eachOther,
                // "That player copies that spell for each other creature they control": the copies are the caster's.
                Controller: eachOther is not null && ctx.Subject is not null and not PlayerSelector { Kind: PlayerKind.You }
                    ? new PlayerSelector(PlayerKind.ControllerOf, LowerAs<Selector>(g.Spell, ctx))
                    // "Whenever a player casts an instant or sorcery spell, that player copies it" (Bonus Round): so is the one copy.
                    : ctx.Subject is Reference { Text: "that player" } copier ? copier : null) : null);
        Rule<G.DiscardHand>((g, ctx) => new Discard(Actor(ctx), new Special("All")));
        Rule<G.DiscardThisCard>((g, ctx) => new Discard(Actor(ctx), new Fixed(1), new ObjectFilter(With: [new Related(Relation.Is, new Self())])));
        Rule<G.GetEnergy>((g, ctx) => new GetEnergy(Actor(ctx), Multiply(LowerAs<Quantity>(g.Amount, ctx), g.Multiplier is null ? null : LowerAs<Quantity>(g.Multiplier, ctx))));
        // "Target creature attacks target opponent this turn if able": both targets are chosen up front.
        Rule<G.AttacksTargetOpponent>((g, ctx) =>
            new MustCombat(ctx.Subject ?? new Self(), ["Attack"], "ThisTurn", new PlayerSelector(PlayerKind.TargetOpponent)));
        Rule<G.AttacksIfAble>((g, ctx) =>
            new MustCombat(ctx.Subject ?? new Self(), g.OrBlocks ? [g.Action.ToString(), "Block"] : [g.Action.ToString()], g.Period?.ToString(),
                // "Choose an opponent at random. {this} attacks that player this combat if able": the player, and not a planeswalker of theirs.
                Defender: g.ThatPlayer == true ? new PlayerSelector(PlayerKind.ThatPlayer) : g.You ? new PlayerSelector(PlayerKind.You) : null));
        // "… and is goaded": attacks each combat if able (a player other than you, with two players, there is none), and is a goaded creature.
        Rule<G.IsGoaded>((g, ctx) => g.RestOfGame == true
            // "The tokens are goaded for the rest of the game": goaded now, for good.
            ? (IrNode)new KeywordAction([new KeywordInstance("Goad", Parameter: "RestOfGame")], Objects: ctx.Subject ?? new Self())
            // "Creatures your opponents control with power less than baeloth's power are goaded": for as long as it says so.
            : new MustCombat(ctx.Subject ?? new Self(), ["Attack"], Goaded: true));
        Rule<G.CanAttackAsThough>((g, ctx) =>
            new CanAsThough(
                ctx.Subject ?? new Self(),
                g.Action.ToString(),
                g.Keyword.ToString(),
                ctx.TextOf(g.Possession)?.Contains("had") == true && ctx.TextOf(g.Possession)?.Contains("didn't") != true,
                g.Blocked is null ? null : LowerAs<Selector>(g.Blocked, ctx),
                g.Duration is null ? null : DurationOf(Lower(g.Duration, ctx)),
                DurationOf(Lower(g.While, ctx))));
        Rule<G.CantBeRegenerated>((g, ctx) => new CantBeRegenerated(ctx.Subject ?? new Self(), g.Duration is null ? null : new ThisTurn(g.Duration.Period.ToString())));
        Rule<G.RevealCards>((g, ctx) => new Reveal(Actor(ctx), LowerAs<Selector>(g.Cards, ctx)));
        Rule<G.RevealUntil>((g, ctx) => new RevealUntil(Actor(ctx), g.Verb.ToString(), g.Library.GetResolvedValue() is It ? new ZoneRef("Library", Actor(ctx)) : ZoneOf(g.Library, ctx), LowerAs<Event>(g.StopCondition, ctx)));
        Rule<G.LookAndRearrange>((g, ctx) => Seq(new LookAt(Actor(ctx), LowerAs<Selector>(g.What, ctx)), LowerAs<Effect>(g.Rearrangement, ctx)));
        Rule<G.PlayFromZone>((g, ctx) =>
        {
            var plays = LowerAll(g.Plays, ctx).Select(x => x as Playable).ToList();
            if (plays.Any(x => x is null))
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlayFromZone));
            // "From among those cards": the cards themselves, wherever they are (exiled, usually).
            if (g.Source.GetResolvedValue() is G.AmongThem among)
                return new MayPlayFrom(Actor(ctx), plays, among.Cards.GetResolvedValue() is G.OwnedCardsInZones && LowerAs<Selector>(among.Cards, ctx) is ObjectSelector { Filter.Zone: { } held } ? new ZoneRef(held.Zone) : null, g.Free, g.Using is null ? null : LowerAs<Cost>(g.Using, ctx), DurationOf(Lower(g.Duration, ctx)), Among: LowerAs<Selector>(among.Cards, ctx));
            return ZoneOf(g.Source, ctx) is { } from
                ? new MayPlayFrom(Actor(ctx), plays, from, g.Free, g.Using is null ? null : LowerAs<Cost>(g.Using, ctx), DurationOf(Lower(g.Duration, ctx)))
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PlayFromZone));
        });
        Rule<G.PowerAndItsToughnessEqual>((g, ctx) =>
        {
            // "Create a black zombie creature token. Its power is equal to that card's power and …": the token's (TokenAbilities).
            var token = g.Object.GetResolvedValue() is Glyphotype.BackReferences.Its && ctx.TextBefore(g) is { } before && System.Text.RegularExpressions.Regex.IsMatch(before, @"\btoken\b[^.]*\.\s*$");
            var set = token ? new Reference(null, TokenAbilities.TheToken) : LowerAs<Selector>(g.Object, ctx);
            var (power, toughness) = (LowerAs<Quantity>(g.Power, ctx), LowerAs<Quantity>(g.Toughness, ctx));
            // "The total power of the exiled cards and … their total toughness": of those same cards.
            if (power is TotalOf { Of: var summed } && toughness is TotalOf { Of: Reference } theirs)
                toughness = theirs with { Of = summed };
            return Seq(
                new SetStats(set, nameof(G.PowerAndOrToughness.Power), power),
                new SetStats(set, nameof(G.PowerAndOrToughness.Toughness), toughness));
        });
        Rule<G.PowerToughnessEqual>((g, ctx) => new SetStats(LowerAs<Selector>(g.Object, ctx), g.PowerAndOrToughness.ToString(), LowerAs<Quantity>(g.Amount, ctx)));
        Rule<G.SearchFor>((g, ctx) =>
            LowerAs<Selector>(g.Owner, ctx) is var owner
                ? new SearchLibrary(owner, g.Zones.ToString(), Wanted(g.Wanted, ctx), Ending: g.FollowUp is null ? null : SearchFollowUp(g.FollowUp.ToString(), owner))
                : null);
        Rule<G.DrawOrDiscardCardsEqualTo>((g, ctx) =>
        {
            var count = LowerAs<Quantity>(g.Count, ctx);
            return g.CardVerb.GetResolvedValue() switch
            {
                G.CardVerb.Draw => new Draw(Actor(ctx), count),
                G.CardVerb.Discard => new Discard(Actor(ctx), count),
                _ => new Mill(Actor(ctx), count),
            };
        });
        // "Target player shuffles their library": "their" is the one who shuffles.
        Rule<G.ShuffleLibrary>((g, ctx) =>
            new Shuffle(g.Library is null || ctx.Subject is PlayerSelector && LowerAs<Selector>(g.Library.Whose, ctx) is PlayerSelector { Kind: PlayerKind.ThatPlayer }
                ? Actor(ctx)
                : LowerAs<Selector>(g.Library.Whose, ctx)));
        Rule<G.DestroyAll>((g, ctx) =>
            new Destroy(LowerAs<Selector>(g.Destroyed, ctx) is ObjectSelector selector ? selector with { Quantifier = Quantifier.All } : LowerAs<Selector>(g.Destroyed, ctx)));

        // Conditions.
        Rule<G.PlayerDidThisTurn>((g, ctx) =>
            // "If you've cast both a creature spell and a noncreature spell this turn": one of each.
            g.What?.GetResolvedValue() is G.BothSpells both
                ? (Condition)new And([.. new[] { both.First, both.Second }.Select(spell =>
                    new Happened(new PlayerAction(LowerAs<Selector>(g.Player, ctx), g.Action.ToString(), LowerAs<Selector>(spell, ctx), g.FromHand), g.Turn.ToString()))])
                : new Happened(
                new PlayerAction(LowerAs<Selector>(g.Player, ctx), g.Action.ToString(), g.What is null ? null : ActedOnCard(LowerAs<Selector>(g.What, ctx)), g.FromHand),
                g.Turn.ToString()));
        Rule<G.PermanentDidThisTurn>((g, ctx) =>
            g.Event == G.PastPermanentEvent.HasntBeenExerted ? new Not(new Happened(new ObjectEvent(LowerAs<Selector>(g.Who, ctx), ["Exerted"]), g.Turn.ToString())) :
            (Condition)new Happened(
                new ObjectEvent(LowerAs<Selector>(g.Who, ctx), [g.Event.ToString()], g.UnderYourControl ? new PlayerSelector(PlayerKind.You) : g.UnderAnOpponentsControl ? new PlayerSelector(PlayerKind.AnyOpponent) : null),
                g.Turn.ToString()));
        Rule<G.CardTypesCountCondition>((g, ctx) =>
        {
            var count = new DistinctCount(Lower(g.Kinds, ctx) is Term kinds ? kinds.Value : ctx.TextOf(g.Kinds), LowerAs<Selector>(g.Among, ctx));
            return g.Count.GetResolvedValue() switch
            {
                G.AtLeastCount atLeast => new CompareCount(count, Comparison.GreaterOrEqual, LowerAs<Quantity>(atLeast.Count, ctx)),
                G.Quantity exact => new CompareCount(count, Comparison.Equal, QuantityOf(exact)),
                _ => new CompareCount(count, Comparison.GreaterOrEqual, new Fixed(1)),
            };
        });
        Rule<G.ControlsMoreThan>((g, ctx) =>
            new CompareControl(LowerAs<Selector>(g.Controller, ctx), LowerAs<Selector>(g.Permanents, ctx), g.Bound.ToString(), LowerAs<Selector>(g.Compared, ctx)));
        // "Your devotion to white and black is less than seven", "… is seven or greater".
        Rule<G.DevotionThreshold>((g, ctx) => g.LessThan == g.OrGreater
            ? Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.DevotionThreshold))
            : (IrNode)new CompareCount(LowerAs<Quantity>(g.Devotion, ctx), g.LessThan == true ? Comparison.Less : Comparison.GreaterOrEqual, QuantityOf(g.Threshold)));
        Rule<G.HandSizeCondition>((g, ctx) =>
            Lower(g.Size, ctx) switch
            {
                Quantity size => new HandSize(LowerAs<Selector>(g.Player, ctx), size, Verb: g.Verb.ToString()),
                Compared compared => new HandSize(LowerAs<Selector>(g.Player, ctx), ComparedTo: compared, Verb: g.Verb.ToString()),
                _ => Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.HandSizeCondition)),
            });
        Rule<G.InZone>((g, ctx) => ZoneOf(g.Zone, ctx));
        Rule<G.ExiledState>((g, ctx) => new ZoneRef("Exile", State: g.State.ToString(), WithCounters: g.Counters is null ? null : (Lower(g.Counters, ctx) is var held && held is WithCounters { Other: null, Counters: { } on } ? on : CountersOf(held)) ?? new CounterSpec(OpenSlots.Placeholder, null)));

        // Selectors and qualifiers.
        Rule<G.ThisObject>((g, ctx) => new Self());
        Rule<G.PlayersHand>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef("Hand", LowerAs<Selector>(g.Owner, ctx)))));
        Rule<G.NextDamage>((g, ctx) => QuantityOf(g.Quantity));
        Rule<G.SpellCaster>((g, ctx) => new CastBy(LowerAs<Selector>(g.Player, ctx), g.Relation.ToString(), g.From?.ToString(), g.ThisTurn == true, g.During is null ? null : PhaseRefOf(g.During, ctx)));
        Rule<G.WithCharacteristicValue>((g, ctx) => new CharacteristicBound([g.Characteristic.ToString()], LowerAs<Quantity>(g.Value, ctx), Comparison.Equal));
        Rule<G.WithCountersOnIt>((g, ctx) => Lower(g.Counters, ctx) is CounterSpec spec ? new WithCounters(spec) : new WithCounters(null, Lower(g.Counters, ctx)));
        Rule<G.ThatMuchLife>((g, ctx) =>
            AdjustedOf(new Special("ThatMuch"), g.Factor, g.Adjustment, ctx));
        Rule<G.CombatantsBy>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, narrowing: [g.With]), Count: g.Count is null ? null : LowerAs<Quantity>(g.Count, ctx)));
        Rule<G.AffectedThisWay>((g, ctx) =>
        {
            var filter = FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, narrowing: [g.Chosen, g.From]);
            // "Return any number of target … permanents you control to their owners' hands. Draw a card for each card returned to your hand this way"
            // (Paradoxical Outcome): not for what went to another player's.
            if (g.Action == G.ThisWayAction.Returned && filter.Zone is null && ctx.TextOf(g)?.Contains("returned to your hand", StringComparison.OrdinalIgnoreCase) == true)
                filter = filter with { Zone = new ZoneRef("Hand", new PlayerSelector(PlayerKind.You)) };
            return new ObjectSelector(Quantifier.Those, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(g.Action + "ThisWay", "AffectedThisWay")] });
        });
        Rule<G.RevealedFromHand>((g, ctx) =>
        {
            var hand = new ZoneRef("Hand", PlayerOf(g.Whose), g.Opening ? "Opening" : null);
            var wanted = LowerAs<Selector>(g.Wanted, ctx);
            var selector = wanted is ObjectSelector objects
                ? objects with { Filter = (objects.Filter ?? new ObjectFilter()) with { Zone = hand, Qualifiers = g.AtRandom ? [.. objects.Filter?.Qualifiers ?? [], Q(Manner.AtRandom)] : objects.Filter?.Qualifiers } }
                : wanted;
            if (g.Sharing is not null && selector is ObjectSelector alike)
                selector = Narrow(alike, Lower(g.Sharing, ctx), ctx, g.Sharing);
            return g.Count is null || selector is not ObjectSelector counted ? selector : counted with { Count = LowerAs<Quantity>(g.Count, ctx) };
        });
        Rule<G.ThisOrAnother>((g, ctx) =>
            new Union([new Self(), new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifier, controller: g.Controller, narrowing: [g.With]), Other: true)], Connective.Or));
        Rule<G.PlayerOrPermanent>((g, ctx) => new Union([Player(g.Player), LowerAs<Selector>(g.Permanent, ctx)], Connective.Or));
        Rule<G.PermanentOrPlayer>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("permanent"), Kind("player")])));
        Rule<G.YouAndEach>((g, ctx) => new Union([new PlayerSelector(PlayerKind.You), LowerAs<Selector>(g.Each, ctx)]));
        // "Cerebral Eruption deals damage … to that player and each creature that player controls", "to you and any target".
        Rule<G.PlayerAndEach>((g, ctx) => new Union([LowerAs<Selector>(g.Player, ctx), LowerAs<Selector>(g.Each, ctx)]));
        Rule<G.YouAndTarget>((g, ctx) => new Union([new PlayerSelector(PlayerKind.You), LowerAs<Selector>(g.Target, ctx)]));
        Rule<G.TargetAndEach>((g, ctx) => new Union([LowerAs<Selector>(g.Target, ctx), LowerAs<Selector>(g.Each, ctx)]));
        // "Target spell or nonland permanent an opponent controls": the qualifiers and the controller narrow both kinds.
        Rule<G.TargetSpellOrPermanent>((g, ctx) => new ObjectSelector(Quantifier.Target, FilterOf(ctx, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.With]) with { Kinds = [Kind("spell"), Kind(g.Kind)] }));
        Rule<G.ControlledByWho>((g, ctx) => new Controlled(Player(g.Controller)));
        Rule<G.TargetingObjects>((g, ctx) =>
        {
            var qualifiers = LowerAll(g.Qualifier, ctx).OfType<Qualifier>().ToList();
            return qualifiers.Count == 0 && g.From is null
                ? new Term(g.Kinds.ToString(), nameof(G.TargetingObjects))
                : new QualifiedKind(new Term(g.Kinds.ToString(), nameof(G.TargetingObjects)), [.. qualifiers, .. g.From is null ? [] : new[] { Q(ctx.TextOf(g.From), "From") }]);
        });
        // (A grant, for what finds the quoted ability later in the lowering; at its end the abilities are the token's own: TokensOwn.)
        Rule<G.TokenWithQuotedAbility>((g, ctx) =>
            Lower(g.Token, ctx) is TokenSpecWithCount { Token: TokenSpec spec } token
                ? token with { Token = spec with { Abilities = [.. spec.Abilities ?? [], AsAbility(Lower(g.Quoted, ctx), ctx, g.Quoted)] } }
                : new OpaqueToken(ctx.TextOf(g), nameof(G.TokenWithQuotedAbility)));
    }
}

namespace MTGRulesIR.Lowering;

/// <summary>The fourth round of rules: the parts the third round's effects are made of - split placements, cards from among a group, play permissions, described kinds, arithmetic amounts, counters as things counted, quoted abilities on tokens.</summary>
public sealed partial class Lowerer
{
    void RegisterRoundFour()
    {
        Rule<G.PutSplitCards>((g, ctx) => Lower(g.Split, ctx));
        Rule<G.SplitLookedAtCards>((g, ctx) =>
            Seq(
                // "Put one onto the battlefield tapped and the other into your hand": the state is said with the place.
                g.Chosen.GetResolvedValue() is G.ToTheBattlefieldUnderControl onto
                    ? ToBattlefield(LowerAs<Selector>(g.Cards, ctx), onto, ctx)
                    : new ChangeZone(LowerAs<Selector>(g.Cards, ctx), ZoneOf(g.Chosen, ctx) ?? new ZoneRef("?")),
                g.Rest.GetResolvedValue() is G.ToTheBattlefieldUnderControl rest
                    ? ToBattlefield(new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [Kind("card")])), rest, ctx)
                    : new ChangeZone(new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [Kind("card")])), ZoneOf(g.Rest, ctx) ?? new ZoneRef("?"))));
        Rule<G.CardsFromAmong>((g, ctx) =>
        {
            var count = g.Count.GetResolvedValue();
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.Bound]) with { Kinds = [Kind("card")] };
            return new ObjectSelector(
                Quantifier.Count,
                filter with { With = [.. filter.With ?? [], new Related(Relation.Among, LowerAs<Selector>(g.Among, ctx))] },
                Count: count switch { G.UpToCount upTo => LowerAs<Quantity>(upTo.Count, ctx), G.Quantity quantity => QuantityOf(quantity), _ => null },
                UpTo: count is G.UpToCount);
        });
        Rule<G.PutThemBack>((g, ctx) =>
            new ChangeZone(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")])), new ZoneRef("Library", Position: nameof(Position.Top), Order: nameof(G.LibraryOrder.AnyOrder))));
        Rule<G.PlayableLands>((g, ctx) =>
            new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifier) with { Kinds = [Kind(G.CardType.Land)] }));
        Rule<G.PlayPermission>((g, ctx) => new Playable(g.Verb?.ToString(), LowerAs<Selector>(g.What, ctx)));
        Rule<G.TopOfLibrary>((g, ctx) => new ZoneRef("Library", LowerAs<Selector>(g.Owner, ctx), "Top"));
        Rule<G.CardsInPlayersZone>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: ZoneOf(g.Zone, ctx))));
        Rule<G.DamagedPermanent>((g, ctx) =>
            Lower(g.Source, ctx) switch
            {
                Selector source => Narrow(LowerAs<Selector>(g.Permanent, ctx), Relation.DealtDamageBy, source),
                Predicate predicate => Narrow(
                    ctx.TextOf(g.Source)?.Contains("this turn") == true ? Narrow(LowerAs<Selector>(g.Permanent, ctx), Q(DamageHistory.DealtDamageThisTurn), ctx) : LowerAs<Selector>(g.Permanent, ctx),
                    predicate, ctx, g.Source),
                Term thisWay => Narrow(LowerAs<Selector>(g.Permanent, ctx), Q("DealtDamage" + thisWay.Value, nameof(DamageHistory)), ctx),
                var other => Narrow(LowerAs<Selector>(g.Permanent, ctx), other, ctx, g.Source),
            });
        Rule<G.ColoredKind>((g, ctx) =>
            new QualifiedKind(Lower(g.Kind, ctx) is Term kind ? kind : new Term(ctx.TextOf(g.Kind), null), [Q(g.Color)]));
        Rule<G.DescribedKinds>((g, ctx) =>
        {
            List<IrNode> other = [];
            // "3/3 black": the size and the color together.
            var colored = g.Stats?.GetResolvedValue() as G.ColoredStats;
            var stats = colored is null ? Lower(g.Stats, ctx) : Lower(colored.Stats, ctx);
            List<KeywordInstance> keywords = [];
            if (g.With is not null)
                other.Add(Lower(g.With, ctx));
            var kinds = Terms(g.Kinds.Items, ctx, other);
            if (stats is not (null or Term or StatsMod))
                other.Add(stats);
            var abilities = TokenAbilitiesOf(other, keywords);
            return new TokenSpec(
                g.Creature == true ? ["Creature"] : null,
                OrNull(kinds),
                colored is not null ? [colored.Color.ToString()] : stats is Term color ? [color.Value] : null,
                (stats as StatsMod)?.Power,
                (stats as StatsMod)?.Toughness,
                Keywords: OrNull(keywords),
                Abilities: OrNull(abilities));
        });
        Rule<G.BecomesLandType>((g, ctx) => new Term(g.LandType.ToString(), nameof(G.LandType)));
        Rule<G.CharacteristicOfChoice>((g, ctx) => new Term($"{g.Characteristic}OfYourChoice", nameof(ChosenCharacteristic)));
        Rule<G.ArithmeticAmount>((g, ctx) => new Arithmetic(LowerAs<Quantity>(g.Left, ctx), g.Operator.ToString(), LowerAs<Quantity>(g.Right, ctx)));
        Rule<G.CardsInHandCount>((g, ctx) =>
        {
            Quantity count = QuantityOf(g.Count);
            if (g.Comparison is { } comparison)
                count = new Bound(count, ComparisonOf(comparison.ToString()));
            else if (g.Bound is { } bound)
                count = new Bound(count, ComparisonOf(bound.ToString()));
            return count;
        });
        Rule<G.ComparedHandSize>((g, ctx) => new Compared(g.Comparison.ToString(), LowerAs<Selector>(g.Other, ctx)));
        Rule<G.DevotionTo>((g, ctx) => new Devotion(Terms(g.Colors, ctx)));
        Rule<G.FromZone>((g, ctx) => ZoneOf(g.Zone, ctx));
        Rule<G.PlayerFindsCard>((g, ctx) => new PlayerAction(LowerAs<Selector>(g.Player, ctx), g.Verb.ToString(), LowerAs<Selector>(g.Card, ctx)));
        Rule<G.CardIsFound>((g, ctx) => new PlayerAction(null, "Reveal", LowerAs<Selector>(g.Card, ctx)));
        Rule<G.MoreThanCount>((g, ctx) => new Bound(QuantityOf(g.Count), Comparison.Greater));
        Rule<G.IndefiniteCard>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = g.OrToken ? [Kind("card"), Kind("token")] : [Kind("card")] }));
        Rule<G.ASource>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.Chosen, g.With, g.OtherThan]) with { Kinds = [Kind(g.Noun)] }, Other: ctx.TextOf(g)?.StartsWith("another") == true));
        Rule<G.CountersOfKind>((g, ctx) =>
            new CounterSpec(g.Kind?.GetResolvedValue() switch { G.CounterType type => PatternOf(type), G.PowerToughnessMod mod => ctx.TextOf(mod), _ => null }, null));
        Rule<G.AnyCounters>((g, ctx) => new CounterSpec(null, null));
        Rule<G.CreaturesBlockingOrBlockedBy>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [new InCombatWith(LowerAs<Selector>(g.Combatant, ctx))])));
        Rule<G.EqualToSmallCount>((g, ctx) => LowerAs<Quantity>(g.Count, ctx));
        Rule<G.ExcludedKind>((g, ctx) => new TermSet(TermsOf(g.Kinds, ctx)));
        Rule<G.QualifiedCardName>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card name")] }));
        Rule<G.TargetPlayerWhoOutnumbers>((g, ctx) =>
        {
            // "Who has more life than you do" measures life (no measure); "who controls more creatures than you do" counts those.
            var measure = g.Measure.Life is not null ? null : g.Measure.Controls is { } controls ? LowerAs<Selector>(controls.Permanents, ctx) : LowerAs<Selector>(g.Measure, ctx);
            var said = ctx.TextOf(g.Measure) ?? "";
            var comparison = said.Contains("fewer") || said.Contains("less") ? "Fewer" : "More";
            return new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [Kind(g.Player)], Qualifiers: g.Proviso is null ? null : [Q(g.Proviso)], With: [new Compared(comparison, LowerAs<Selector>(g.Compared, ctx), measure)]));
        });
        Rule<G.WithQuotedAbility>((g, ctx) => new GrantAbility(null, AsAbility(Lower(g.Ability, ctx), ctx, g.Ability)));
        Rule<G.WithKeywordsAndQuotedAbility>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.Keywords, ctx, other);
            return Seq([new Pump(null, Keywords: OrNull(keywords)), .. EffectsOf(other), new GrantAbility(null, AsAbility(Lower(g.Ability, ctx), ctx, g.Ability))]);
        });
        Rule<G.WithQuotedAbilityAndEquip>((g, ctx) =>
            Seq(new GrantAbility(null, AsAbility(Lower(g.Ability, ctx), ctx, g.Ability)), new GrantAbility(null, new KeywordLine([new KeywordInstance("Equip", Cost: new PayMana(g.Cost.Items.Select(SymbolText).ToList()))]))));
        Rule<G.PlayersCounters>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("counter")], Qualifiers: [Q(PatternOf(g.Kind), "CounterKind")], Controller: new Controlled(LowerAs<Selector>(g.Player, ctx), "Has"))));
        Rule<G.CountersOn>((g, ctx) =>
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("counter")], Qualifiers: g.CounterType is { } type ? [Q(PatternOf(type), "CounterKind")] : null, With: [new Related(Relation.On, LowerAs<Selector>(g.Object, ctx))])));
        Rule<G.BasePowerToughness>((g, ctx) => new Term(ctx.TextOf(g), nameof(G.BasePowerToughness)));
        Rule<G.EnchantedPermanentsController>((g, ctx) =>
            new PlayerSelector(PlayerKind.ControllerOf, new ObjectSelector(Quantifier.Attached, FilterOf(ctx, kinds: g.Kind) with { Qualifiers = [Q("Enchanted", nameof(G.AttachedBy))] })));
        Rule<G.NthSpellThisTurn>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("spell")] };
            var nth = new ObjectSelector(Quantifier.Any, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(g.Ordinal), Q(g.Period)] });
            // "Your first spell with {x} in its mana cost each turn": the spells counted are those the narrowing fits too.
            return g.Narrowed is null ? nth : Narrow(nth, Lower(g.Narrowed, ctx), ctx, g.Narrowed);
        });
        Rule<G.CopiedSpell>((copied, ctx) =>
            copied == G.CopiedSpell.ThisSpell ? new Self() : new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(copied)])));

        // Quick wins from the report after round four.
        Rule<G.PermanentFromZone>((g, ctx) =>
            LowerAs<Selector>(g.Card, ctx) is ObjectSelector objects
                ? objects with { Filter = (objects.Filter ?? new ObjectFilter()) with { Zone = ZoneOf(g.Zone, ctx) } }
                : new ObjectSelector(Quantifier.Any, new ObjectFilter(Zone: ZoneOf(g.Zone, ctx), With: [new Related(Relation.Is, LowerAs<Selector>(g.Card, ctx))]), Count: new Fixed(1)));
        Rule<G.CountOfThem>((g, ctx) =>
            new ObjectSelector(Quantifier.Count, new ObjectFilter(With: [new Related(Relation.Among, new Reference(null, "them"))]), Count: QuantityOf(g.Quantity), UpTo: ctx.TextOf(g)?.StartsWith("up to") == true));
        Rule<G.EnergySymbols>((g, ctx) => new Fixed((ctx.TextOf(g) ?? "").Split("{e}").Length - 1));
        Rule<G.NamedThis>((g, ctx) => Q(Distinction.NamedThis, g.Not));
        Rule<G.AnyCard>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.With]) with { Kinds = [Kind("card")] }, Other: ctx.TextOf(g)?.StartsWith("another") == true));
        Rule<G.CastSpellsUse>((g, ctx) => g.Symbol is { } symbol ? CastUse(g, ctx) is { What: ObjectSelector } use ? use with { What = Narrow((Selector)use.What, Lower(symbol, ctx), ctx, symbol) } : Opaque(typeof(Playable), ctx.TextOf(g), nameof(G.CastSpellsUse)) : CastUse(g, ctx));
        Playable CastUse(G.CastSpellsUse g, LoweringContext ctx) => new("Cast", g.Narrowed is null ? LowerAs<Selector>(g.Spells, ctx)
            // "An assassin spell or a spell that has freerunning": said of the last of them.
            : LowerAs<Selector>(g.Spells, ctx) is Union { Members: { Count: > 1 } members } either ? either with { Members = [.. members.SkipLast(1), Narrow(members[^1], Lower(g.Narrowed, ctx), ctx, g.Narrowed)] }
            : Narrow(LowerAs<Selector>(g.Spells, ctx), Lower(g.Narrowed, ctx), ctx, g.Narrowed));
        Rule<G.HaveDo>((g, ctx) =>
        {
            var previous = ctx.Subject;
            ctx.Subject = LowerAs<Selector>(g.Doer, ctx);
            try
            {
                // "Whenever another villain you control enters, you may have it connive" (Baron Strucker): the one that entered does.
                return BySubject(ctx.Subject, LowerAs<Effect>(g.Action, ctx));
            }
            finally
            {
                ctx.Subject = previous;
            }
        });
        Rule<G.EndOfCombatEffect>((g, ctx) => WithSubject(ctx, g.Subject, () => new Delayed(new PhaseEvent(new PhaseRef("EndOfCombatStep", "End")), LowerAs<Effect>(g.Effect, ctx))));
        Rule<G.CantBeCountered>((g, ctx) => new CantBeTargeted(LowerAs<Selector>(g.Spell, ctx), [ctx.TextOf(g)?.Contains("copied") == true ? "Copied" : "Countered"]));
        Rule<G.ThatToken>((g, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("token")])));
        Rule<G.PerfectSubject>((subject, ctx) => new PlayerSelector(subject == G.PerfectSubject.You ? PlayerKind.You : PlayerKind.ThatPlayer));
        Rule<G.TurnOwner>((owner, ctx) =>
            owner.ToString() switch
            {
                var name when name.StartsWith("Your") => new PlayerSelector(PlayerKind.You),
                var name when name.StartsWith("Opponent") => new PlayerSelector(PlayerKind.AnyOpponent),
                var name when name.StartsWith("Other") => new PlayerSelector(PlayerKind.EachOtherPlayer),
                var name when name.StartsWith("Each") => new PlayerSelector(PlayerKind.EachPlayer),
                _ => new PlayerSelector(PlayerKind.ThatPlayer),
            });
    }
}

namespace MTGRulesIR.Lowering;

/// <summary>The second round of rules, taken from the top of the opaque report after the first: sentence glue, entering the battlefield, searches, prevention, reveals, animation, and the selectors and conditions they use.</summary>
public sealed partial class Lowerer
{
    /// <summary>A predicate in the third person, which goes on about the subject before it: "draws two cards", "puts the rest on the bottom".</summary>
    static readonly System.Text.RegularExpressions.Regex _goesOn = new(
        @"^\s*(draws|discards|loses|gains|sacrifices|shuffles|puts|exiles|reveals|creates|mills|returns|untaps|taps|scries|gets|chooses|searches|looks)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>"For a basic land card or a desert card": cards wanted as alternatives, one of them found, not one of each.</summary>
    // "a snow permanent card, a legendary card, or a saga card" (Search for Glory), "a card named halvar, god of battle or an equipment card" (Forging the Tyrite Sword):
    // comma-separated "or" lists lower as one union, but "and/or" stays separate wanted cards.
    static readonly System.Text.RegularExpressions.Regex _wantedOr = new(@"\bcards?\b.*?(?<!and/)\bor (an? |one |up to )", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// What a search is for: each wanted card in turn, or where the wording joins them with "or" ("search your library for a basic
    /// land card or a desert card", Spinewoods Armadillo), one union of alternatives, each up to its count.
    /// </summary>
    /// <summary>A library search as <paramref name="g"/> reads, the count of what's wanted given after it where it is ("for a number of basic land cards equal to the other result").</summary>
    SearchLibrary SearchOf(G.SearchLibrary g, LoweringContext ctx) =>
        new SearchLibrary(
            g.Searcher is null ? Actor(ctx) : LowerAs<Selector>(g.Searcher.Player, ctx),
            g.Zones.ToString(),
            g.WantedCount is { } wantedCount && Wanted(g.Wanted, ctx) is [ObjectSelector counted]
                ? [counted with { Count = LowerAs<Quantity>(wantedCount, ctx) }]
                : Wanted(g.Wanted, ctx),
            g.Revealed,
            g.Placement is null ? null : LowerAs<Effect>(g.Placement, ctx),
            g.Ending is null ? null : LowerAs<Effect>(g.Ending, ctx),
            g.Searcher?.May == true);

    List<Selector> Wanted(object wanted, LoweringContext ctx)
    {
        // "An aura card and/or an equipment card": either, or one of each.
        if (wanted is OneOfBase { } either && either.GetResolvedValue() is G.EitherWanted both)
            return [((ObjectSelector)LowerAs<Selector>(both.First, ctx)) with { UpTo = true }, ((ObjectSelector)LowerAs<Selector>(both.Second, ctx)) with { UpTo = true }];
        var each = LowerAllAs<Selector>(wanted, ctx);
        if (each.Count < 2 || !each.All(x => x is ObjectSelector) || !_wantedOr.IsMatch(ctx.TextOf(wanted) ?? ""))
            return each;
        return [new Union(each.Cast<ObjectSelector>().Select(x => (Selector)(x with { UpTo = true })).ToList(), Connective.Or)];
    }

    static readonly System.Text.RegularExpressions.Regex _thatMany = new(@"\bthat (many|much)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>"A, then B": the first effect followed by the next, with the one who did the first going on where the verb says so.</summary>
    Effect Then(Effect first, object leading, G.ThenSequence g, LoweringContext ctx)
    {
        // "The owner of target nonland permanent shuffles it into their library, then draws two cards": the one who
        // did the first goes on, which the verb's form says ("then draw two cards" would be you).
        // "Each player loses 1 life, then discards a card, then sacrifices a land": the one who did the first still.
        while (leading is G.ThenSequence earlier)
            leading = earlier.First?.Item;
        // "Return all non-aura enchantment cards from your graveyard to the battlefield, then do the same for aura cards."
        if (g.Next.Item is G.DoTheSameFor again)
            return (first is Sequence { Steps: { } done } ? done[^1] : first) is ChangeZone { Objects: ObjectSelector { Filter: { } moved } cards } move
                ? Seq(first, move with { Objects = cards with { Filter = moved with { Qualifiers = [.. FilterOf(ctx, qualifiers: again.Cards).Qualifiers, .. moved.Qualifiers?.Where(x => x.Quality.EndsWith("ThisWay")) ?? []] } } })
                : Seq(first, new OpaqueEffect(ctx.TextOf(g.Next), nameof(G.DoTheSameFor)));
        if (leading is G.SubjectDoes clause && ReferenceEquals(ctx.LastClause.Clause, clause) && ctx.LastClause.Subject is PlayerSelector { Kind: not PlayerKind.You } doer
            && _goesOn.IsMatch(ctx.TextOf(g.Next) ?? ""))
        {
            var previous = ctx.Subject;
            // "Each player discards any number of cards, then draws that many cards": each for themselves, one after
            // another, or "that many" would be what all of them discarded.
            if (doer.Kind is PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.EachOtherPlayer && _thatMany.IsMatch(ctx.TextOf(g.Next) ?? ""))
            {
                var each = new PlayerSelector(PlayerKind.ThatPlayer);
                ctx.Subject = each;
                try
                {
                    var theirs = (Effect)SelfReferenceRepair.Rewrite(first, node => node is PlayerSelector { Of: null } same && same.Kind == doer.Kind ? each : node);
                    return new PlayerDoes(doer, Seq(theirs, LowerAs<Effect>(g.Next, ctx)));
                }
                finally { ctx.Subject = previous; }
            }
            ctx.Subject = doer;
            try { return Seq(first, ByPlayer(doer, LowerAs<Effect>(g.Next, ctx))); }
            finally { ctx.Subject = previous; }
        }
        // "That player puts the cards in their hand on the bottom of their library, then draws that many cards."
        if (leading is G.SubjectDoes spoken && ReferenceEquals(ctx.LastClause.Clause, spoken) && ctx.LastClause.Subject is Reference { Text: "that player" or "the player" or "that opponent" } named
            && _goesOn.IsMatch(ctx.TextOf(g.Next) ?? ""))
        {
            var previous = ctx.Subject;
            Selector doing = named.Text == "the player" ? new PlayerSelector(PlayerKind.ThatPlayer) : named;
            ctx.Subject = doing;
            try { return Seq(first, ByPlayer(doing, LowerAs<Effect>(g.Next, ctx))); }
            finally { ctx.Subject = previous; }
        }
        return Seq(first, LowerAs<Effect>(g.Next, ctx));
    }

    void RegisterRoundTwo()
    {
        // Sentence glue.
        // "If the {2}{u} cost was paid, you draw three cards, then an opponent creates two treasure tokens": what
        // follows "then" is under the condition the sentence begins with.
        Rule<G.ThenSequence>((g, ctx) =>
        {
            var first = LowerAs<Effect>(g.First, ctx);
            return g.First?.Item is G.ConditionalEffect led && first is Conditional { Else: null, Then: not (null or Instead) } under
                ? under with { Then = Then(under.Then, led.Effect?.Item, g, ctx) }
                : Then(first, g.First?.Item, g, ctx);
        });
        Rule<G.PredicatePair>((g, ctx) => Seq(LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.ImperativePair>((g, ctx) => Lower(g.Actions, ctx));
        Rule<G.BothSubjectsDo>((g, ctx) => Joined(ctx.TextOf(g.First), LowerAs<Effect>(g.First, ctx), LowerAs<Effect>(g.Second, ctx)));
        Rule<G.AndThen>((g, ctx) => LowerAs<Effect>(g.Effect, ctx));
        // "To solve — you control three or more artifacts": what follows is a condition, not an ability.
        Rule<G.FlavorWordAbility>((g, ctx) => ctx.TextOf(g)?.Split('—')[0].Trim() is "to solve"
            ? LowerAs<Condition>(g.Ability, ctx) is { } solves and not IOpaque ? ToSolve(solves) : new FlavorAbility("to solve", new OpaqueAbility(ctx.TextOf(g.Ability), "ToSolve"))
            // "∞ — …" isn't a name: what a harnessed permanent does.
            : ctx.TextOf(g)?.StartsWith('∞') == true ? WhileHarnessed(AsAbility(Lower(g.Ability, ctx), ctx, g.Ability), ctx.TextOf(g))
            : new FlavorAbility(ctx.TextOf(g)?.Split('—')[0].Trim(), AsAbility(Lower(g.Ability, ctx), ctx, g.Ability)));
        // "The result": what the die just rolled came up.
        Rule<G.RollResult>((g, ctx) => new Special(g.Other == true ? "OtherDieRoll" : "LastDieRoll"));
        Rule<G.WhereXIs>((g, ctx) =>
        {
            if (g.Definition.Item is not G.AmountsOfXAndY both)
                return new LetVariable(LowerAs<Effect>(g.Effect, ctx), "X", LowerAs<Quantity>(g.Definition, ctx));
            // "Gets +x/+y, where x is … and y is …": each said where it stands, as only an x is a variable of an effect.
            var effect = LowerAs<Effect>(g.Effect, ctx);
            var (x, y) = (LowerAs<Quantity>(both.X, ctx), LowerAs<Quantity>(both.Y, ctx));
            // "Where x is the exiled creature card's power and y is its toughness": the card's.
            if (x is CharacteristicOf first && y is CharacteristicOf second && ctx.TextOf(both.Y)?.TrimStart().StartsWith("its ", StringComparison.OrdinalIgnoreCase) == true)
                y = second with { Of = first.Of };
            return SelfReferenceRepair.Rewrite(effect, node => node is Variable { Name: "X" } ? x : node is Variable { Name: "Y" } ? y : node);
        });
        Rule<G.DurationFirstEffect>((g, ctx) => WithSubject(ctx, g.Subject, () => Lasting(LowerAs<Effect>(g.Predicate, ctx), DurationOf(Lower(g.Duration, ctx)))));
        Rule<G.EffectIfCondition>((g, ctx) => WithSubject(ctx, g.Subject, () =>
        {
            var condition = LowerAs<Condition>(g.Condition, ctx);
            // "Destroy it at the beginning of the next end step if it didn't attack this turn": asked then, not as this resolves.
            return LowerAs<Effect>(g.Effect, ctx) switch
            {
                Delayed { When: PhaseEvent } later => later with { Effect = new Conditional(condition, later.Effect) },
                var effect => new Conditional(condition, effect),
            };
        }));
        Rule<G.UnlessPaid>((g, ctx) => new UnlessPaid(LowerAs<Effect>(g.Effect, ctx), PaymentOf(Lower(g.Payment, ctx), ctx, g.Payment)));
        Rule<G.OptionalPayment>((g, ctx) =>
        {
            if (Lower(g.Payment, ctx) is not PayCost pay)
                return Lower(g.Payment, ctx);
            // Who is offered the payment: "you may pay {1}", "that player may pay {4}", "any player may pay 5 life". Left
            // unsaid, a reader takes it for the player the ability is about, which "you" is not.
            var payer = pay.Player ?? g.Payment.PayOptionType.GetResolvedValue() switch
            {
                G.PayOptionType.YouMay => new PlayerSelector(PlayerKind.You),
                G.MayPayPlayer may => may.Payer.GetResolvedValue() switch
                {
                    G.WhichPlayer which => Player(which),
                    G.TheyPlayer => new PlayerSelector(PlayerKind.ThatPlayer),
                    var other => Lower(other, ctx) as Selector,
                },
                _ => null,
            };
            return new Optional(payer is null ? pay : pay with { Player = payer }, payer);
        });
        Rule<G.OptionalPayCost>((g, ctx) =>
        {
            var plus = g.Plus is null ? null : Lower(g.Plus, ctx);
            return new PayCost(
                g.Cost.GetResolvedValue() is G.EnergyAmount energy ? EnergyCostOf(energy, ctx) : CostOf(Lower(g.Cost, ctx), g.Cost, ctx),
                Lower(g.PayOptionType, ctx) as Selector,
                g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx),
                plus is PayCost ? null : plus,
                More: plus as PayCost);
        });
        Rule<G.ReflexiveTrigger>((g, ctx) => new WhenDone(Player(g.Player), LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.AsThisEnters>((g, ctx) => LowerAs<Event>(g.Moment, ctx) is var moment && moment is ObjectEvent { Events: [nameof(ObjectEventKind.BecomesAttached)] }
            // "As this equipment becomes attached to a creature, choose a color": done when it does.
            ? new TriggeredAbility(moment, LowerAs<Effect>(g.Effect, ctx))
            : new AsEventHappens(moment, LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.CastingThisSpell>((g, ctx) => new ObjectEvent(new Self(), ["Cast"]));
        Rule<G.PermanentAsEvent>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), [g.Event.ToString()],
            Other: g.Event == G.AsPermanentEvent.BecomesAttached ? new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)])) : null));
        Rule<G.EntersOrTransformsInto>((g, ctx) => new Term(nameof(ObjectEventKind.EntersOrTransforms), nameof(ObjectEventKind)));
        Rule<G.PlayerEvent>((g, ctx) =>
            new PlayerEvent(
                Lower(g.Player, ctx) is Selector player ? player : new PlayerSelector(g.Player.GetResolvedValue()?.ToString()?.Contains("Opponent") == true ? PlayerKind.AnyOpponent : PlayerKind.AnyPlayer),
                g.Event.ToString(),
                g.Timing?.ToString()));
        Rule<G.AdditionalCastingCost>((g, ctx) => new AdditionalCost(LowerAs<Selector>(g.Spells, ctx), CostOf(Lower(g.Cost, ctx), g.Cost, ctx)));
        Rule<G.TurnFaceUp>((g, ctx) => null);

        // Entering the battlefield.
        Rule<G.EntersTheBattlefield>((g, ctx) =>
        {
            List<string> states = [];
            if (g.Way != G.EnteringWay.Enters)
                states.Add(g.Way.ToString());
            if (g.State is { } state)
                states.Add(state.ToString());
            if (g.Prepared)
                states.Add("Prepared");

            var with = EffectsOf([.. LowerAll(g.With, ctx), .. LowerAll(g.AlsoWith, ctx)]);

            // "Enters tapped unless you revealed a soldier card this way or you control a soldier": "if you didn't, and you control no soldier, it enters tapped".
            if (g.Condition?.GetResolvedValue() is G.UnlessRevealedOrControl)
                return new Conditional(LowerAs<Condition>(g.Condition, ctx), new EntersBattlefield(ctx.Subject ?? new Self(), OrNull(states), OrNull(with)));

            return new EntersBattlefield(ctx.Subject ?? new Self(), OrNull(states), OrNull(with), g.Condition is null ? null : LowerAs<Condition>(g.Condition, ctx), g.Duration is null ? null : new ThisTurn(g.Duration.Period.ToString()));
        });
        Rule<G.AndEntersWith>((g, ctx) => Lower(g.With, ctx));
        Rule<G.EntersWithAbility>((g, ctx) =>
        {
            List<IrNode> other = [];
            var keywords = KeywordsOf(g.Ability, ctx, other);
            return other.Count == 0 ? new Pump(null, Keywords: keywords)
                : other.Count == 1 && keywords.Count == 0 ? new GrantAbility(null, AsAbility(other[0], ctx, g.Ability))
                : Seq([new Pump(null, Keywords: OrNull(keywords)), .. EffectsOf(other)]);
        });
        Rule<G.RiotChoice>((g, ctx) =>
            new ChoiceOf([
                Lower(g.Counter, ctx) is CounterSpec spec ? new PutCounters(null, spec) : (Effect)Opaque(typeof(Effect), ctx.TextOf(g.Counter), nameof(G.Counters)),
                new Pump(null, Keywords: [new KeywordInstance(g.Keyword.ToString())])]));

        // Moving cards.
        Rule<G.ReturnToBattlefield>((g, ctx) =>
        {
            // "Return this card and up to one other target creature card from your graveyard": it's in the graveyard as well.
            var returned = LowerAs<Selector>(g.Returned, ctx) is Union { Members: [Self self, ObjectSelector { Filter.Zone: { Zone: "Graveyard" } there } other] } both
                ? both with { Members = [new ObjectSelector(Quantifier.Any, new ObjectFilter(With: [new Related(Relation.Is, self)], Zone: there), Count: new Fixed(1)), other] }
                : LowerAs<Selector>(g.Returned, ctx);
            var move = ToBattlefield(returned, g.Destination, ctx);
            return g.AndThen is null ? move : Seq(move, LowerAs<Effect>(g.AndThen, ctx));
        });
        Rule<G.SearchLibrary>((g, ctx) => SearchOf(g, ctx));
        Rule<G.WantedCards>((g, ctx) =>
            new ObjectSelector(
                Quantifier.Count,
                FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, narrowing: [g.OrKind, g.Named, g.Limit]) with { Zone = new ZoneRef("Library") },
                // ("For a number of basic land cards equal to the other result": the count is SearchLibrary's.)
                Count: g.Quantity.GetResolvedValue() is G.Quantity quantity ? QuantityOf(quantity)
                    : (Quantity)Opaque(typeof(Quantity), ctx.TextOf(g), nameof(G.WantedCards)),
                UpTo: ctx.TextOf(g)?.StartsWith("up to") == true));
        Rule<G.PutFoundCards>((g, ctx) =>
        {
            var found = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(Provenance.Found)]));
            return g.Destination.GetResolvedValue() is G.ToTheBattlefieldUnderControl battlefield
                ? ToBattlefield(found, battlefield, ctx)
                : g.Destination.GetResolvedValue() is G.FoundCardsZone.HandOrGraveyard
                    ? new ChoiceOf([new ChangeZone(found, new ZoneRef("Hand")), new ChangeZone(found, new ZoneRef("Graveyard"))])
                : new ChangeZone(found, new ZoneRef(g.Destination.GetResolvedValue()?.ToString() ?? "?"));
        });
        Rule<G.ThenShuffle>((g, ctx) => new Shuffle());
        Rule<G.PutRestOnBottom>((g, ctx) =>
            new ChangeZone(new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(g.Rest)])), ZoneOf(g.Destination, ctx) ?? new ZoneRef("?")));
        Rule<G.LibraryPlacement>((g, ctx) =>
            new ZoneRef("Library", g.Library is null ? null : LowerAs<Selector>(g.Library.Owner, ctx), g.End.ToString(), g.Order?.ToString()));
        Rule<G.ExileTopOfLibrary>((g, ctx) => new Exile(LowerAs<Selector>(g.What, ctx), Manner: g.FaceDown ? "FaceDown" : null));
        Rule<G.TopCardsOfLibrary>((g, ctx) => TopOfLibrary(QuantityOf(g.Quantity), LowerAs<Selector>(g.Owner, ctx)));
        Rule<G.TopCardOfLibrary>((g, ctx) => TopOfLibrary(new Fixed(1), LowerAs<Selector>(g.Owner, ctx)));
        Rule<G.CardsFromTopOfLibrary>((g, ctx) => TopOfLibrary(g.EqualTo is null ? LowerAs<Quantity>(g.Count, ctx) : LowerAs<Quantity>(g.EqualTo, ctx), LowerAs<Selector>(g.Whose, ctx)));
        Rule<G.TopCardOfGraveyard>((g, ctx) =>
            new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: g.CardType is { } type ? [Kind(type)] : [Kind("card")], Qualifiers: [Q(Position.Top)], Zone: new ZoneRef("Graveyard", PlayerOf(g.Whose))), Count: new Fixed(1)));
        Rule<G.Attach>((g, ctx) => new Attach(LowerAs<Selector>(g.Attachment, ctx), LowerAs<Selector>(g.AttachedTo, ctx)));
        Rule<G.Transform>((g, ctx) => new Transform(LowerAs<Selector>(g.Permanent, ctx) is ObjectSelector { Quantifier: Quantifier.Count, Count: Special { Kind: "All" } } all
            ? all with { Quantifier = Quantifier.All, Count = null } : LowerAs<Selector>(g.Permanent, ctx)));

        // Looking, revealing, choosing.
        Rule<G.Reveal>((g, ctx) => new Reveal(g.Who is null ? Actor(ctx) : LowerAs<Selector>(g.Who, ctx), LowerAs<Selector>(g.What, ctx)));
        Rule<G.LookAt>((g, ctx) => new LookAt(Actor(ctx), LowerAs<Selector>(g.What, ctx)));
        Rule<G.ChooseCardFrom>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [IsNoBasicLand(g.With) ? null : g.With, g.TrailingWith]) with { Kinds = [Kind("card")] };
            if (IsNoBasicLand(g.With))
                filter = filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(G.Supertype.Basic, true)] };
            // "Chooses a card from it": the zone an earlier phrase named ("reveals their hand").
            if (g.Source.GetResolvedValue() is It it && ZoneOfReference(it, ctx) is { } zone)
                return new ChooseCards(Actor(ctx), QuantityOf(g.Count), filter, new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: zone)), ctx.TextOf(g)?.Contains("up to") == true);
            return new ChooseCards(Actor(ctx), QuantityOf(g.Count), filter, LowerAs<Selector>(g.Source, ctx), ctx.TextOf(g)?.Contains("up to") == true);
        });
        Rule<G.AmongThem>((g, ctx) => LowerAs<Selector>(g.Cards, ctx));
        Rule<G.PlayersZones>((g, ctx) =>
        {
            // The zones lower to zone references ("graveyard", "graveyard or hand" as "Graveyard/Hand").
            var zones = LowerAll(g.Zones, ctx).Select(x => x switch { ZoneRef zone => zone.Zone, Term term => term.Value, _ => null }).Where(x => x is not null).ToList();
            return new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(zones.Count > 0 ? string.Join("/", zones) : OpenSlots.Placeholder, LowerAs<Selector>(g.Whose, ctx))));
        });
        Rule<G.OfPlayersChoice>((g, ctx) => new ChosenBy(LowerAs<Selector>(g.Chooser, ctx)));
        Rule<G.ChooseNewTargets>((g, ctx) => new ChangeTargets(LowerAs<Selector>(g.Spell, ctx)));
        Rule<G.RetargetedObject>((retargeted, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(retargeted)])));
        Rule<G.DiscardThatCard>((g, ctx) =>
            g.Verb == G.CardVerb.Draw
                ? new Draw(Actor(ctx), new Special("Those"))
                : new Discard(Actor(ctx), null, new ObjectFilter(With: [new Related(Relation.Is, LowerAs<Selector>(g.Card, ctx))])));
        Rule<G.Mill>((g, ctx) => new Mill(Actor(ctx), Multiply(QuantityOf(g.Quantity), g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx))));
        Rule<G.CounterSpell>((g, ctx) => new CounterSpell(LowerAs<Selector>(g.Countered, ctx)));
        Rule<G.Regenerate>((g, ctx) => new Regenerate(LowerAs<Selector>(g.Regenerated, ctx)));
        Rule<G.PreventDamage>((g, ctx) =>
        {
            var protectedValue = g.Protected?.GetResolvedValue();
            return new PreventDamage(
                g.Amount.All ? new Special("All") : LowerAs<Quantity>(g.Amount.Next, ctx),
                g.Kind?.ToString(),
                protectedValue switch
                {
                    G.ProtectedRecipient recipient => LowerAs<Selector>(recipient.Who, ctx),
                    G.DealtToAndBy both => LowerAs<Selector>(both.Who, ctx),
                    _ => null,
                },
                g.Source is null ? null : LowerAs<Selector>(g.Source.Sources, ctx),
                g.ThisTurn || g.ThisTurnFirst || g.ThisTurnLeading ? new ThisTurn() : g.Until is null ? null : DurationOf(Lower(g.Until, ctx)),
                protectedValue is G.DealtToAndBy);
        });

        // Statics and continuous changes.
        Rule<G.GrantsQuotedAbility>((g, ctx) => GrantedWith(ctx.Subject ?? new Self(), InQuotes(g.Ability, ctx), g.Alongside, ctx));
        Rule<G.GrantsClosedQuotedAbility>((g, ctx) => GrantedWith(ctx.Subject ?? new Self(), InQuotes(g.Ability, ctx), g.Alongside, ctx));
        Rule<G.CostModification>((g, ctx) =>
        {
            // "Activated abilities cost {2} more to activate unless they're mana abilities": the abilities that aren't.
            var notMana = g.Condition?.GetResolvedValue() is G.ManaAbilityExemption;
            var spells = LowerAs<Selector>(g.Spells, ctx);
            if (notMana && spells is ObjectSelector { Filter: { } abilities } named)
                spells = named with { Filter = abilities with { Qualifiers = [.. abilities.Qualifiers ?? [], new Qualifier("Mana", Negated: true, Vocabulary: "AbilityCategory")] } };
            var change = new CostModification(
                spells,
                new PayMana(g.Amount.Items.Select(SymbolText).ToList()),
                g.Change.ToString(),
                // "Equip costs you pay cost {1} less": the cost to activate; "flashback costs", "morph costs", "buyback costs": what's paid for the keyword.
                g.Action?.ToString() ?? (spells is ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Ability) }], Qualifiers: [{ Vocabulary: "Keyword" } keyword] } }
                    ? keyword.Quality == "Equip" ? "Activate" : "Pay"
                    : null),
                g.PerEach is null ? null : LowerAs<Quantity>(g.PerEach, ctx),
                g.Condition is null || notMana && spells is ObjectSelector ? null : LowerAs<Condition>(g.Condition, ctx));
            // "… cost {2} more to cast until your next turn".
            return g.Until is null ? change : new Lasting(change, LowerAs<Duration>(g.Until, ctx));
        });
        Rule<G.AttachedsAbilities>((g, ctx) => AbilitiesOf(LowerAs<Selector>(g.Holder, ctx), activated: true));
        Rule<G.SpellsCast>((g, ctx) =>
            new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.With, g.Caster, g.NotOwned is null ? null : (object)new OwnedByController(Negated: true), g.WithAfterCaster, g.Chosen, g.From, g.Targeting, g.Sharing]) with { Kinds = [Kind("spell")] }));
        Rule<G.BecomesCreature>((g, ctx) =>
        {
            var stats = Lower(g.Stats, ctx) as StatsMod;
            List<IrNode> other = [];
            List<string> types = [];
            IrNode baseNode = null;

            switch (g.Types.GetResolvedValue())
            {
                case G.AnimatedTypes animated:
                    types = Terms(animated.Types.Items, ctx, other);
                    baseNode = Lower(animated.Base, ctx);
                    break;
                case G.WithBaseStats withBase:
                    baseNode = Lower(withBase.Stats, ctx);
                    break;
            }

            var baseStats = BaseStatsOf(baseNode);
            if (baseNode is not null && baseStats is null || other.Count > 0)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.BecomesCreature));

            var keywords = OrNull(AbilitiesWith(g.With?.GetResolvedValue(), ctx, other));
            if (other.Count > 0)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.BecomesCreature));

            return NoLongerToo(new Animate(
                ctx.Subject ?? new Self(),
                stats?.Power,
                stats?.Toughness,
                OrNull(Terms(g.Colors, ctx, other)),
                g.Subtypes is null ? null : OrNull(Terms(g.Subtypes.Items, ctx, other)),
                OrNull(types),
                baseStats,
                keywords,
                g.AllCreatureTypes,
                (g.Still?.GetResolvedValue() as G.StillOfType)?.Kept.ToString(),
                g.InAddition,
                DurationOf(Lower(g.Duration, ctx))), g.Still?.GetResolvedValue(), ctx);
        });
        Rule<G.StillALand>((g, ctx) => new StillOfKind(Terms(g.Kind, ctx)));
        Rule<G.DoesntUntap>((g, ctx) =>
            new DoesntUntap(ctx.Subject ?? new Self(), PhaseRefOf(g.Step, ctx) ?? new PhaseRef(ctx.TextOf(g.Step)), g.Condition is null ? null : LowerAs<Condition>(g.Condition, ctx)));
        Rule<G.NextPlayersPhase>((g, ctx) => new PhaseRef(g.Phase.ToString(), Whose: PlayerOf(g.Whose), Next: true));
        Rule<G.OtherPermanents>((g, ctx) => Group(g.Permanents, Quantifier.All, ctx, other: true));
        Rule<G.KeywordWithAmountAndCost>((g, ctx) => new KeywordInstance(g.Keyword.ToString(), QuantityOf(g.Amount), new PayMana(g.Cost.Items.Select(SymbolText).ToList())));

        // Durations and phases.
        // "during combat on your turn", "during the declare blockers step on an opponent's turn": the turn named after the step is whose it is.
        Rule<G.DuringPhase>((g, ctx) => new DuringPhase((PhaseRefOf(g.Step, ctx) ?? new PhaseRef(ctx.TextOf(g.Step))) is var phase && g.OnYourTurn is { } turn
            ? phase with { Whose = new PlayerSelector(turn == G.PhaseTurn.OnYourTurn ? PlayerKind.You : PlayerKind.AnyOpponent) }
            : phase));
        Rule<G.DuringTurn>((g, ctx) => new DuringPhase(new PhaseRef("Turn", Whose: Lower(g.Turn, ctx) as Selector ?? new OpaqueSelector(ctx.TextOf(g.Turn), nameof(G.TurnOwner)))));
        Rule<G.UntilEndOfPlayersTurn>((g, ctx) => new UntilPhase((PhaseRefOf(g.Turn, ctx) ?? new PhaseRef("Turn")) with { Part = "End" }));

        // Conditions.
        Rule<G.PlayerControls>((g, ctx) => Alike(new Controls(LowerAs<Selector>(g.Controller, ctx), LowerAs<Selector>(g.Permanent, ctx))));
        Rule<G.PermanentsThreshold>((g, ctx) =>
            Group(g.Permanents, Quantifier.Count, ctx, other: g.Other, count: new Bound(QuantityOf(g.Count), g.Bound == G.CountBound.AtLeast ? Comparison.GreaterOrEqual : Comparison.LessOrEqual)));
        Rule<G.AtLeastPermanents>((g, ctx) =>
            Group(g.Kinds, Quantifier.Count, ctx, other: ctx.TextOf(g)?.Contains(" other ") == true, count: new Bound(QuantityOf(g.Count), Comparison.GreaterOrEqual)));
        Rule<G.NoPermanents>((g, ctx) =>
            LowerAs<Selector>(g.Permanents, ctx) is ObjectSelector selector ? selector with { Quantifier = Quantifier.Count, Count = new Fixed(0) } : (Selector)Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.NoPermanents)));
        Rule<G.PermanentIs>((g, ctx) =>
            AspectsOf(LowerAll(g.Aspect, ctx)) is { } aspects
                ? new ObjectIs(LowerAs<Selector>(g.Subject, ctx), aspects, g.Assertion is G.Assertion.Isnt or G.Assertion.Wasnt, g.Assertion is G.Assertion.Was or G.Assertion.Wasnt ? "Was" : "Is")
                : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.PermanentIs)));
        Rule<G.ItsAspect>((g, ctx) =>
            AspectsOf(LowerAll(g.Aspect, ctx)) is { } aspects
                ? new ObjectIs(LowerAs<Selector>(g.Subject, ctx), aspects, g.Negated, "Is")
                : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.ItsAspect)));
        Rule<G.CardAspect>((g, ctx) =>
            g.CardType is { } cardType ? new Term(cardType.ToString(), nameof(G.CardType))
            : g.Supertype is { } supertype ? new Term(supertype.ToString(), nameof(G.Supertype))
            : g.ManaColor is { } color ? new Term(color.ToString(), nameof(G.ManaColor))
            : g.Colorfulness is { } colorfulness ? new Term(colorfulness.ToString(), nameof(G.Colorfulness))
            : g.TapState is { } tapState ? new Term(tapState.ToString(), nameof(G.TapState))
            : g.CombatState is { } combatState ? new Term(combatState.ToString(), nameof(G.CombatState))
            : g.Status is { } status ? new Term(status.ToString(), nameof(G.PermanentDesignation))
            : g.CreatureType is { } creatureType ? new Term(creatureType.ToString(), nameof(G.CreatureType))
            : g.LandType is { } landType ? new Term(landType.ToString(), nameof(G.LandType))
            : g.Nonbasic ? new Term(nameof(CardAspectWord.Nonbasic), nameof(CardAspectWord))
            : g.Token ? new Term(nameof(CardAspectWord.Token), nameof(CardAspectWord))
            : new OpaqueNode(ctx.TextOf(g), nameof(G.CardAspect)));
        Rule<G.ObjectIsKind>((g, ctx) =>
        {
            var kind = LowerAs<Selector>(g.Kind, ctx) as ObjectSelector;
            // "If that creature is another Hero" (Wakandan Royal Guard): and not this one.
            if (kind is { Other: true })
                kind = (ObjectSelector)Narrow(kind with { Other = false }, Q(Distinction.Other), ctx);
            var hasQualifiers = kind?.Filter is { } filter && (filter.Qualifiers is not null || filter.With is not null || filter.Controller is not null);
            return new IsKind(LowerAs<Selector>(g.Object, ctx), kind?.Filter?.Kinds ?? [], false, hasQualifiers ? kind.Filter : null);
        });
        Rule<G.ThatObjectIsOrWas>((g, ctx) => LowerAs<Selector>(g.Object, ctx));
        Rule<G.IfGameState>((g, ctx) => LowerAs<Condition>(g.State, ctx));
        Rule<G.IfState>((g, ctx) => LowerAs<Condition>(g.Condition, ctx));
        Rule<G.StateCondition>((g, ctx) => g.Connective == G.ConditionConnective.Unless ? new Not(LowerAs<Condition>(g.State, ctx)) : LowerAs<Condition>(g.State, ctx));
        Rule<G.IfHappenedThisTurn>((g, ctx) => LowerAs<Condition>(g.Event, ctx));
        Rule<G.HappenedThisTurn>((g, ctx) =>
            Lower(g.Event, ctx) is Happened happened
                ? happened with { Span = g.Turn.ToString() }
                : new Happened(EventOf(Lower(g.Event, ctx), ctx, g.Event), g.Turn.ToString()));
        Rule<G.WhileCondition>((g, ctx) => LowerAs<Condition>(g.Condition, ctx));
        Rule<G.WasKicked>((g, ctx) =>
            Lower(g.How, ctx) is Term how
                ? new WasCastWith(LowerAs<Selector>(g.Subject, ctx), how.Value, ctx.TextOf(g)?.Contains("wasn't") == true, g.Twice)
                // "This spell was cast using teamwork": the keyword it was cast with.
                : g.How.GetResolvedValue() is G.CastUsingKeyword keyword
                ? new WasCastWith(LowerAs<Selector>(g.Subject, ctx), keyword.Keyword.ToString(), ctx.TextOf(g)?.Contains("wasn't") == true, g.Twice)
                : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.WasKicked)));
        Rule<G.HasCounters>((g, ctx) =>
        {
            var counters = Lower(g.Counters, ctx);
            var text = ctx.TextOf(g) ?? "";
            return new HasCountersCondition(LowerAs<Selector>(g.Subject, ctx), counters as CounterSpec, text.Contains("doesn't have"), text.Contains(" had ") ? "Had" : "Has", counters is CounterSpec ? null : counters);
        });
        Rule<G.CountersThere>((g, ctx) => new HasCountersCondition(LowerAs<Selector>(g.Holder, ctx), Lower(g.Counters, ctx) as CounterSpec));
        Rule<G.CardIsInZone>((g, ctx) => ZoneOf(g.Place, ctx) is { } place ? new IsInZone(LowerAs<Selector>(g.Card, ctx), place) : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.CardIsInZone)));

        // Selectors.
        Rule<G.ShortName>((g, ctx) => new Self());
        Rule<G.ShortNameSubject>((g, ctx) => new Self());
        Rule<G.ShortNameObject>((g, ctx) => new Self());
        Rule<G.PossessedShortName>((g, ctx) => new Self());
        Rule<G.PluralTargetKind>((g, ctx) => Lower(g.Kind, ctx));
        Rule<G.QualifiedTargetKind>((g, ctx) =>
            new QualifiedKind(Lower(g.Kind, ctx) is Term kind ? kind : new Term(ctx.TextOf(g.Kind), null), LowerAll(g.Qualifiers, ctx).OfType<Qualifier>().ToList()));
        Rule<G.PluralKindsAndOr>((g, ctx) => new TermSet([.. TermsOf(g.First.Items, ctx), .. TermsOf(g.Last, ctx)]));
        Rule<G.AndOrQualifiers>((g, ctx) => new QualifierChoice(LowerAll(new object[] { g.First, g.Second }, ctx).OfType<Qualifier>().ToList(), Connective.AndOr));
        Rule<G.EachObject>((g, ctx) =>
            g.Kind.GetResolvedValue() is G.PlayerIdentity identity && g.Qualifiers is null && g.With is null
                ? new PlayerSelector(identity == G.PlayerIdentity.Opponent ? PlayerKind.EachOpponent : PlayerKind.EachPlayer)
                : new ObjectSelector(Quantifier.Each, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, narrowing: [g.With])));
        Rule<G.EachDamagedObject>((g, ctx) =>
            new ObjectSelector(Quantifier.Each, FilterOf(ctx, kinds: g.Kind) with { Qualifiers = [Q("DealtDamage" + (Lower(g.When, ctx) is Term when ? when.Value : ctx.TextOf(g.When)?.Contains("this turn") == true ? "ThisTurn" : "ThisWay"), nameof(DamageHistory))] }));
        Rule<G.UpToPermanents>((g, ctx) => Group(g.Permanents, Quantifier.Count, ctx, count: QuantityOf(g.Count), upTo: true));
        Rule<G.CountedObjects>((g, ctx) => g.Other ? Narrow(LowerAs<Selector>(g.Objects, ctx), Q(Distinction.Other), ctx) : LowerAs<Selector>(g.Objects, ctx));
        Rule<G.IndefiniteCardInZone>((g, ctx) => new ObjectSelector(Quantifier.Any, CardFilter(g.Card, ctx, g.Qualifiers), Other: ctx.TextOf(g)?.StartsWith("another") == true));
        Rule<G.CountedCardsInZone>((g, ctx) =>
        {
            var count = g.Count.GetResolvedValue();
            return new ObjectSelector(
                Quantifier.Count,
                CardFilter(g.Card, ctx, g.Qualifiers),
                Count: count switch { G.UpToCount upTo => LowerAs<Quantity>(upTo.Count, ctx), G.Quantity quantity => QuantityOf(quantity), _ => null },
                UpTo: count is G.UpToCount,
                Other: g.Other == true);
        });
        Rule<G.AllCardsFromZone>((g, ctx) => new ObjectSelector(Quantifier.All, CardFilter(g.Card, ctx, g.Qualifiers)));
        Rule<G.HandledObject>((g, ctx) =>
            // ("The discovered card" may be a spell by now.)
            g.How == G.ThisWayAction.Discovered ? new ObjectSelector(Quantifier.Those, new ObjectFilter())
                // "The exiled card" where nothing before it on the line exiles one: the card another ability of this exiled.
                : g.How == G.ThisWayAction.Exiled && g.CardType is null && ctx.TextBefore(g)?.Contains("exile", StringComparison.OrdinalIgnoreCase) == false
                    ? new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], With: [new Related(Relation.ExiledWith, new Self())]))
                : new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: g.CardType is { } type ? [Kind(type)] : [Kind("card")], Qualifiers: [Q(g.How)])));
        Rule<G.OneOfThem>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(With: [new Related(Relation.Among, LowerAs<Selector>(g.Group, ctx))]), Count: new Fixed(1)));
        Rule<G.ObjectsAffectedThisWay>((g, ctx) =>
        {
            var quantifier = g.Quantifier.ToString() switch { "Each" => Quantifier.Each, "All" => Quantifier.All, _ => Quantifier.Any };
            // "Return each card put into a graveyard this way", "a creature card put into your graveyard this way":
            // those the step before affected, as many as said.
            return Lower(g.Affected, ctx) switch
            {
                ObjectSelector { Quantifier: Quantifier.Those } those => those with { Quantifier = quantifier },
                Effect affected => new ObjectSelector(quantifier, new ObjectFilter(With: [new AffectedBy(affected)])),
                var other => new ObjectSelector(quantifier, new ObjectFilter(With: [PredicateOf(other, ctx, g.Affected)])),
            };
        });
        Rule<G.TargetSpell>((g, ctx) =>
            new ObjectSelector(Quantifier.Target, FilterOf(ctx, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.Bound]) with { Kinds = [Kind("spell")] }, Count: g.UpTo is null ? null : LowerAs<Quantity>(g.UpTo, ctx), UpTo: g.UpTo?.GetResolvedValue() is G.UpToCount));
        Rule<G.TargetAbility>((g, ctx) =>
            new ObjectSelector(Quantifier.Target, FilterOf(ctx, controller: g.Controller, narrowing: [g.Source is null ? null : new In(Relation.AbilityOf, g.Source), g.Targeting]) with { Kinds = [Kind(g.Kind)] }));
        Rule<G.ThatStackObject>((g, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(g.Kind)])));
        Rule<G.ExtremePermanent>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(g.Kind)], Qualifiers: g.OrTied == true ? [Q(Distinction.OrTied)] : null, With: [PredicateOf(Lower(g.Extreme, ctx), ctx, g.Extreme)]), Count: new Fixed(1)));
        Rule<G.ManaValueLimit>((g, ctx) => new CharacteristicBound(["ManaValue"], QuantityOf(g.Amount), ctx.TextOf(g)?.EndsWith("more") == true ? Comparison.GreaterOrEqual : Comparison.LessOrEqual));
        // "Only a single golem" is any golem, on a card with that name too.
        Rule<G.SpellTargets>((g, ctx) => new Targeting(
            g.Count == G.SpellTargetCount.OnlyASingle && g.Targeted.GetResolvedValue() is G.PermanentPhrase { ShortName: not null } && ctx.TextOf(g.Targeted)?.Trim() is { Length: > 0 } kind
                ? new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(char.ToUpperInvariant(kind[0]) + kind[1..])]))
                : LowerAs<Selector>(g.Targeted, ctx),
            g.Count?.ToString()));

        // Amounts.
        Rule<G.LifeEqualTo>((g, ctx) => LowerAs<Quantity>(g.Amount, ctx));
        Rule<G.MeasuredDamage>((g, ctx) => g.Measure is null ? null : LowerAs<Quantity>(g.Measure, ctx));
        Rule<G.ScaledAmount>((g, ctx) =>
            new Scaled(LowerAs<Quantity>(g.Base, ctx), Lower(g.Factor, ctx) is Term factor ? factor.Value : ctx.TextOf(g.Factor), Lower(g.Rounded, ctx) is Term rounding ? rounding.Value : ctx.TextOf(g.Rounded)));
        Rule<G.CharacteristicOf>((g, ctx) => new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()));
        Rule<G.CharacteristicOfObject>((g, ctx) => new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()));
    }

    /// <summary>Effects in order, nested sequences flattened.</summary>
    static Effect Seq(params Effect[] parts)
    {
        List<Effect> steps = [];
        foreach (var part in parts)
            if (part is Sequence sequence)
                steps.AddRange(sequence.Steps);
            else if (part is not null)
                steps.Add(part);

        // A duration or condition said before the steps it covers (see Coerce).
        if (steps.Count > 1 && steps[0] is LeadIn { Lasts: { } lasts })
            return new Lasting(Seq([.. steps.Skip(1)]), lasts);
        if (steps.Count > 1 && steps[0] is LeadIn { If: { } leading })
            return new Conditional(leading, Seq([.. steps.Skip(1)]));
        // "Gets +1/+1 and becomes the color of your choice until end of turn": the duration said last covers the buffs
        // before it that have none (a one-shot buff never lasts forever).
        if (steps.Count > 1 && DurationOfBuff(steps[^1]) is { } shared)
            for (var i = 0; i < steps.Count - 1; i++)
                steps[i] = steps[i] switch
                {
                    Pump { Duration: null } pump => pump with { Duration = shared },
                    BecomesAspect { Duration: null } becomes => becomes with { Duration = shared },
                    Animate { Duration: null } animate => animate with { Duration = shared },
                    var step => step,
                };
        return steps.Count == 1 ? steps[0] : new Sequence(steps);
    }

    static Duration DurationOfBuff(Effect effect) =>
        effect switch
        {
            Pump { Duration: UntilPhase until } => until,
            BecomesAspect { Duration: UntilPhase until } => until,
            Animate { Duration: UntilPhase until } => until,
            _ => null,
        };

    /// <summary>Runs <paramref name="body"/> with <paramref name="subject"/> (a glyph, possibly null) as the clause's subject.</summary>
    IrNode WithSubject(LoweringContext ctx, object subject, Func<IrNode> body)
    {
        if (subject is null)
            return body();

        var previous = ctx.Subject;
        ctx.Subject = LowerAs<Selector>(subject, ctx);

        try
        {
            return body();
        }
        finally
        {
            ctx.Subject = previous;
        }
    }

    /// <summary>An effect given a duration: folded into a buff that has none, else wrapped as <see cref="Model.Lasting"/>.</summary>
    static Effect Lasting(Effect effect, Duration duration) =>
        duration is null ? effect
        : effect is Pump { Duration: null } pump ? pump with { Duration = duration }
        : effect is Animate { Duration: null } animate ? animate with { Duration = duration }
        : HeldFor(effect, duration);

    /// <summary>"Until your next turn, this creature becomes a copy of target creature": the copy has a duration of its own.</summary>
    static Effect HeldFor(Effect effect, Duration duration) =>
        effect is BecomeCopy { Duration: null } copy ? copy with { Duration = duration } : new Lasting(effect, duration);

    /// <summary>A lowered cost: a cost as it is, an effect as an action cost, anything else opaque.</summary>
    Cost CostOf(IrNode node, object source, LoweringContext ctx) =>
        node switch
        {
            Cost cost => cost,
            Effect effect => new ActionCost(effect),
            _ => Coerce<Cost>(node, source, ctx),
        };

    /// <summary>Objects put onto the battlefield as <paramref name="destination"/> says: tapped, under whose control, transformed, attached, with counters.</summary>
    ChangeZone ToBattlefield(Selector objects, G.ToTheBattlefieldUnderControl destination, LoweringContext ctx)
    {
        List<string> states = [];
        var tapped = destination.State is G.EntryState.Tapped or G.EntryState.TappedAndAttacking || destination.StateAfterControl is G.EntryState.Tapped or G.EntryState.TappedAndAttacking;

        var with = EffectsOf([.. LowerAll(destination.WithCounters, ctx), .. LowerAll(destination.Attached, ctx).Select(x => x is Related { Relation: Relation.AttachedTo } attached ? new Attach(objects, attached.To) : x)]);
        if (destination.Transformed == true || destination.AndTransformed == true)
            states.Add("Transformed");
        if (destination.State is G.EntryState.TappedAndAttacking || destination.StateAfterControl is G.EntryState.TappedAndAttacking)
            states.Add("Attacking");
        if (destination.State is G.EntryState.FaceDown || destination.StateAfterControl is G.EntryState.FaceDown)
            states.Add("FaceDown");

        return new ChangeZone(objects, new ZoneRef("Battlefield"), tapped, destination.Control is null ? null : LowerAs<Selector>(destination.Control.Whose, ctx), OrNull(states), OrNull(with));
    }

    static ObjectSelector TopOfLibrary(Quantity count, Selector owner) =>
        new(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(Position.Top)], Zone: new ZoneRef("Library", owner)), Count: count);
}

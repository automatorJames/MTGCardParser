namespace MTGRulesIR.Lowering;

/// <summary>Selectors: the card itself, targets, groups of permanents, cards in zones, players, and the parts of a filter.</summary>
public sealed partial class Lowerer
{
    void RegisterSelectors()
    {
        Rule<This>((g, ctx) => new Self());
        Rule<G.ThisCreature>((g, ctx) => new Self());
        Rule<G.ThisSpell>((g, ctx) => new Self());

        Rule<G.SpecificTarget>((g, ctx) =>
            g.Kind.GetResolvedValue() is G.TargetKind { PlayerIdentity: { } identity } && g.Qualifiers is null && g.Controller is null && g.With is null && g.InCombat is null && g.Stats is null
                ? new PlayerSelector(identity == G.PlayerIdentity.Opponent ? PlayerKind.TargetOpponent : PlayerKind.TargetPlayer,
                    // "Up to one target player puts all the cards from their graveyard …" (Endurance): none will do.
                    UpTo: g.Prefix is G.TargetPrefix.UpToOne or G.TargetPrefix.UpToOneOther ? true : null)
                : new ObjectSelector(
                Quantifier.Target,
                Held(FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, controller: g.Controller ?? g.ControllerAfterWith,
                    narrowing: [g.Stats, g.With, g.InCombat?.GetResolvedValue() is G.HeldSinceTurnBegan ? Q("ControlledSinceBeginningOfTurn", "History") : g.InCombat, g.OtherThan, g.ChosenBy, g.DealtDamageThisTurn ? Q(DamageHistory.DealtDamageThisTurn) : null]), g.InCombat?.GetResolvedValue() as G.HeldSinceTurnBegan),
                UpTo: g.Prefix is G.TargetPrefix.UpToOne or G.TargetPrefix.UpToOneOther,
                Other: g.Prefix is G.TargetPrefix.Another or G.TargetPrefix.UpToOneOther or G.TargetPrefix.ASecond or G.TargetPrefix.AThird));

        // ("One or more target creatures become red", Dwarven Song: a count of its own, not one with a word about the creature.)
        Rule<G.CountedTargets>((g, ctx) =>
            new ObjectSelector(
                Quantifier.Target,
                FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.With, g.Sharing, g.Suffix == G.CountSuffix.OrMore ? null : g.Suffix, g.Happened]),
                Count: LowerAs<Quantity>(g.Count, ctx) is var count && g.Suffix == G.CountSuffix.OrMore && count is Fixed { Value: 1 } ? new Special("OneOrMore") : count,
                UpTo: g.UpTo));

        Rule<G.AnyTarget>((g, ctx) =>
            new ObjectSelector(Quantifier.Target, FilterOf(ctx, narrowing: [g.ChosenBy, g.Happened, g.Isnt]) with { Kinds = [Kind("any")] }, Other: g.Which != G.AnyTargetChoice.Any));

        Rule<G.IndefinitePermanent>((g, ctx) =>
            new ObjectSelector(
                Quantifier.Any,
                WithStats(FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifier, controller: g.Controller, narrowing: [g.With, g.OtherThan, g.ChosenBy, g.Colored]), g.Stats, ctx),
                Other: g.Determiner == G.IndefiniteDeterminer.Another));

        Rule<G.Permanents>((g, ctx) =>
            new ObjectSelector(
                Quantifier.All,
                FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.PreNarrowed, g.Narrowed, g.InCombat, g.OtherThan])));

        Rule<G.AllPermanents>((g, ctx) =>
            Group(g.Permanents, Quantifier.All, ctx, other: g.Other || g.Except?.Spared.GetResolvedValue() is This) is var all && g.Except?.Spared.GetResolvedValue() is not This
                ? Sparing(all, g.Except, ctx)
                : all);
        Rule<G.EachPermanents>((g, ctx) => Sparing(Group(g.Permanents, Quantifier.Each, ctx, other: g.Other), g.Except, ctx));
        Rule<G.OneOrMorePermanents>((g, ctx) => Group(g.Permanents, Quantifier.Any, ctx, other: g.Other, count: new Special("OneOrMore")));
        // "Up to two lands you control", "two other creatures": the words around the count are the glyph's own.
        Rule<G.CountedPermanents>((g, ctx) =>
        {
            var text = ctx.TextOf(g)?.Trim() ?? "";
            var upTo = text.StartsWith("up to ", StringComparison.OrdinalIgnoreCase);
            var rest = text[(upTo ? 6 : 0)..].TrimStart();
            if (ctx.TextOf(g.Count)?.Trim() is { Length: > 0 } counted && rest.StartsWith(counted, StringComparison.OrdinalIgnoreCase))
                rest = rest[counted.Length..].TrimStart();
            // (What was matched as the count may leave its "of", and may not be known by its text.)
            rest = System.Text.RegularExpressions.Regex.Replace(rest, "^(?:any number |one or more )?(?:of )?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return Group(g.Permanents, Quantifier.Count, ctx, other: rest.StartsWith("other ", StringComparison.OrdinalIgnoreCase), count: LowerAs<Quantity>(g.Count, ctx), upTo: upTo);
        });

        Rule<G.EnchantedPermanent>((g, ctx) =>
            new ObjectSelector(Quantifier.Attached, FilterOf(ctx, kinds: g.Kind) with { Qualifiers = [Q(g.Attachment)] }));

        Rule<G.TargetCardInZone>((g, ctx) =>
        {
            var filter = CardFilter(g.Card, ctx, g.Qualifiers);
            var selector = new ObjectSelector(Quantifier.Target, filter);

            return g.UpTo?.GetResolvedValue() switch
            {
                G.UpToCount upTo => selector with { Count = LowerAs<Quantity>(upTo.Count, ctx), UpTo = true },
                G.TargetPrefix prefix => selector with { UpTo = prefix is G.TargetPrefix.UpToOne or G.TargetPrefix.UpToOneOther, Other = prefix is not G.TargetPrefix.UpToOne },
                G.Quantity count => selector with { Count = QuantityOf(count) },
                _ => selector,
            };
        });

        Rule<G.CardOutsideBattlefield>((g, ctx) => CardFilter(g, ctx));

        Rule<G.ThatCardPhrase>((g, ctx) =>
        {
            var selector = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: g.CardType is { } type ? [Kind(type)] : null), Count: g.Count is { } count ? QuantityOf(count) : null);
            // "The chosen cards" are what a "choose …" picked, whatever was done since ("sacrifice a creature. if you do, return the chosen cards").
            if (ctx.TextOf(g)?.TrimStart().StartsWith("the chosen", StringComparison.OrdinalIgnoreCase) == true || ctx.TextOf(g)?.TrimStart().StartsWith("the last chosen", StringComparison.OrdinalIgnoreCase) == true)
                selector = selector with { Filter = selector.Filter with { Qualifiers = [Q(Provenance.Chosen)] } };
            // "The exiled card" is one this exiled, whether earlier in the ability or by another of its abilities.
            if (ctx.TextOf(g)?.Contains("exiled", StringComparison.OrdinalIgnoreCase) == true)
                selector = selector with { Filter = selector.Filter with { Kinds = [Kind("card")], Qualifiers = g.CardType is { } exiled ? [Q(exiled)] : null, With = [new Related(Relation.ExiledWith, new Self())] } };
            return selector;
        });

        Rule<G.TheRest>((g, ctx) => new ObjectSelector(Quantifier.Rest, null));

        Rule<G.OnTheBattlefield>((g, ctx) => null);

        // "Other than werewolves and wolves": of none of those kinds.
        Rule<G.OtherThanThis>((g, ctx) => g.Self.GetResolvedValue() is G.PluralKind or ManyOf<G.PluralKind> && LowerAll(g.Self, ctx) is { Count: > 0 } kinds && kinds.All(x => x is Term)
            ? new QualifierChoice(kinds.Cast<Term>().Select(x => new Qualifier(x.Value, true, x.Vocabulary)).ToList(), Connective.And)
            : new Related(Relation.OtherThan, LowerAs<Selector>(g.Self, ctx)));

        Rule<G.TargetsController>((g, ctx) =>
            new PlayerSelector(g.Role == G.PlayerRole.Owner ? PlayerKind.OwnerOf : PlayerKind.ControllerOf, LowerAs<Selector>(g.Target, ctx)));

        // "The owner of target nonland permanent": the "of" form of the same.
        Rule<G.RoleOfTarget>((g, ctx) =>
            new PlayerSelector(g.Role == G.PlayerRole.Owner ? PlayerKind.OwnerOf : PlayerKind.ControllerOf, LowerAs<Selector>(g.Target, ctx)));

        Rule<G.ThatCardsController>((g, ctx) =>
            new PlayerSelector(g.Role == G.PlayerRole.Owner ? PlayerKind.OwnerOf : PlayerKind.ControllerOf, LowerAs<Selector>(g.Card, ctx)));

        Rule<G.ObjectPossessive>((g, ctx) => LowerAs<Selector>(g.Object, ctx));

        Rule<G.TargetedPlayer>((g, ctx) =>
            new PlayerSelector(g.Player == G.PlayerIdentity.Opponent ? PlayerKind.TargetOpponent : PlayerKind.TargetPlayer));

        Rule<G.EachPlayers>((g, ctx) =>
            new PlayerSelector(g.Player == G.PlayerIdentity.Opponent ? PlayerKind.EachOpponent : g.Other == true ? PlayerKind.EachOtherPlayer : PlayerKind.EachPlayer));

        Rule<G.PlayerPossessive>((g, ctx) => LowerAs<Selector>(g.Player, ctx));

        Rule<G.WhichPlayer>((player, ctx) => Player(player));
        Rule<G.Whose>((whose, ctx) => PlayerOf(whose));

        // "A creature you control but don't own", "… you own but don't control": the one relation, and its owner isn't its controller.
        Rule<G.ControlledBy>((g, ctx) => g.Relation switch
        {
            G.ControlRelation.ControlButDontOwn or G.ControlRelation.OwnButDontControl when !g.Negated => new ObjectFilter(
                Controller: new Controlled(LowerAs<Selector>(g.Controller, ctx), g.Relation == G.ControlRelation.ControlButDontOwn ? "Control" : "Own"),
                With: [new OwnedByController(Negated: true)]),
            _ => new Controlled(LowerAs<Selector>(g.Controller, ctx), g.Relation.ToString(), g.Negated),
        });

        // "blue or red" is a choice of qualifiers; "tapped, blue" (and any other run) narrows by all of them. Card types
        // listed with "and" are each its own kind of object, so either: "creature and enchantment spells", "artifact,
        // creature, enchantment, and land cards" (an "artifact creature card" is both). "Instant and sorcery" keeps the
        // narrowing shape the engine reads as either.
        Rule<ManyOf<G.TargetQualifier>>((g, ctx) =>
        {
            var options = LowerAll(g.Items, ctx).OfType<Qualifier>().ToList();
            var listed = g.Conjunction == Glyphotype.Conjunction.And && options.Count >= 2
                && options.All(x => x is { Vocabulary: "CardType", Negated: false })
                && !options.All(x => x.Quality is "Instant" or "Sorcery")
                && System.Text.RegularExpressions.Regex.IsMatch(ctx.TextOf(g) ?? "", @"\band\b|,");
            return new QualifierChoice(options, g.Conjunction == Glyphotype.Conjunction.Or || listed ? Connective.Or : Connective.And);
        });

        Rule<G.TargetQualifier>((g, ctx) =>
            Lower(g.Quality, ctx) is Term term ? new Qualifier(term.Value, g.IsNegated, term.Vocabulary) : new Qualifier(ctx.TextOf(g.Quality), g.IsNegated));

        Rule<G.PluralKind>((g, ctx) => Lower(g.Kind, ctx));

        Rule<G.WithKeywords>((g, ctx) =>
        {
            List<IrNode> rest = [];
            var keywords = Terms(g.Keywords, ctx, rest);
            return rest.Count == 0 ? new HasKeywords(keywords, g.Having == G.Having.Without) : new OpaqueNode(ctx.TextOf(g), nameof(G.WithKeywords));
        });

        Rule<G.WithCharacteristicBound>((g, ctx) =>
            // "With power 3 or greater", "mana value 2 or less": the bound includes its number.
            new CharacteristicBound(Terms(g.Characteristic, ctx), LowerAs<Quantity>(g.Quantity, ctx), g.Comparison == G.Comparison.Less ? Comparison.LessOrEqual : Comparison.GreaterOrEqual, g.Total));

        Rule<G.CardsInZone>((g, ctx) =>
            new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers, zone: g.Zone, narrowing: [g.Named, g.With, g.Narrowed]) with { Kinds = [Kind("card")] }));

        Rule<G.PlayersZone>((g, ctx) => new ZoneRef(g.Zone.ToString(), LowerAs<Selector>(g.Whose, ctx)));
        Rule<G.NonBattlefieldZone>((zone, ctx) => new ZoneRef(zone.ToString()));
        Rule<G.IntoZone>((g, ctx) => new ZoneRef(g.Zone.Zone.ToString(), LowerAs<Selector>(g.Zone.Whose, ctx), g.Depth?.ToString()));
        Rule<G.ToTheBattlefieldUnderControl>((g, ctx) => new ZoneRef("Battlefield", g.Control is null ? null : LowerAs<Selector>(g.Control.Whose, ctx)));
        Rule<G.UnderControlOf>((g, ctx) => LowerAs<Selector>(g.Whose, ctx));
    }

    /// <summary>"A 1/1 creature": of just that power and toughness.</summary>
    ObjectFilter WithStats(ObjectFilter filter, object stats, LoweringContext ctx) => stats is null ? filter
        : Lower(stats, ctx) is StatsMod { Power: { } power, Toughness: { } toughness }
            ? filter with { With = [.. filter.With ?? [], new CharacteristicBound(["Power"], power, Comparison.Equal), new CharacteristicBound(["Toughness"], toughness, Comparison.Equal)] }
            : filter with { With = [.. filter.With ?? [], new OpaquePredicate(ctx.TextOf(stats), nameof(G.PowerToughness))] };

    /// <summary>"all …", "each …", "one or more …", "two …": the permanents' selector with the group's quantifier.</summary>
    Selector Group(G.Permanents permanents, Quantifier quantifier, LoweringContext ctx, bool other = false, Quantity count = null, bool upTo = false)
    {
        var inner = LowerAs<Selector>(permanents, ctx);
        return inner is ObjectSelector selector ? selector with { Quantifier = quantifier, Other = other || selector.Other, Count = count ?? selector.Count, UpTo = upTo || selector.UpTo } : inner;
    }

    /// <summary>A filter for cards outside the battlefield: their zone and owner, and the kinds and bounds that narrow them.</summary>
    static bool IsNoBasicLand(Glyphotype.GlyphPrimitives.OneOfBase narrowed) => narrowed?.GetResolvedValue() is G.OtherThanBasicLand;

    ObjectFilter CardFilter(G.CardOutsideBattlefield card, LoweringContext ctx, object qualifiers = null)
    {
        // "Exiles all cards from it": the zone an earlier phrase named.
        // "From your hand or graveyard": either zone ("Hand/Graveyard").
        object zone = card.Zone.GetResolvedValue() switch
        {
            It it => ZoneOfReference(it, ctx) ?? (object)card.Zone,
            G.PlayersZones zones => LowerAs<ObjectSelector>(zones, ctx)?.Filter.Zone ?? (object)card.Zone,
            // "Target suspended card".
            G.NonBattlefieldZone.ExileSuspended => null,
            _ => card.Zone,
        };
        var filter = FilterOf(ctx, qualifiers: qualifiers, controller: card.Owner, zone: zone, narrowing: [IsNoBasicLand(card.Bound) ? null : card.Bound, IsNoBasicLand(card.Narrowed) ? null : card.Narrowed]);
        // "Other than a basic land card": every basic card is a land.
        if (IsNoBasicLand(card.Bound) || IsNoBasicLand(card.Narrowed))
            filter = filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(G.Supertype.Basic, true)] };
        // "From a single graveyard" (Night Soil as well as targeted exile): every card picked must share an owner.
        if (ctx.TextOf(card)?.Contains("a single graveyard", StringComparison.OrdinalIgnoreCase) == true)
            filter = filter with { With = [.. filter.With ?? [], new ShareAspect("Owner")] };
        if (card.Zone.GetResolvedValue() is G.NonBattlefieldZone.ExileSuspended)
            filter = filter with { Zone = new ZoneRef(nameof(Zone.Exile), State: "Suspended") };
        return filter with { Kinds = [Kind("card")], Qualifiers = card.AtRandom == true ? [.. filter.Qualifiers ?? [], Q(Manner.AtRandom)] : filter.Qualifiers };
    }
}

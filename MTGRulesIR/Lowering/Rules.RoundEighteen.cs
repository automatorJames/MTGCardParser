namespace MTGRulesIR.Lowering;

/// <summary>
/// The eighteenth round: more glyphs the grammar matches that had no rule, each lowered to nodes the model already has.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterRoundEighteen()
    {
        // "Whenever you cast a black spell or a swamp you control enters": either event.
        Rule<G.CastOrEntersEvent>((g, ctx) =>
            new EitherEvent([new SpellCastEvent(Player(g.Caster), LowerAs<Selector>(g.Spell, ctx)), new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), ["EntersTheBattlefield"])]));
        // "Double target player's life total": the player gains life equal to their life total.
        Rule<G.DoubleLifeTotal>((g, ctx) => new GainLife(LowerAs<Selector>(g.Player, ctx), new LifeTotal(LowerAs<Selector>(g.Player, ctx))));
        // "If excess damage was dealt this way", "… to that creature this way".
        Rule<G.ExcessDamageWasDealt>((g, ctx) => new CompareCount(new AmountThisWay("ExcessDamage"), Comparison.GreaterOrEqual, new Fixed(1)));
        // "If a card left your graveyard this turn", "three or more cards left your graveyard this turn".
        Rule<G.CardsLeftZoneThisTurn>((g, ctx) =>
        {
            if (LowerAs<ZoneRef>(g.Zone, ctx) is not { Zone: "Graveyard" } zone)
                return Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.CardsLeftZoneThisTurn));
            var count = g.Count.GetResolvedValue() switch
            {
                G.AtLeastCount atLeast => new Bound(LowerAs<Quantity>(atLeast.Count, ctx), Comparison.GreaterOrEqual),
                _ => (Quantity)null,
            };
            // "A creature card left your graveyard": only cards of that type.
            var kind = g.Kind is { } type ? new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")], Qualifiers: [new Qualifier(type.ToString(), Vocabulary: "CardType")])) : null;
            return new Happened(new PlayerAction(zone.Owner, "CardsLeftGraveyard", kind, Count: count), "ThisTurn");
        });
        // "For each land you control and each land card in your graveyard": both counted.
        Rule<G.CountedObjectsPair>((g, ctx) => new Union([LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)]));
        // "A library has twenty or fewer cards in it", "your library has ten or more cards in it": with no player named, any one player's.
        Rule<G.ZoneHoldsCards>((g, ctx) =>
        {
            if (ZoneOf(g.Zone, ctx) is not { } zone)
                return Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.ZoneHoldsCards));
            var comparison = g.Bound == G.CountBound.AtLeast ? Comparison.GreaterOrEqual : Comparison.LessOrEqual;
            Condition Of(Selector owner) =>
                new CountCondition(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: zone with { Owner = owner })), comparison, QuantityOf(g.Count));
            return zone.Owner is { } named ? Of(named) : new Or([Of(new PlayerSelector(PlayerKind.You)), Of(new PlayerSelector(PlayerKind.AnyOpponent))]);
        });
        // "A spell that has flash", "a creature spell that has an adventure" (a feature of the card, asked for as a keyword is).
        Rule<G.SpellHasFeature>((g, ctx) => new HasKeywords([g.Feature.GetResolvedValue().ToString()]));
        // "If that card has the chosen name".
        Rule<G.CardHasChosenName>((g, ctx) => new IsKind(LowerAs<Selector>(g.Card, ctx), [Kind("card")], Qualified: new ObjectFilter(With: [new OfChosen("Name")])));
        // "The damage dealt to you this turn", "… to target opponent this turn": to a player; to a permanent it isn't kept.
        Rule<G.DamageDealtThisTurn>((g, ctx) => g.Recipient.GetResolvedValue() switch
        {
            G.WhichPlayer which => new DamageOrLifeTotal("Damage", "Dealt", Player(which), "ThisTurn"),
            G.SpecificTarget target when Lower(target, ctx) is PlayerSelector player => new DamageOrLifeTotal("Damage", "Dealt", player, "ThisTurn"),
            G.PlayerReference player => new DamageOrLifeTotal("Damage", "Dealt", LowerAs<Selector>(player, ctx), "ThisTurn"),
            _ => new DamageOrLifeTotal("Damage", "Dealt", When: "ThisTurn", To: LowerAs<Selector>(g.Recipient, ctx)),
        });
        // "A spell with {x} in its mana cost".
        // "At the beginning of the chosen player's upkeep".
        Rule<G.ChosenPlayers>((g, ctx) => new PlayerSelector(PlayerKind.Chosen));
        // "If that spell is countered this way, put it on top of its owner's library instead of into that player's
        // graveyard": where the countering before it puts the spell (SelfReferenceRepair folds the two).
        Rule<G.InsteadOfGraveyard>((g, ctx) =>
            Lower(g.Effect, ctx) is ChangeZone { To: { } to } put
                ? new CounterSpell(null, to, put.UnderControlOf, g.Spell.GetResolvedValue() is G.IndefiniteSpell ? (LowerAs<Selector>(g.Spell, ctx) as ObjectSelector)?.Filter : null)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.InsteadOfGraveyard)));
    }
}

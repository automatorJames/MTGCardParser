namespace MTGRulesIR.Lowering;

/// <summary>Amounts and what is counted for them: mana symbols, unspent mana, players told apart by how they stand, what happened this turn.</summary>
public sealed partial class Lowerer
{
    void RegisterCounted()
    {
        var you = new PlayerSelector(PlayerKind.You);
        ObjectSelector counters(string kind, Selector player) =>
            new(Quantifier.All, new ObjectFilter(Kinds: [Kind("counter")], Qualifiers: kind is null ? null : [Q(kind, "CounterKind")], Controller: new Controlled(player, "Has")));

        // Amounts.
        Rule<G.KnownAmount>((known, ctx) => known switch
        {
            G.KnownAmount.DamageDealt => new AmountThisWay("DamageDealt"),
            G.KnownAmount.ThatDamage => new Special("ThatMuch"),
            G.KnownAmount.ChosenNumber => new Special("ChosenNumber"),
            G.KnownAmount.EnergyYouHave => new CountOf(counters("energy", you)),
            G.KnownAmount.UnspentMana => new UnspentMana(you),
            _ => Opaque(typeof(Quantity), known.ToString(), nameof(G.KnownAmount)),
        });
        // To a player it is a player's tally, to a permanent what was dealt to it.
        Rule<G.DamageAlreadyDealt>((g, ctx) =>
        {
            var kind = g.Kind?.ToString();
            return g.Recipient.GetResolvedValue() switch
            {
                G.WhichPlayer which => new DamageOrLifeTotal("Damage", "Dealt", Player(which), "ThisTurn", Kind: kind),
                G.PlayerReference player => new DamageOrLifeTotal("Damage", "Dealt", LowerAs<Selector>(player, ctx), "ThisTurn", Kind: kind),
                _ => new DamageOrLifeTotal("Damage", "Dealt", When: "ThisTurn", To: LowerAs<Selector>(g.Recipient, ctx), Kind: kind),
            };
        });
        Rule<G.LifeLostByAll>((g, ctx) => new DamageOrLifeTotal("Life", "Lost", new PlayerSelector(PlayerKind.EachPlayer), "ThisTurn"));
        Rule<G.TheirTotal>((g, ctx) => new TotalOf(new Reference(null, "those creatures"), g.Characteristic.ToString()));
        // "The greatest number of … an opponent controls" is one opponent's, as there is only one.
        Rule<G.GreatestCount>((g, ctx) => LowerAs<Selector>(g.Counted, ctx) switch
        {
            ObjectSelector { Filter: { Controller: { Relation: "Control", Negated: false, Player: PlayerSelector { Kind: PlayerKind.AnyPlayer } } } filter } held =>
                new MostInCommon(held with { Filter = filter with { Controller = null } }, "Controller"),
            ObjectSelector { Filter.Controller.Player: PlayerSelector { Kind: PlayerKind.AnyOpponent } } theirs => new CountOf(theirs),
            ObjectSelector { Filter.With: { } with } acted when with.OfType<ActedOn>().Any(x => x.By is PlayerSelector { Kind: PlayerKind.AnyOpponent }) => new CountOf(acted),
            _ => Opaque(typeof(Quantity), ctx.TextOf(g), nameof(G.GreatestCount)),
        });

        // What is counted.
        Rule<G.ManaSymbolsIn>((g, ctx) =>
        {
            var among = g.Costs.GetResolvedValue() switch
            {
                G.ManaCostsOf costs => LowerAs<Selector>(costs.Objects, ctx),
                G.OwnManaCost own => LowerAs<Selector>(own.Whose, ctx),
                _ => null,
            };
            if (among is null || g.Color == G.ManaColor.Colorless)
                return Opaque(typeof(Quantity), ctx.TextOf(g), nameof(G.ManaSymbolsIn));
            // Among all the permanents you control, that is devotion.
            var devotion = among is ObjectSelector { Other: false, Filter: { Kinds: [{ Value: "Permanent" }], Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null, Controller: { Relation: "Control", Negated: false, Player: PlayerSelector { Kind: PlayerKind.You } } } };
            return new Devotion([g.Color.ToString()], devotion ? null : among);
        });
        Rule<G.UnspentManaHeld>((g, ctx) => new UnspentMana(you, g.Color?.ToString()));
        Rule<G.UnlockedDoorsAmong>((g, ctx) => new UnlockedDoors(LowerAs<Selector>(g.Rooms, ctx)));
        Rule<G.YoursTheyControl>((g, ctx) =>
            new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind) with { Controller = new Controlled(you, "Own"), With = [new OwnedByController(Negated: true)] }));
        Rule<G.FullGraveyards>((g, ctx) => new CountOf(new PlayerSelector(PlayerKind.EachPlayer, Where: new CompareCount(
            new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(nameof(Zone.Graveyard), new Reference(null, "who"))))),
            Comparison.GreaterOrEqual,
            QuantityOf(g.Count.Count)))));
        Rule<G.AspectsItHas>((g, ctx) => new DistinctCount(g.Aspect.ToString(), LowerAs<Selector>(g.Object, ctx)));
        Rule<G.CountersAmongPlayers>((g, ctx) =>
        {
            var kind = g.Kind is { } type ? PatternOf(type) : null;
            return new Arithmetic(new CountOf(counters(kind, you)), nameof(G.ArithmeticOperator.Plus), new CountOf(counters(kind, new PlayerSelector(PlayerKind.AnyOpponent))));
        });
        Rule<G.TargetedObject>((g, ctx) => new Reference(null, "that " + g.CardType.ToString().ToLowerInvariant()));
        Rule<G.TargetedPlayerName>((g, ctx) => new PlayerSelector(ctx.TextOf(g) == "target opponent" ? PlayerKind.TargetOpponent : PlayerKind.TargetPlayer, Binding: ctx.Bind(g)));
        Rule<G.CardsNewInGraveyard>((g, ctx) => new ObjectSelector(Quantifier.All,
            new ObjectFilter(Kinds: [Kind("card")], With: [LowerAs<Predicate>(g.Arrived, ctx)], Zone: new ZoneRef(nameof(Zone.Graveyard), you))));
        Rule<G.CardsPutIntoGraveyard>((g, ctx) =>
            Lower(g.Graveyard, ctx) is ZoneRef { Owner: { } whose }
                ? new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")],
                    With: [new ActedOn(whose, "PutIntoAGraveyardFrom" + g.Origin)]))
                : Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.CardsPutIntoGraveyard)));
        Rule<G.PlayersToldApart>((g, ctx) =>
        {
            var who = new Reference(null, "who");
            Predicate told = g.Which.GetResolvedValue() switch
            {
                G.ComparedHoldings held => new Satisfying(new CompareControl(who, LowerAs<Selector>(held.Kind, ctx), held.Comparison == G.MoreOrFewer.More ? "AtLeast" : "AtMost", you)),
                G.HoldingAtLeast { What: G.HeldByPlayer.CardsInHand } cards => new Satisfying(new HandSize(who, new Bound(QuantityOf(cards.Count.Count), Comparison.GreaterOrEqual), Verb: "Has")),
                G.HoldingAtLeast poison => new Satisfying(new HasCountersCondition(who, new CounterSpec("poison", new Bound(QuantityOf(poison.Count.Count), Comparison.GreaterOrEqual)))),
                G.PlayerTookPart.AttackedByYou => new Satisfying(new Happened(new NamedEvent("YouAttacked"), "ThisTurn")),
                G.PlayerTookPart.DealtCombatDamage => new Satisfying(new Happened(new PlayerAction(who, "WasDealtCombatDamage"), "ThisTurn")),
                G.WhoClause clause => PlayerRelativeOf(clause.Which, ctx),
                _ => new OpaquePredicate(ctx.TextOf(g), nameof(G.PlayersToldApart)),
            };
            return new ObjectSelector(Quantifier.Each, new ObjectFilter(
                Kinds: [Kind("player")],
                Qualifiers: ctx.TextOf(g)?.Contains("opponent", StringComparison.OrdinalIgnoreCase) == true ? [Q(G.PlayerIdentity.Opponent)] : null,
                With: [told]));
        });
        Rule<G.CountedEvents>((counted, ctx) => counted switch
        {
            // What the step before did, as many times.
            G.CountedEvents.Won or G.CountedEvents.EnergyPaid or G.CountedEvents.CountersPut or G.CountedEvents.RevealedByThem or G.CountedEvents.PutOnLibrary or G.CountedEvents.Devoured => new Special("ThatMany"),
            // Of all the coins flipped or dice rolled, however much was done since.
            // (Said of attacks you make: "whenever you attack, create a food token for each player being attacked".)
            G.CountedEvents.PlayersAttacked => new Special("PlayersYouAttackedThisCombat"),
            G.CountedEvents.Win or G.CountedEvents.Heads => new Special("FlipsWon"),
            G.CountedEvents.Lost => new Special("FlipsLost"),
            G.CountedEvents.EvenResult => new Special("EvenDieRolls"),
            G.CountedEvents.OddResult => new Special("OddDieRolls"),
            G.CountedEvents.Regenerated => new Special("TimesRegeneratedThisTurn"),
            G.CountedEvents.Attacked => new TimesAttacked(),
            G.CountedEvents.Descended => new CountOf(CardsActedOn("card", "Descended")),
            G.CountedEvents.CastFromElsewhere => new Special("SpellsCastFromElsewhereThisTurn"),
            G.CountedEvents.CastAfterTheFirst => new Arithmetic(new Fixed(0), "Max", new Arithmetic(new CountOf(CardsActedOn("spell", "Cast")), nameof(G.ArithmeticOperator.Minus), new Fixed(1))),
            _ => Opaque(typeof(Quantity), counted.ToString(), nameof(G.CountedEvents)),
        });

        ObjectSelector CardsActedOn(string kind, string action) => new(Quantifier.All, new ObjectFilter(Kinds: [Kind(kind)], With: [new ActedOn(you, action)]));
    }
}

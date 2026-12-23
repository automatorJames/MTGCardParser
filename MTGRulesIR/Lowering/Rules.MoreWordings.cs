namespace MTGRulesIR.Lowering;

/// <summary>Wordings that several cards share and no rule read: coins and dice counted, cards in piles, what happens to a spell as it resolves, eminence, and hexproof looked past.</summary>
public sealed partial class Lowerer
{
    void RegisterMoreWordings()
    {
        Rule<G.OtherSpellsCast>((g, ctx) => OtherThanThis((ObjectSelector)Lower(g.Spells, ctx)));
        Rule<G.AnExiledCard>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: g.CardType is { } type ? [Q(type)] : null,
            With: g.With is null ? null : [LowerAs<Predicate>(g.With, ctx)], Zone: new ZoneRef("Exile"))));
        Rule<G.ChooseFriendOrFoe>((g, ctx) => new OpaqueEffect(ctx.TextOf(g), FriendsAndFoes.Mark));
        Rule<G.AnyPermanentOrPlayer>((g, ctx) => new Union([new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("Permanent")])), new PlayerSelector(PlayerKind.AnyPlayer)], Connective.Or));
        Rule<G.NewTargetMustBe>((g, ctx) => NewTargetIs(LowerAs<Selector>(g.Target, ctx)));
        Rule<G.CopyAimedAt>((g, ctx) => new ChangeTargets(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("TheCopy", "RetargetedObject")])), LowerAs<Selector>(g.Target, ctx)));
        // Coins and dice.
        Rule<G.FlipCoins>((g, ctx) => new FlipCoin(Actor(ctx), Count: QuantityOf(g.Count)));
        Rule<G.RollSidedDice>((g, ctx) => new RollDice(Actor(ctx), QuantityOf(g.Count), (int)g.Sides));

        // Piles. Nobody knows the order of cards exiled face down, so there is nothing to shuffle.
        Rule<G.ShuffleThePile>((g, ctx) => new Sequence([]));
        Rule<G.LookAndSeparate>((g, ctx) => 
        {
            var separate = LowerAs<Effect>(g.Separate, ctx);
            // "Them" are the cards looked at, and whoever looks separates them (an opponent, unless it's you).
            if (separate is SeparateIntoPiles piles)
                separate = piles with { Objects = new Reference(null, "them"), By = Actor(ctx) is PlayerSelector { Kind: PlayerKind.You } you ? you : null };
            return new Sequence([LowerAs<Effect>(g.Look, ctx), separate]);
        });

        // The command zone holds no card here.
        Rule<G.InCommandZoneOrBattlefield>((g, ctx) => new IsInZone(LowerAs<Selector>(g.Card, ctx), new ZoneRef("Battlefield")));

        // What has no hexproof can be targeted anyway.
        Rule<G.TargetableAsThough>((g, ctx) =>
        {
            var what = LowerAs<Selector>(g.What, ctx);
            if (what is ObjectSelector { Filter: { With: { } with } filter } selector)
                what = selector with { Filter = filter with { With = OrNull(with.Where(x => x is not HasKeywords { Keywords: [nameof(G.Keyword.Hexproof)] }).ToList()) } };
            return new CanAsThough(g.Opponents ? new Union([new PlayerSelector(PlayerKind.YourOpponents), what], Connective.And) : what, "BeTargeted", nameof(G.Keyword.Hexproof), Had: false, By: new PlayerSelector(PlayerKind.You));
        });

        Rule<G.MovedAsItResolves>((g, ctx) => Lower(g.Moving, ctx) is Exile exile
            ? new Replacement(new ObjectEvent(new Reference(null, "that spell"), ["ResolvesIntoGraveyard"]), exile with { Objects = new Reference(null, "it") })
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MovedAsItResolves)));

        Rule<G.ThatHasAnAdventure>((g, ctx) => new HasKeywords(["Adventure"]));
        Rule<G.ExileTargetPlayersGraveyards>((g, ctx) => new Exile(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")],
            Zone: new ZoneRef("Graveyard", new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [Kind("player")]), Count: new Special("AnyNumber")))))));

        // Said of the modes the sentence before it has chosen (see the rule for ChooseOne).
        Rule<G.ModesTargetDifferentPlayers>((g, ctx) => null);
        Rule<G.MayChooseModes>((g, ctx) => g.Count == G.ModeCount.Two
            ? new ChooseModes("NoneOrTwo", DifferentPlayers: ModesApart(ctx))
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MayChooseModes)));

        // "If a player taps a nonbasic land for mana, it produces …": joined to what it produces by the rule for ConditionalEffect.
        Rule<G.PlayerTapsForMana>((g, ctx) => new ManaProductionChange(LowerAs<Selector>(g.Permanent, ctx), g.Player == G.WhichPlayer.AnyPlayer ? null : Player(g.Player)));
        Rule<G.WouldEnterUncast>((g, ctx) =>
        {
            var entering = LowerAs<Selector>(g.Entering, ctx);
            return new ObjectEvent(entering, ["EntersTheBattlefield"], While: new WasCast(new Reference((entering as ObjectSelector)?.Binding, "it"), new PlayerSelector(PlayerKind.AnyPlayer), Negated: true));
        });

        // A game here has no commanders, so the greatest of their mana values is 0.
        Rule<G.CommandersManaValue>((g, ctx) => new Extreme("ManaValue", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Permanent)], Qualifiers: [Q("Commander", "PermanentDesignation")], Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Control")))));
        Rule<G.CheaperByCommander>((g, ctx) => null);

        // Marked here, and put in the words of what comes before it by DoTheSame.
        Rule<G.OpponentsDoTheSame>((g, ctx) => new OpaqueEffect(ctx.TextOf(g), DoTheSame.Mark));
    }

    /// <summary>"∞ — at the beginning of your upkeep, …": only once it's harnessed.</summary>
    static Ability WhileHarnessed(Ability ability, string text)
    {
        var harnessed = new ObjectIs(new Self(), [new Term("Harnessed", "PermanentDesignation")], Tense: "Is");
        return ability switch
        {
            TriggeredAbility { If: null } triggered => triggered with { If = harnessed },
            StaticAbility { While: null } fixedly => fixedly with { While = harnessed },
            _ => new OpaqueAbility(text, "WhileHarnessed"),
        };
    }

    /// <summary>"Other dragon spells you cast" (The Ur-Dragon): this one itself isn't meant.</summary>
    static ObjectSelector OtherThanThis(ObjectSelector objects) =>
        objects with { Filter = objects.Filter with { With = [.. objects.Filter.With ?? [], new Related(Relation.OtherThan, new Self())] } };

    /// <summary>"The new target must be a player", said of the target just changed (<see cref="NewTargets"/>).</summary>
    static ChangeTargets NewTargetIs(Selector target) => new(new Reference(null, NewTargets.Mark), target);

    /// <summary>"Each mode must target a different player."</summary>
    static bool? ModesApart(LoweringContext ctx) => ctx.Line.SourceText?.FormattedText?.Contains("each mode must target a different player") == true ? true : null;
}

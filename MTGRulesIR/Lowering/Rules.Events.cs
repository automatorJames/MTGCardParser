namespace MTGRulesIR.Lowering;

/// <summary>Triggers on either of two events or of two permanents, and the events with details of their own.</summary>
public sealed partial class Lowerer
{
    void RegisterEvents()
    {
        // "Whenever this creature attacks or becomes the target of a spell": the second event is the first one's subject's where it names none.
        Rule<G.EitherTrigger>((g, ctx) =>
        {
            var first = LowerAs<Event>(g.First, ctx);
            // "Whenever you play a land from exile or cast a spell from exile": the same player does both. (Where the land comes from nowhere in
            // particular, as in "whenever you play a land or cast a spell from anywhere other than your hand", what follows the spell is said of both.)
            if (g.Second.GetResolvedValue() is G.CastsSpellToo casts)
                return new TriggeredAbility(
                    new EitherEvent([first, first switch { PlayerAction { Player: var plays } => plays, SpellCastEvent { Caster: var caster } => caster, _ => null } is { } player
                        ? new SpellCastEvent(player, Narrow(LowerAs<Selector>(casts.Spell, ctx), Lower(casts.Narrowed, ctx), ctx, casts.Narrowed), casts.Verb == G.CastVerb.CastOrCopy)
                        : (Event)Opaque(typeof(Event), ctx.TextOf(g), nameof(G.EitherTrigger))]),
                    LowerAs<Effect>(g.Effect, ctx));
            // "Whenever you cast … or activate an ability that targets only {this}": the same player.
            if (g.Second.GetResolvedValue() is G.ActivatesToo activates)
                return new TriggeredAbility(
                    new EitherEvent([first, first is SpellCastEvent { Caster: { } activator }
                        ? new PlayerAction(activator, nameof(UseVerb.Activate), LowerAs<Selector>(activates.Ability, ctx))
                        : (Event)Opaque(typeof(Event), ctx.TextOf(g), nameof(G.EitherTrigger))]),
                    LowerAs<Effect>(g.Effect, ctx));
            Event second = g.Second.GetResolvedValue() is G.BecomesTargetOf or G.PermanentEvent
                ? first is ObjectEvent { Subject: { } subject }
                    ? ObjectEventOf(g.Second, subject, null, null, null, ctx)
                    : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.EitherTrigger)) as Event
                : LowerAs<Event>(g.Second, ctx);
            return new TriggeredAbility(new EitherEvent([first, second]), LowerAs<Effect>(g.Effect, ctx));
        });
        Rule<G.PermanentDoes>((g, ctx) =>
            ObjectEventOf(g.Event, LowerAs<Selector>(g.Subject, ctx), g.Under is null ? null : LowerAs<Selector>(g.Under.Whose, ctx), null, null, ctx));
        Rule<G.PlayerCasts>((g, ctx) =>
            new SpellCastEvent(
                Player(g.Caster),
                g.Narrowed is null ? LowerAs<Selector>(g.Spell, ctx) : Narrow(LowerAs<Selector>(g.Spell, ctx), Lower(g.Narrowed, ctx), ctx, g.Narrowed),
                g.Verb == G.CastVerb.CastOrCopy,
                CopyOnly: g.Verb == G.CastVerb.Copy ? true : null));
        Rule<G.PlayerPlaysLand>((g, ctx) =>
            new PlayerAction(Player(g.Player), "Played", new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(G.CardType.Land)], With: [new CastFrom(ZoneOf(g.From, ctx) ?? new ZoneRef(OpenSlots.Placeholder))]))));
        Rule<G.EitherSpell>((g, ctx) =>
            new Union([LowerAs<Selector>(g.First, ctx), Narrow(LowerAs<Selector>(g.Second, ctx), Lower(g.Narrowed, ctx), ctx, g.Narrowed)], Connective.Or));
        Rule<G.SpellQuality>((quality, ctx) => quality switch
        {
            G.SpellQuality.WithASingleTarget => new Targeting(null, "OnlyASingle"),
            G.SpellQuality.WithTargets => new Targeting(null),
            G.SpellQuality.ExactlyTwoColors => Q("ExactlyTwo", "ColorCount"),
            G.SpellQuality.OneOrMoreColors => Q(G.ManaColor.Colorless, negated: true),
            _ => Q("Teamwork", "SpellStatus"),
        });
        Rule<G.BecomesTargetOf>((g, ctx) =>
            new ObjectEvent(null, ["BecomesTarget"], By: Lower(g.Source, ctx) is Term source ? source.Value : null, ByController: Lower(g.Controller, ctx) as Controlled));
        // Beside the card itself, the second is another one, though "another" isn't said.
        Rule<G.EitherSubject>((g, ctx) =>
            (LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)) is var (first, second) && first is Self && second is ObjectSelector other
                ? new Union([first, other with { Other = true }], Connective.Or)
                : new Union([LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)], Connective.Or));
        Rule<G.ExploitsOne>((g, ctx) => new ObjectEvent(null, [nameof(G.PermanentEvent.ExploitsACreature)], Other: LowerAs<Selector>(g.Exploited, ctx)));
        Rule<G.DiscardingThisCard>((g, ctx) => new ObjectEvent(new Self(), [nameof(ObjectEventKind.Discarded)]));
        Rule<G.LastCounterIsRemoved>((g, ctx) => new NamedEvent(nameof(EventKind.LastCounterRemoved)));
        Rule<G.SpellOf>((g, ctx) =>
            LowerAs<Selector>(g.Spell, ctx) is ObjectSelector { Filter: { } filter } spell && Lower(g.Controller, ctx) is Controlled controller
                ? spell with { Filter = filter with { Controller = controller } }
                : Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.SpellOf)));
        Rule<G.CreaturesWithTotal>((g, ctx) =>
        {
            var (comparison, amount) = BoundOf(g.Bound, ctx);
            return new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [new CharacteristicBound([g.Characteristic.ToString()], amount, comparison, Total: true)]));
        });
        Rule<G.PlayerAttacksPlaneswalkers>((g, ctx) =>
        {
            var attackers = new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)]), Count: new Special("OneOrMore"));
            return new PlayerAction(Player(g.Player), nameof(G.PastPlayerAction.AttackedWith), Attacking(attackers, g.AndYou ? new Union([new PlayerSelector(PlayerKind.You), YourPlaneswalkers], Connective.Or) : YourPlaneswalkers));
        });
        Rule<G.DamageDealtToPlayer>((g, ctx) =>
            g.Player.GetResolvedValue() is G.WhichPlayer player
                ? new PlayerEvent(Player(player), DealtTo(g.Kind))
                // "Combat damage is dealt to you or a planeswalker you control".
                : new ObjectEvent(LowerAs<Selector>(g.Player, ctx), [DealtTo(g.Kind)]));
        Rule<G.ExactlyThatMany>((g, ctx) => Group(g.Permanents, Quantifier.Count, ctx, count: QuantityOf(g.Count)));
    }

    static ObjectSelector YourPlaneswalkers =>
        new(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Planeswalker)], Controller: new Controlled(new PlayerSelector(PlayerKind.You))));

    /// <summary>The attackers of a player, or of what that player has, as far as the text says whom they attack.</summary>
    static Selector Against(G.AttackedDefender? defender, Selector attackers) =>
        defender switch
        {
            G.AttackedDefender.You => Attacking(attackers, new PlayerSelector(PlayerKind.You)),
            // (One of them, each that is attacked; "one or more planeswalkers you control" are all of them together, PlayerAttacksPlaneswalkers.)
            G.AttackedDefender.PlaneswalkerYouControl => Attacking(attackers, YourPlaneswalkers with { Quantifier = Quantifier.Any }),
            _ => attackers,
        };

    static Selector Attacking(Selector attackers, Selector defender) =>
        attackers is ObjectSelector { Filter: var filter } some
            ? some with { Filter = (filter ?? new ObjectFilter()) with { With = [.. filter?.With ?? [], new InCombatWith(defender, nameof(CombatRelation.Attacking))] } }
            : attackers;
}

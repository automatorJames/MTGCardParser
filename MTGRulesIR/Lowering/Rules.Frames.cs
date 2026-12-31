namespace MTGRulesIR.Lowering;

/// <summary>The ability frames: what a line of card text is - a keyword line, a static, a trigger, an activated ability, a mode - and the sentence-level glue inside their effects.</summary>
public sealed partial class Lowerer
{
    /// <summary>
    /// Whether "if … would deal damage" or "if damage would be dealt …" is said of this turn: "would deal damage to a permanent or player this
    /// turn", "would deal damage this turn to an opponent". (Not "to a creature that entered this turn", which says which creature.)
    /// </summary>
    static bool DamageThisTurn(string condition) =>
        condition is not null && System.Text.RegularExpressions.Regex.IsMatch(condition.Trim(), @"would deal (\w+ )?damage this turn\b|(would deal|would be dealt)\b(?!.*\bthat (was|were|is|are|has|have|entered|dealt|attacked|blocked)\b).* this turn$");

    /// <summary>
    /// <paramref name="effect"/> as done by the clause's subject where that is a player other than you and the effect
    /// has no place for who does it ("target opponent puts a card from their hand on top of their library" is a
    /// <see cref="ChangeZone"/>, which names no player): the steps that lack one, each wrapped in a <see cref="PlayerDoes"/>.
    /// </summary>
    static Effect ByPlayer(Selector subject, Effect effect)
    {
        // "Whenever a player puts …", "any opponent may have you put that card into your hand": "a player" is who an event
        // is about or who is asked, not someone told to do it.
        // "If they don't, they return a permanent they control to its owner's hand" (Umbilicus): "they" may be objects, so only where
        // what is done is done to one of "their" own, which is theirs to choose.
        var they = subject is Reference { Text: "they" };
        if (effect is null || !they && subject is not (PlayerSelector { Kind: not (PlayerKind.You or PlayerKind.AnyPlayer or PlayerKind.AnyOpponent) } or Reference { Text: "that player" or "that opponent" }
            // "Each opponent who has three or more poison counters exiles the top card of their library": those of them.
            or ObjectSelector { Quantifier: Quantifier.Each, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] }))
            return effect;
        switch (effect)
        {
            case Sequence sequence:
            {
                var steps = sequence.Steps.Select(step => ByPlayer(subject, step)).ToList();
                return steps.Zip(sequence.Steps).All(x => ReferenceEquals(x.First, x.Second)) ? effect : sequence with { Steps = steps };
            }
            case Optional { Effect: { } inner } optional:
                return ByPlayer(subject, inner) is var done && ReferenceEquals(done, inner) ? effect : optional with { Effect = done };
            case Conditional { Then: { } then } conditional:
            {
                var (first, second) = (ByPlayer(subject, then), ByPlayer(subject, conditional.Else));
                return ReferenceEquals(first, then) && ReferenceEquals(second, conditional.Else) ? effect : conditional with { Then = first, Else = second };
            }
            case LetVariable { Effect: { } scoped } let:
                return ByPlayer(subject, scoped) is var defined && ReferenceEquals(defined, scoped) ? effect : let with { Effect = defined };
            // "Target player adds {b}", "that player adds two mana of any one color": theirs, not the ability's controller's.
            // (The controller of a permanent tapped for mana, who gets what a trigger on that adds, is the engine's to know.)
            case AddMana when !they && subject is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent or PlayerKind.EachPlayer or PlayerKind.EachOpponent } or Reference:
                return new PlayerDoes(subject, effect);
            case ChangeZone { Objects: var own } when they:
                return OneOfTheirs(own) ? new PlayerDoes(subject, effect) : effect;
            case Tap { Objects: var own } when they:
                return OneOfTheirs(own) ? new PlayerDoes(subject, effect) : effect;
            case Exile { Objects: var own } when they:
                return OneOfTheirs(own) ? new PlayerDoes(subject, effect) : effect;
            case not null when they:
                return effect;
            // "Each player gets a poison counter": the players are what the effect is done to, not who does it.
            case ChangeZone or Exile or Untap or Tap or TapOrUntap or ShuffleInto or PutCounters or RemoveCounters or Destroy or Attach or KeywordAction
                when !effect.GetType().GetProperties().Any(property => property.GetValue(effect) is Selector named && (ReferenceEquals(named, subject) || named.Equals(subject))):
                return new PlayerDoes(subject, effect);
            default:
                return effect;
        }
    }

    /// <summary>"A permanent they control", "two lands they control": some of what "they" control, not all of it nor a target.</summary>
    static bool OneOfTheirs(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.Controller: { Player: Reference { Text: "they" }, Negated: false } };

    /// <summary>
    /// "Target creature you control explores", "whenever a creature you control enters, it explores": the keyword action
    /// is done by the clause's subject where that is an object other than this one (which an action with no object is about).
    /// </summary>
    static Effect BySubject(Selector subject, Effect effect) =>
        effect is KeywordAction { Objects: null, Actions: [{ Keyword: "Explore" or "Connive" or "Adapt" or "Exert" or "Suspect" or "Endure" or "Flip" }, ..] } action
        && subject is ObjectSelector or Reference { Text: not ("they" or "that player" or "that opponent") }
            ? action with { Objects = subject }
            : effect;

    void RegisterFrames()
    {
        Rule<G.SubjectDoes>((g, ctx) =>
        {
            var previous = ctx.Subject;
            ctx.Subject = LowerAs<Selector>(g.Subject, ctx);

            try
            {
                return ByPlayer(ctx.Subject, BySubject(ctx.Subject, LowerAs<Effect>(g.Predicate, ctx)));
            }
            finally
            {
                ctx.LastClause = (g, ctx.Subject);
                ctx.Subject = previous;
            }
        });

        Rule<G.ActivatedAbility>((g, ctx) =>
            new ActivatedAbility(LowerAllAs<Cost>(g.Costs.Items, ctx).SelectMany(OneByOne).ToList(), LowerAs<Effect>(g.Effect, ctx)));
        // "Remove x time counters from this artifact and exile it": two costs, where the counters may say what x is.
        static IEnumerable<Cost> OneByOne(Cost cost) => cost is ActionCost { Action: Sequence { Steps: [RemoveCounters counters, Exile exile] } } ? [new ActionCost(counters), new ActionCost(exile)] : [cost];

        Rule<G.LoyaltyAbility>((g, ctx) =>
            new LoyaltyAbility(Signed(g.Cost.Sign ?? G.PlusMinus.Plus, LowerAs<Quantity>(g.Cost.Amount, ctx)), LowerAs<Effect>(g.Effect, ctx)));

        Rule<G.ChapterAbility>((g, ctx) =>
            new ChapterAbility(g.Chapters.Items.Select(x => (int)x + 1).ToList(), LowerAs<Effect>(g.Effect, ctx)));

        Rule<G.Mode>((g, ctx) => Lower(g.Effect, ctx) is Mode tiered ? tiered : new Mode(LowerAs<Effect>(g.Effect, ctx)));

        Rule<G.ChooseOne>((g, ctx) =>
            // "Choose one that hasn't been chosen [this turn] —": NeverChosen, NotChosenThisTurn.
            new ChooseModes(g.Count.ToString(), g.Chooser is { } chooser ? Player(chooser) : null, g.Unchosen?.ToString(),
                Repeatable: ctx.Line.SourceText?.FormattedText?.Contains("you may choose the same mode more than once") == true ? true : null,
                DifferentPlayers: ModesApart(ctx)));

        Rule<G.PermanentEventTrigger>((g, ctx) =>
        {
            var subject = LowerAs<Selector>(g.Subject, ctx);
            var under = g.Under is null ? null : LowerAs<Selector>(g.Under.Whose, ctx);
            Condition whileCondition = null;
            string only = null;

            if (g.Period is not null)
            {
                var period = Lower(g.Period, ctx);
                if (period is Condition condition)
                    whileCondition = condition;
                // "When this creature enters during the declare attackers step".
                else if (period is DuringPhase during)
                    whileCondition = new ItsPhase(during.Phase);
                else if (period is Term term)
                    only = term.Value;
                else if (period is ThisTurn turn)
                    only = turn.Period == "Turn" ? nameof(G.TurnSpan.ThisTurn) : nameof(EventSpan.ThisCombat);
                else if (period is not null)
                    return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.PermanentEventTrigger));
            }

            var trigger = ObjectEventOf(g.Event, subject, under, only, whileCondition, ctx);
            var effect = LowerAs<Effect>(g.Effect, ctx);

            // "Whenever equipped creature attacks the monarch, destroy target tapped nonland permanent that player controls":
            // "that player" is the player attacked, who with two players is the defending player.
            if (trigger is ObjectEvent { Events: var attacked } && attacked.Any(x => x is nameof(G.PermanentEvent.AttacksTheMonarch) or nameof(G.PermanentEvent.AttacksThePlayerWithTheMostLife) or nameof(G.PermanentEvent.AttacksEnchantedPlayer)))
                effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => node is Reference { Binding: null, Text: "that player" } ? new PlayerSelector(PlayerKind.DefendingPlayer) : node);

            return new TriggeredAbility(trigger, effect);
        });

        Rule<G.PutIntoGraveyardEvent>((g, ctx) =>
            new ObjectEvent(null, [g.Origin switch
            {
                G.GraveyardOrigin.FromTheBattlefield => nameof(G.PermanentEvent.IsPutIntoAGraveyardFromTheBattlefield),
                G.GraveyardOrigin.FromAnywhereOtherThanTheBattlefield => "IsPutIntoAGraveyardFromAnywhereOtherThanTheBattlefield",
                G.GraveyardOrigin.FromAnywhere => nameof(G.PermanentEvent.IsPutIntoAGraveyardFromAnywhere),
                _ => nameof(G.PermanentEvent.IsPutIntoAGraveyard),
            }], ZoneOwner: g.Whose == G.Whose.Any ? null : PlayerOf(g.Whose)));

        Rule<G.PhaseTrigger>((g, ctx) =>
            // (The step first: the player it names is "that player" in what is done.)
            EveryMainPhase(PhaseEventOf(g.When, ctx), ctx.TextOf(g.When)) is var when && LowerAs<Effect>(g.Effect, ctx) is var effect ? new TriggeredAbility(PlayersOwn(when, effect, ctx.TextOf(g.When)), effect) : null);

        Rule<G.SpellCastTrigger>((g, ctx) =>
            new TriggeredAbility(
                new SpellCastEvent(
                    Player(g.Caster),
                    Narrow(Narrow(LowerAs<Selector>(g.Spell, ctx), Lower(g.Narrowed, ctx), ctx, g.Narrowed), Lower(g.During, ctx), ctx, g.During),
                    g.Verb == G.CastVerb.CastOrCopy,
                    g.While is null ? null : LowerAs<Condition>(g.While.Condition, ctx),
                    CopyOnly: g.Verb == G.CastVerb.Copy ? true : null),
                LowerAs<Effect>(g.Effect, ctx),
                // "Using mana produced by {this}": at least one of what was spent on it.
                g.Using is null ? null : new CompareCount(new AmountOfManaSpent(For: new Reference(null, "that spell"), From: new Self()), Comparison.GreaterOrEqual, new Fixed(1))));

        Rule<G.IndefiniteSpell>((g, ctx) =>
            new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: null, qualifiers: g.Qualifiers, narrowing: [g.With]) with { Kinds = [Kind("spell")] }, Other: g.Determiner == G.IndefiniteDeterminer.Another));

        // "Whenever you attack while creatures you control have total power 8 or greater": the condition is checked as it
        // triggers, and read as an intervening "if".
        Rule<G.TriggeredAbility>((g, ctx) =>
        {
            // "When you cast this spell from your hand, …": only where it was cast from there.
            var place = g.Condition.GetResolvedValue() is G.CastingThisSpell { From: { } from } ? from : (G.CastPlace?)null;
            Condition cast = place switch
            {
                null => null,
                G.CastPlace.YourHand => new WasCast(new Self(), null, new ZoneRef("Hand", _you)),
                G.CastPlace.Exile => new WasCast(new Self(), null, new ZoneRef("Exile")),
                _ => new Not(new WasCast(new Self(), null, new ZoneRef("Exile"))),
            };
            // "Whenever you sacrifice a permanent during your turn", "the last time counter is removed from this card while it's exiled".
            var said = g.Condition.GetResolvedValue() as G.EventSaid;
            Condition where = said?.DoneDuringTurn is { } deed ? DuringTurnOf(deed.During)
                : said?.ThisMilestone?.Event == G.MilestoneOfThis.LastTimeCounterRemovedWhileExiled ? new IsInZone(new Self(), new ZoneRef("Exile")) : null;
            // "When this land has eight traffic counters on it, …": as soon as that is so.
            var trigger = g.Condition.GetResolvedValue() is G.EventSaid && said.HasCounters is not null && Lower(g.Condition, ctx) is Condition state ? new ConditionEvent(state) : said?.DoneDuringTurn is { } done ? LowerAs<Event>(done.Deed, ctx) : LowerAs<Event>(g.Condition, ctx);
            // "Whenever you gain life during your turn": the player's event has room for it.
            if (trigger is PlayerEvent { Timing: null } own && where is ItsPhase { Negated: false } && said?.DoneDuringTurn is not null)
                (trigger, where) = (own with { Timing = nameof(G.PlayerEventTiming.DuringYourTurn) }, null);
            List<Condition> conditions = [.. new[] { cast, where, DuringTurnOf(g.During), g.While is null ? null : LowerAs<Condition>(g.While.Condition, ctx) }.Where(x => x is not null)];
            var effect = LowerAs<Effect>(g.Effect, ctx);
            // "Whenever you attack enchanted player, that player loses 2 life".
            if (said?.AttacksEnchanted is not null)
                effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => node is Reference { Binding: null, Text: "that player" } ? new PlayerSelector(PlayerKind.EnchantedPlayer) : node);
            // "Whenever you attack with a creature an opponent owns, … that player loses 2 life": its owner, and not who attacks with it.
            if (said?.AttacksWithOwnedBy is not null && trigger is ObjectEvent { Subject: ObjectSelector attacker })
                effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => node is Reference { Binding: null, Text: "that player" } ? new PlayerSelector(PlayerKind.OwnerOf, Of: new Reference(attacker.Binding, "it")) : node);
            return new TriggeredAbility(trigger, effect, conditions.Count switch { 0 => null, 1 => conditions[0], _ => new And(conditions) });
        });

        // "if X would happen, Y" is a replacement effect; any other condition is a conditional one.
        Rule<G.ConditionalEffect>((g, ctx) =>
            Lower(g.Condition, ctx) switch
            {
                // "If a source you control would deal damage this turn, …" (a spell's): for the turn.
                WouldHappen { What: DealDamage { Portions: [{ Amount: null or Bound }] } } would when DamageThisTurn(ctx.TextOf(g.Condition)) =>
                    new Replacement(would, LowerAs<Effect>(g.Effect, ctx), new ThisTurn()),
                WouldHappen would => new Replacement(would, LowerAs<Effect>(g.Effect, ctx)),
                // "If a land is tapped for mana, it produces {b} instead of any other type and amount": the two halves of one change.
                ManaProductionChange tapped when Lower(g.Effect, ctx) is ManaProductionChange { Instead: not null } produced =>
                    tapped with { Instead = produced.Instead, AndAmount = produced.AndAmount },
                // "If a nontoken creature would enter and it wasn't cast, exile it instead."
                ObjectEvent { Events: ["EntersTheBattlefield"], While: WasCast { Negated: true } } uncast =>
                    new Replacement(uncast, LowerAs<Effect>(g.Effect, ctx) is Instead instead ? instead.Effect : LowerAs<Effect>(g.Effect, ctx)),
                // "If this creature would die, put it on top of its owner's library instead": a zone replacement, its "instead" implied.
                ObjectEvent dying when dying.Events.All(x => x == "Dies" || x.StartsWith("IsPutIntoAGraveyard", StringComparison.Ordinal)) =>
                    new Replacement(dying, LowerAs<Effect>(g.Effect, ctx) is Instead instead ? instead.Effect : LowerAs<Effect>(g.Effect, ctx)),
                // "If an opponent controls more creatures than you, this spell costs {6} less to cast": the condition of the change.
                Condition costs when Lower(g.Effect, ctx) is CostModification { Condition: null, Spells: Self } change => change with { Condition = costs },
                // "If excess damage was dealt to a permanent this way, create that many …": as much as the excess.
                CompareCount { Count: AmountThisWay { Kind: "ExcessDamage" } excess } dealt => new Conditional(dealt,
                    SelfReferenceRepair.Rewrite(LowerAs<Effect>(g.Effect, ctx), node => node is Special { Kind: "ThatMany" or "ThatMuch" } ? excess : node) as Effect),
                _ => new Conditional(LowerAs<Condition>(g.Condition, ctx), LowerAs<Effect>(g.Effect, ctx)),
            });

        Rule<G.WhileConditionStatic>((g, ctx) =>
            new StaticAbility(LowerAs<Effect>(g.Effect, ctx), LowerAs<Condition>(g.Condition, ctx)));

        Rule<G.AbilityWordAbility>((g, ctx) =>
            new LabeledAbility(g.Word.ToString(), AsAbility(Lower(g.Ability, ctx), ctx, g.Ability)));

        Rule<G.CardAbilityLine>((g, ctx) =>
        {
            List<IrNode> other = [];
            return new KeywordLine(KeywordsOf(g.Items, ctx, other), OrNull(other));
        });

        Rule<G.KeywordWithReminder>((g, ctx) =>
        {
            List<IrNode> other = [];
            List<KeywordInstance> keywords = [];
            if (g.LeadingKeywords is not null)
                keywords.AddRange(KeywordsOf(g.LeadingKeywords.Items.Select(x => x.Keywords.Items).ToList(), ctx, other));
            keywords.AddRange(KeywordsOf(g.Keywords.Items, ctx, other));
            return new KeywordLine(keywords, OrNull(other));
        });

        Rule<G.KeywordsBeforeSemicolon>((g, ctx) => Lower(g.Keywords, ctx));

        // Reminder text restates a rule the engine already has.
        Rule<G.ReminderText>((g, ctx) => null);

        Rule<G.EnchantPermanent>((g, ctx) =>
            new EnchantAbility(new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind, qualifiers: g.Qualifiers, controller: g.Controller, narrowing: [g.With, g.CardOutsideBattlefield]))));

        Rule<G.ActivationRestriction>((g, ctx) =>
            TimingsOf(g.Timings, ctx) is { } timings
                ? new ActivationLimits(timings)
                : Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.ActivationRestriction)));

        // A one-of whose alternatives include plain bools, so it's read property by property rather than by its resolved value.
        Rule<G.ActivationTiming>((g, ctx) =>
            // "Only during combat after blockers are declared": two timings, both of which must hold (TimingsOf takes them apart).
            g.During?.Before is { } point ? (PhaseRefOf(g.During, ctx) is { } window && PointTimingOf(point, ctx) is { } from ? new ActivationLimits([new Timing(nameof(TimingKind.During), window), from]) : new OpaqueNode(ctx.TextOf(g), nameof(G.ActivationTiming)))
            : g.During is not null ? (PhaseRefOf(g.During, ctx) is { } during ? new Timing(nameof(TimingKind.During), during) : new OpaqueNode(ctx.TextOf(g), nameof(G.ActivationTiming)))
            : g.Before is not null ? (PointTimingOf(g.Before, ctx) ?? (IrNode)new OpaqueNode(ctx.TextOf(g), nameof(G.ActivationTiming)))
            : g.OnceEachTurn ? new Timing("OnceEachTurn")
            : g.Once ? new Timing("Once")
            : g.AsASorcery ? new Timing("SorcerySpeed")
            : g.AsAnInstant ? new Timing("InstantSpeed")
            : g.OnlyIf is not null ? new Timing("If", If: LowerAs<Condition>(g.OnlyIf, ctx))
            : g.OnlyIfState is not null ? new Timing("If", If: LowerAs<Condition>(g.OnlyIfState, ctx))
            : g.OnlyDuring is not null ? (PhaseRefOf(g.OnlyDuring.During, ctx) is { } onlyDuring ? new Timing(nameof(TimingKind.During), onlyDuring) : new OpaqueNode(ctx.TextOf(g), nameof(G.ActivationTiming)))
            : new OpaqueNode(ctx.TextOf(g), nameof(G.ActivationTiming)));

        Rule<G.DelayedEffect>((g, ctx) =>
            // "You may play it until the end of your next turn": not delayed to then but lasting until then.
            g.When.TemporalDisposition == G.TemporalDisposition.Until && PhaseRefOf(g.When, ctx) is { } until
                ? Around(g.Effect, ctx, effect => HeldFor(effect, new UntilPhase(until)))
                : Around(g.Effect, ctx, effect => effect is Sequence { Steps: [Exile gone, ChangeZone { To.Zone: nameof(Zone.Battlefield) } back] }
                    // "Exile this permanent and return it to the battlefield … at the beginning of the next end step": it is exiled now.
                    ? Seq([gone, new Delayed(PlayersOwn(PhaseEventOf(g.When, ctx), back, ctx.TextOf(g.When)), back)])
                    : new Delayed(PlayersOwn(PhaseEventOf(g.When, ctx), effect, ctx.TextOf(g.When)), effect)));

        Rule<G.ThenEffect>((g, ctx) => Lower(g.Effect, ctx));

        Rule<G.MayDo>((g, ctx) => new Optional(LowerAs<Effect>(g.Predicate, ctx), ctx.Subject));
    }

}

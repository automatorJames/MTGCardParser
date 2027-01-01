using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Sentences the grammar reads whole and no rule lowered: what a permission costs on top, changing words in a text, choosing who attacks or
/// blocks, a landwalk of the chosen type, "this" being paid this way, "it's a land" said of something, and the like.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterWholePhrases()
    {
        // "Cast this card from your graveyard by discarding a card in addition to paying its other costs."
        Rule<G.CastWithAdditionalCost>((g, ctx) =>
        {
            var costs = LowerAllAs<Cost>(g.Payment, ctx).Select(x => x is ActionCost { Action: PayCost { Cost: { } paid } } ? paid : x).ToList();
            return Lower(g.Cast, ctx) is MayPlayFrom { Using: null } cast && costs.Count > 0
                ? cast with { Using = costs is [var only] ? only : new CompoundCost(costs) }
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CastWithAdditionalCost));
        });
        // "Change the text of target spell or permanent by replacing all instances of one color word with another or one basic land type with another."
        Rule<G.ChangeText>((g, ctx) =>
        {
            var words = Replacements(g.Replacements).Select(x => x.Kind switch
            {
                G.TextWordKind.ColorWord => "Color",
                var kind => kind.ToString(),
            }).ToList();
            return new ChangeText(LowerAs<Selector>(g.Changed, ctx), words, DurationOf(Lower(g.Duration, ctx)));
        });
        // "Choose which creatures attack this turn", "… block this turn and how those creatures block".
        Rule<G.ChooseCombatants>((g, ctx) => g.Action switch
        {
            G.CombatAction.Attack when !g.HowTheyBlock => new ChooseAttacks(Actor(ctx), new ThisTurn()),
            G.CombatAction.Block when g.HowTheyBlock => new ChooseBlocks(Actor(ctx), new ThisTurn(ctx.TextOf(g)?.Contains("this combat") == true ? "Combat" : "Turn")),
            _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ChooseCombatants)),
        });
        // "Gains landwalk of the chosen type", "snow landwalk of the chosen type".
        Rule<G.ChosenTypeLandwalk>((g, ctx) => g.OfType == G.NamedTypeReference.ChosenType
            ? new KeywordInstance("Landwalk", Parameter: g.Snow ? "snow chosen type" : "chosen type")
            : new OpaqueNode(ctx.TextOf(g), nameof(G.ChosenTypeLandwalk)));
        // Suspend: "whenever a time counter is removed from this card while it's exiled".
        Rule<G.CounterRemovedWhileExiled>((g, ctx) => g.Kind.ToString() == "Time"
            ? new ObjectEvent(new Self(), ["TimeCounterRemovedWhileExiled"])
            : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.CounterRemovedWhileExiled)));
        Rule<G.OfferingReminder>((g, ctx) => new KeywordLine([new KeywordInstance("Offering", Parameter: PatternOf(g.Kind))]));
        // Rules of a keyword or an action, restated.
        Rule<G.ManaCostIncludesColor>((g, ctx) => null);
        Rule<G.VigilanceRule>((g, ctx) => null);
        Rule<G.MillRule>((g, ctx) => null);
        // "Those spells cost {r} less to cast if you paid life this way."
        Rule<G.PaidThisWay>((g, ctx) => g is { Paid: G.PaidResource.Life, Player: G.WhichPlayer.You }
            ? new OutcomeCondition(new PlayerSelector(PlayerKind.You), "Did")
            : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.PaidThisWay)));
        // "You may pay {u} to end this effect": the last step of the ability that made the effect (PaidToEnd).
        Rule<G.PayToEndEffect>((g, ctx) => new PayToEnd(new PayMana(g.Cost.Items.Select(SymbolText).ToList())));
        Rule<G.RevealFirstDraw>((g, ctx) => new StaticAbility(new RevealFirstDraw(Actor(ctx), YourTurnsOnly: g.Turns == G.FirstDrawTurns.EachOfYourTurns)));
        // "Look at the top four cards of your library, exile one face down": one of those.
        Rule<G.ExileFaceDown>((g, ctx) => g.Pick switch
        {
            G.FaceDownPick.One => new Exile(new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], With: [new Related(Relation.Among, new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")])))]), new Fixed(1)), Manner: "FaceDown"),
            _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ExileFaceDown)),
        });
        // "Whenever a spell you've cast is countered."
        Rule<G.SpellCounteredEvent>((g, ctx) => (ctx.TextOf(g) ?? "").Contains("you've cast", StringComparison.OrdinalIgnoreCase)
            ? new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("spell")], Controller: new Controlled(new PlayerSelector(PlayerKind.You)))), ["Countered"])
            : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.SpellCounteredEvent)));
        // "Can only attack alone."
        Rule<G.CanOnlyActAlone>((g, ctx) => g.Action == G.CombatAction.Attack
            ? new CombatRestriction(ctx.Subject ?? new Self(), ["Attack"], Modifiers: ["OnlyAlone"])
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CanOnlyActAlone)));
        // "Creatures banded with it": with the card itself, which is all it is said of.
        Rule<G.BandedWith>((g, ctx) => new Related(Relation.BandedWith, new Self()));
        // "Prevent half that damage, rounded down."
        Rule<G.PreventHalfThatDamage>((g, ctx) => new PreventDamage(new Scaled(new Special("ThatMuch"), "Half", g.Half.Rounded.ToString().Contains("Down") ? "Down" : "Up")));
        // "It's an enchantment. (It's not a creature.)", said of a card just returned: that and no longer what it was.
        Rule<G.ItIsNowType>((g, ctx) => new BecomesAspect(ctx.Subject ?? LowerAs<Selector>(g.It, ctx), [Kind(g.Kind)], Verb: "Is"));
        Rule<G.NotACreatureReminder>((g, ctx) => null);
        // "Exile this saga, then return it to the battlefield (front face up)."
        Rule<G.ExileThisThenReturn>((g, ctx) => new Sequence([new Exile(new Self()), new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)))]));
        Rule<G.ExileThenReturnFrontFace>((g, ctx) => new Sequence([new Exile(new Self()), new ChangeZone(new Self(), new ZoneRef(nameof(Zone.Battlefield)))]));
        // "If you both own and control this creature and a creature named midnight scavengers, exile them, then meld them into chittering host."
        Rule<G.MeldIfBoth>((g, ctx) =>
        {
            var into = ctx.TextOf(g.Meld) is { } said && said.IndexOf(" into ", StringComparison.OrdinalIgnoreCase) is > 0 and var at ? said[(at + 6)..].Trim() : null;
            if (into is null || Lower(g.Condition.Partner, ctx) is not Named named)
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.MeldIfBoth));
            var both = new Controlled(new PlayerSelector(PlayerKind.You), "BothOwnAndControl");
            var partner = new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(g.Condition.PartnerKind)], Controller: both, With: [named]));
            var you = new PlayerSelector(PlayerKind.You);
            return new Conditional(
                new And([
                    new Controls(you, new ObjectSelector(Quantifier.Any, new ObjectFilter(Controller: both, With: [new Related(Relation.Is, new Self())]))),
                    new Controls(you, partner)]),
                new Meld(partner, into));
        });
        // "Behold three elementals."
        Rule<G.CountedKinds>((g, ctx) => new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: TermsOf(g.Kind, ctx)), LowerAs<Quantity>(g.Count, ctx)));
        // "To activate abilities of creatures you control."
        Rule<G.AbilitiesOfGroup>((g, ctx) => LowerAs<Selector>(g.Group, ctx));
        // "Copy that spell for each other creature you control that the spell could target. Each copy targets a different one of those creatures."
        Rule<G.CopiesTargetDifferent>((g, ctx) => null);
        // "Except its name is {this}, it's legendary in addition to its other types, and it has hexproof and this ability."
        Rule<G.CopyRenamedRetypedGranted>((g, ctx) =>
        {
            var it = new Reference(null, "it");
            Effect granted = g.Granted.GetResolvedValue() switch
            {
                G.CopyHasKeywords has when KeywordsOf(has.Keywords, ctx, []) is var keywords =>
                    has.AndThisAbility ? new GrantAbility(it, new SameAbility(), OrNull(keywords))
                    : has.Keywords.GetResolvedValue() is G.ThisAbility ? new GrantAbility(it, new SameAbility())
                    : keywords.Count > 0 ? new Pump(it, Keywords: keywords) : null,
                var quoted => WithSubject(ctx, null, () =>
                {
                    var previous = ctx.Subject;
                    ctx.Subject = it;
                    try { return LowerAs<Effect>(quoted, ctx); }
                    finally { ctx.Subject = previous; }
                }) as Effect,
            };
            return g.Kind is { Legendary: true, Stats: null, Subtypes: null, Types: null } && granted is not null
                ? Seq(new KeepsName(), new BecomesAspect(it, [new Term("Legendary", nameof(G.Supertype))], InAddition: true), granted)
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CopyRenamedRetypedGranted));
        });
        // "Whenever you foretell a card", "if you would scry a number of cards": any, which the action says by itself.
        Rule<G.SomeCards>((g, ctx) => null);
        // "You may discard a card or pay {2}."
        Rule<G.CostOrPayMana>((g, ctx) => LowerAs<Effect>(g.Cost, ctx) switch
        {
            Optional { Effect: { } done, Chooser: var chooser } when done is not IOpaque => new Optional(new PayCost(new CostChoice([
                done is PayCost paid ? paid.Cost : new ActionCost(done), new PayMana(g.Mana.Items.Select(SymbolText).ToList())]), chooser), chooser),
            _ => Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.CostOrPayMana)),
        });
    }

    /// <summary>"For each other creature you control that the spell could target": the ones a copy each is made for.</summary>
    Selector ForEachOther(G.ForEachOtherTarget others, LoweringContext ctx)
    {
        if (others is null)
            return null;
        List<IrNode> other = [];
        var kinds = TermsOf(others.Kinds, ctx, other);
        // "For each other permanent or player the spell could target."
        if (others.Controller is null && kinds is [{ Value: "Permanent" }, { Value: "Player" }])
            return new Union([new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("Permanent")])), new PlayerSelector(PlayerKind.EachPlayer)], Connective.And);
        return new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: kinds, Controller: others.Controller is null ? null
            // "They control": whoever copies.
            : Lower(others.Controller, ctx) is Controlled { Player: Reference { Text: "they" } } theirs ? theirs with { Player = new PlayerSelector(PlayerKind.You) } : Lower(others.Controller, ctx) as Controlled));
    }

    static List<G.TextReplacement> Replacements(OneOfBase replacements) => replacements.GetResolvedValue() switch
    {
        G.TextReplacement one => [one],
        ManyOf<G.TextReplacement> several => [.. several.Items],
        _ => [],
    };

    /// <summary>
    /// An effect that says when it happens or how long it lasts, where what it is said of had already been read as a mode or a row of a die
    /// table ("• you draw three cards at the beginning of the next turn's upkeep", "20 | gain control of it until the end of your next turn"):
    /// the mode or row, with that effect.
    /// </summary>
    IrNode Around(object effect, LoweringContext ctx, Func<Effect, Effect> timed)
    {
        var node = Lower(effect, ctx);
        // "You get an emblem with "whenever a creature dies, return it … at the beginning of the next end step."": inside the quotation
        // still open there, so it is the quoted ability's effect that waits.
        if ((ctx.TextOf(effect) ?? "").Count(x => x == '"') % 2 == 1 && InQuotation(node, timed) is { } quoted)
            return quoted;
        return node switch
        {
            Mode { Effect: { } inner } mode => mode with { Effect = timed(inner) },
            DieResultRow { Effect: { } inner } row => row with { Effect = timed(inner) },
            _ => timed(Coerce<Effect>(node, effect, ctx)),
        };
    }

    /// <summary>The node with the effect of the last ability it quotes changed; null where it quotes none.</summary>
    static IrNode InQuotation(IrNode node, Func<Effect, Effect> timed)
    {
        Effect Inside(Effect effect) => InQuotation(effect, timed) as Effect;
        IReadOnlyList<Effect> Last(IReadOnlyList<Effect> steps) => steps is [.., var last] && Inside(last) is { } changed ? [.. steps.SkipLast(1), changed] : null;
        static Ability Quoted(Ability ability, Func<Effect, Effect> timed) => ability switch
        {
            TriggeredAbility { Effect: { } does } triggered => triggered with { Effect = timed(does) },
            ActivatedAbility { Effect: { } does } activated => activated with { Effect = timed(does) },
            _ => null,
        };
        return node switch
        {
            CreateEmblem { Ability: { } ability } emblem => Quoted(ability, timed) is { } made ? emblem with { Ability = made } : null,
            GrantAbility { Ability: { } ability } grant => Quoted(ability, timed) is { } made ? grant with { Ability = made } : null,
            LoyaltyAbility { Effect: { } does } loyalty => Inside(does) is { } made ? loyalty with { Effect = made } : null,
            TriggeredAbility { Effect: { } does } triggered => Inside(does) is { } made ? triggered with { Effect = made } : null,
            Optional { Effect: { } does } may => Inside(does) is { } made ? may with { Effect = made } : null,
            Sequence { Steps: { } steps } sequence => Last(steps) is { } made ? sequence with { Steps = made } : null,
            BecomeCopy { Exceptions: { } except } copy => Last(except) is { } made ? copy with { Exceptions = made } : null,
            _ => null,
        };
    }
}

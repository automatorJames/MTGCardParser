namespace MTGRulesIR.Lowering;

/// <summary>Quantities, durations, phases, conditions, costs and keywords: the values the frames and effects take.</summary>
public sealed partial class Lowerer
{
    void RegisterValues()
    {
        Rule<G.Quantity>((quantity, ctx) => QuantityOf(quantity));

        Rule<G.EffectDuration>((g, ctx) => DurationOf(Lower(g.Span, ctx)));

        Rule<G.UntilPhase>((g, ctx) =>
            new UntilPhase(new PhaseRef(g.Phase.ToString(), Whose: g.Next is null ? null : NextOf(g.Next.Value), Next: g.Next is not null)));

        Rule<G.ThisPeriod>((g, ctx) => new ThisTurn(g.Period.ToString()));

        Rule<G.WhileState>((g, ctx) => new While(LowerAs<Condition>(g.State, ctx)));

        Rule<G.ForAsLongAs>((g, ctx) =>
        {
            var conditions = LowerAllAs<Condition>(g.Conditions, ctx);
            return new While(conditions.Count == 1 ? conditions[0] : new And(conditions));
        });

        Rule<G.ControlCondition>((g, ctx) =>
            Alike(NobodyDoes(new Controls(LowerAs<Selector>(g.Controller, ctx), LowerAs<Selector>(g.Permanent, ctx), Connective: g.Connective.ToString()), ctx.TextOf(g))));

        Rule<G.UntilThisLeaves>((g, ctx) => new UntilThisLeaves());
        Rule<G.ForTheRestOfTheGame>((g, ctx) => new RestOfGame());

        Rule<G.AtOrUntilPlayerPhase>((g, ctx) =>
        {
            var phase = (PhaseRefOf(g.Step, ctx) ?? new PhaseRef(ctx.TextOf(g.Step))) with { Part = g.PhasePart.ToString() };
            return g.TemporalDisposition == G.TemporalDisposition.Until ? new UntilPhase(phase) : phase;
        });

        Rule<G.PlayersPhase>((g, ctx) =>
        {
            var whose = g.Whose?.GetResolvedValue();
            return new PhaseRef(g.Phase.ToString(), Whose: whose is null ? null : LowerAs<Selector>(whose, ctx), Next: whose is G.Whose possessive && possessive.ToString().Contains("Next"));
        });

        Rule<G.PhaseOnPlayersTurn>((g, ctx) => new PhaseRef(g.Phase.ToString(), Whose: LowerAs<Selector>(g.Whose, ctx)));
        Rule<G.PhaseOfPlayer>((g, ctx) => new PhaseRef(g.Phase.ToString(), Whose: LowerAs<Selector>(g.Player, ctx)));
        Rule<G.AtEndOfCombat>((g, ctx) => g.OnYourTurn ? new PhaseRef("CombatPhase", "End", _you) : new PhaseRef("EndOfCombatStep", "End"));

        Rule<G.CardCountCondition>((g, ctx) =>
        {
            var cards = LowerAs<Selector>(g.Cards, ctx);

            return g.Count?.GetResolvedValue() switch
            {
                null => new CountCondition(cards, Comparison.GreaterOrEqual, new Fixed(1)),
                // "In a single graveyard" (Swimmer in Nightmares): the fullest of them, not all together.
                G.AtLeastCount atLeast when ctx.TextOf(g)?.Contains("in a single graveyard", StringComparison.OrdinalIgnoreCase) == true =>
                    new CompareCount(new MostInCommon(cards, "Owner"), Comparison.GreaterOrEqual, LowerAs<Quantity>(atLeast.Count, ctx)),
                G.AtLeastCount atLeast => new CountCondition(cards, Comparison.GreaterOrEqual, LowerAs<Quantity>(atLeast.Count, ctx)),
                // "there are at least three zombie creature cards in your graveyard".
                G.AtLeastQuantity atLeast => new CountCondition(cards, Comparison.GreaterOrEqual, LowerAs<Quantity>(atLeast.Count, ctx)),
                G.NoneCount => new CountCondition(cards, Comparison.Equal, new Fixed(0)),
                G.FewerThanCount fewer => new CountCondition(cards, Comparison.Less, LowerAs<Quantity>(Property(fewer, "Count"), ctx)),
                var other => (Condition)Opaque(typeof(Condition), ctx.TextOf(g), other.GetType().Name),
            };
        });

        Rule<G.ControlsPermanent>((g, ctx) =>
            Alike(NobodyDoes(new Controls(LowerAs<Selector>(g.Controller, ctx), LowerAs<Selector>(g.Permanent, ctx), g.DoesNot, Tense: g.Tense.ToString()), ctx.TextOf(g))));

        Rule<G.Outcome>((g, ctx) =>
            Lower(g.Result, ctx) is Term term
                ? new OutcomeCondition(LowerAs<Selector>(g.Player, ctx), term.Value)
                : Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.Outcome)));

        Rule<G.IsOnBattlefield>((g, ctx) => new SelfOnBattlefield());

        Rule<G.BothStates>((g, ctx) => new And([LowerAs<Condition>(g.First, ctx), LowerAs<Condition>(g.Second, ctx)]));

        Rule<G.CardIsKind>((g, ctx) =>
        {
            List<IrNode> qualified = [];
            var kinds = TermsOf(g.Kind, ctx, qualified);
            qualified.AddRange(LowerAll(g.Chosen, ctx));
            var filter = new Filter();
            foreach (var node in qualified)
                filter.Add(node, ctx, g);
            return new IsKind(LowerAs<Selector>(g.Card, ctx), kinds, g.Card.GetResolvedValue() is G.ItIsnt, qualified.Count == 0 ? null : filter.ToFilter());
        });

        Rule<G.Cost>((g, ctx) =>
        {
            var value = g.GetResolvedValue();

            switch (value)
            {
                case G.ManaCost mana:
                    return new PayMana(mana.Items.Select(SymbolText).ToList());
                case G.TapSymbol symbol:
                    return symbol == G.TapSymbol.Tap ? new TapSelf() : new UntapSelf();
                case G.LifeQuantity life:
                    return new PayLife(QuantityOf(life.Quantity));
            }

            return Lower(value, ctx) switch
            {
                Effect effect => new ActionCost(effect),
                Cost cost => cost,
                Quantity amount when value is G.LifeEqualTo => new PayLife(amount),
                KeywordInstance keyword => new KeywordCost(keyword),
                IOpaque opaque => new OpaqueCost(opaque.Text, opaque.Glyph),
                null => null,
                var other => new OpaqueCost(ctx.TextOf(value), $"{value.GetType().Name}→{other.GetType().Name}"),
            };
        });

        Rule<G.TapSymbol>((symbol, ctx) => symbol == G.TapSymbol.Tap ? new TapSelf() : new UntapSelf());

        Rule<G.KeywordWithAmount>((g, ctx) => new KeywordInstance(g.Keyword.ToString(), QuantityOf(g.Amount), Parameter: g.Keyword == G.Keyword.Amass ? AmassedKind(ctx.TextOf(g)) : null));
        // "Devour food 3": devour sacrificing that kind rather than creatures (KeywordAbilities Devour reads the parameter).
        Rule<G.DevourKind>((g, ctx) => new KeywordInstance(nameof(G.Keyword.Devour), QuantityOf(g.Amount), Parameter: g.Devoured.ToString()));

        Rule<G.KeywordWithCost>((g, ctx) =>
            new KeywordInstance(g.Keyword.ToString(), Cost: new PayMana(g.Cost.Items.Select(SymbolText).ToList()),
                Parameter: g.AndOr is not null ? ctx.TextOf(g.AndOr) : g.Keyword == G.Keyword.Typecycling ? CycledType(ctx.TextOf(g))
                    // "Splice onto instant or sorcery {2}{u}"; onto arcane, where nothing else is said.
                    : g.Keyword == G.Keyword.Splice && ctx.TextOf(g)?.Contains("instant or sorcery", StringComparison.OrdinalIgnoreCase) == true ? "instant or sorcery" : null));

        Rule<G.Protection>((g, ctx) =>
            // ("From the last chosen color" is from the chosen color: a later choice takes the earlier one's place.)
            new KeywordInstance(g.Kind.ToString(), Parameter: string.Join(" ", new object[] { g.From, g.AndFrom }.Where(x => x is not null).Select(ctx.TextOf)).Replace("the last chosen ", "the chosen ")));

        Rule<G.CombatEncounter>((g, ctx) =>
            new CombatEncounterEvent(null, g.Encounter.ToString(), LowerAs<Selector>(g.Other, ctx)));
    }

    /// <summary>"Amass orcs 2": the kind the army is also (KeywordActions reads it; with none it's a zombie).</summary>
    static string AmassedKind(string text) =>
        System.Text.RegularExpressions.Regex.Match(text ?? "", @"\bamass(?:es)?\s+(orcs|zombies|goblins)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } match
            ? char.ToUpperInvariant(match.Groups[1].Value[0]) + match.Groups[1].Value[1..].ToLowerInvariant()
            : null;

    /// <summary>The type a typecycling keyword searches for: "basic land" in "basic landcycling {1}", "sliver" in "slivercycling {3}".</summary>
    static string CycledType(string text) =>
        System.Text.RegularExpressions.Regex.Match(text ?? "", @"^\s*(.*?)\s*cycling", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } match && match.Groups[1].Value.Length > 0
            ? match.Groups[1].Value.ToLowerInvariant()
            : null;

    static Selector NextOf(G.NextPhaseOf next) =>
        next switch
        {
            G.NextPhaseOf.YourNext => new PlayerSelector(PlayerKind.You),
            G.NextPhaseOf.ItsControllersNext => new PlayerSelector(PlayerKind.ControllerOf, new Reference(null, "its")),
            _ => new PlayerSelector(PlayerKind.ThatPlayer),
        };

    /// <summary>"As long as no opponent controls a creature" (Vexing Beetle): not one of them does, where "no opponent" had been nobody, who controls nothing.</summary>
    static Controls NobodyDoes(Controls controls, string text) =>
        controls.Player is not PlayerSelector { Kind: PlayerKind.NoPlayer } ? controls
        : controls with { Player = new PlayerSelector(text?.Contains("no opponent", StringComparison.OrdinalIgnoreCase) == true ? PlayerKind.AnyOpponent : PlayerKind.AnyPlayer), Negated = !controls.Negated };

    /// <summary>"You control three or more creatures that share a creature type": the most of them that have one in common.</summary>
    static Condition Alike(Controls controls)
    {
        if (controls is not { Tense: null or "Controls", Player: { } player, Objects: ObjectSelector { Count: Bound { Comparison: Comparison.GreaterOrEqual, Value: { } least }, Filter: { With: { } with } filter } }
            || with.OfType<ShareAspect>().FirstOrDefault() is not { } share)
            return controls;
        var others = with.Where(x => x != share).ToList();
        var most = new CompareCount(
            new MostInCommon(new ObjectSelector(Quantifier.All, filter with { With = others.Count == 0 ? null : others, Controller = new Controlled(player, "Control") }), share.Aspect),
            Comparison.GreaterOrEqual,
            least);
        return controls.Negated != (controls.Connective == nameof(G.ConditionConnective.Unless)) ? new Not(most) : most;
    }
}

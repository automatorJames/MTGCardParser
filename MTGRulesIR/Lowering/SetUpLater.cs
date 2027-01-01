using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "When …" or "whenever …" as a sentence of its own that an effect sets up, and not an ability the card has: "exile the top card of
/// your library. You may play that card this turn. When you play a card this way, …" (Fires of Mount Doom), "choose target creature an
/// opponent controls. Whenever you attack this turn, …" (Jaya, Fiery Negotiator). It is joined to the ability before it as a delayed trigger, one that lasts the turn or the combat where it says
/// "whenever"; what it calls "that card" or "those creatures" is what that ability is about.
/// </summary>
public static class SetUpLater
{
    /// <summary>
    /// How "you next attack this turn" and "you attack this turn" are told apart (<see cref="PlayerEvent.Timing"/>): the first is kept, and is
    /// gone with the turn if nothing attacks in it (All-Out Assault); the second is said by how long the trigger lasts.
    /// </summary>
    public const string Next = "NextThisTurn", Each = "EachThisTurn";

    /// <summary><paramref name="merge"/> is whether abilities may be joined.</summary>
    public static List<Ability> Restore(List<Ability> abilities, bool merge)
    {
        if (!merge)
            return abilities;
        var result = new List<Ability>();
        foreach (var ability in abilities)
        {
            if (ability is not TriggeredAbility { If: null, Trigger: { } trigger, Effect: { } effect } || !(SetsUp(trigger) || OfTheTurn(trigger, result.LastOrDefault()) || OfWhatItTook(trigger, effect, result.LastOrDefault())))
                result.Add(ability);
            else if (result.Count > 0 && Joined(result[^1], trigger, effect) is { } joined)
                result[^1] = joined;
            else
                result.Add(new SpellAbility(new Delayed(trigger, effect)));
        }
        return result.Select(ability => (Ability)SelfReferenceRepair.Rewrite(Bound(ability), Lasts)).ToList();
    }

    static bool SetsUp(Event trigger) => trigger switch
    {
        PlayerEvent { Timing: Next or Each } => true,
        ObjectEvent { Subject: Reference { Binding: null, Text: "those creatures" or "that card" or "that equipment" } } => true,
        ObjectEvent { Events: ["BecomesUntapped", "ControlLost"] } => true,
        _ => false,
    };

    /// <summary>"{2}: This creature fights … When this creature dies this turn, return it …" (Golden Guardian): not whenever it dies. (What is said of "that creature", and what a spell sets up, the engine joins by itself.)</summary>
    static bool OfTheTurn(Event trigger, Ability before) =>
        trigger is ObjectEvent { Only: "ThisTurn", Subject: Self or ObjectSelector { Quantifier: Quantifier.Any } }
        && before is (ActivatedAbility or TriggeredAbility or LoyaltyAbility or ChapterAbility or LabeledAbility);

    /// <summary>"Gain control of target creature for as long as …. When Merieke leaves the battlefield or becomes untapped, destroy that creature" (Merieke Ri Berit): the one that activation took, whatever a later one takes.</summary>
    static bool OfWhatItTook(Event trigger, Effect effect, Ability before) =>
        trigger is ObjectEvent { Subject: Self, Events: ["LeavesTheBattlefield", "BecomesUntapped"] }
        && before is ActivatedAbility { Effect: GainControl { Objects: ObjectSelector { Quantifier: Quantifier.Target, Binding: { } taken } } }
        && NodeWalker.Nodes(effect).Any(x => x is Reference { Binding: { } said } && said == taken);

    /// <summary>The ability before with the trigger set up as its last step; null where it has no effect to set it up.</summary>
    static Ability Joined(Ability before, Event trigger, Effect effect)
    {
        var (named, bound) = Named(before);
        IrNode Bind(IrNode node) => named is not null && node is Reference { Binding: null, Text: "those creatures" or "that creature" or "that card" or "that equipment" } said ? said with { Binding = named } : node;
        var set = (Effect)SelfReferenceRepair.Rewrite(new Delayed(trigger, effect), Bind);
        Effect Then(Effect first) => new Sequence([.. first is Sequence { Steps: var steps } ? steps : [first], set]);
        return bound switch
        {
            SpellAbility { Effect: { } done } own => own with { Effect = Then(done) },
            EffectLine { Effect: { } done } own => own with { Effect = Then(done) },
            ActivatedAbility { Effect: { } done } own => own with { Effect = Then(done) },
            LoyaltyAbility { Effect: { } done } own => own with { Effect = Then(done) },
            ChapterAbility { Effect: { } done } own => own with { Effect = Then(done) },
            TriggeredAbility { Effect: { } done } own => own with { Effect = Then(done) },
            LabeledAbility { Ability: { } inner } labeled when Joined(inner, trigger, effect) is { } joined => labeled with { Ability = joined },
            _ => null,
        };
    }

    /// <summary>"Choose up to two target creatures. Until your next turn, whenever either of those creatures …": those chosen.</summary>
    static Ability Bound(Ability ability)
    {
        static bool Unbound(IrNode node) => node is Delayed { When: ObjectEvent { Subject: Reference { Binding: null, Text: "those creatures" } } };
        if (!NodeWalker.Nodes(ability).Any(Unbound) || Named(ability) is not { Binding: { } named } about)
            return ability;
        return (Ability)SelfReferenceRepair.Rewrite(about.Ability, node => node is Delayed { When: ObjectEvent { Subject: Reference said } when } delayed && Unbound(node)
            ? delayed with { When = when with { Subject = said with { Binding = named } } } : node);
    }

    /// <summary>What an ability is about, by the binding it has or is given: what it chose, exiled or put onto the battlefield last, else what it triggered on.</summary>
    static (string Binding, Ability Ability) Named(Ability ability)
    {
        ObjectSelector about = null;
        foreach (var node in NodeWalker.Nodes(ability))
            about = node switch
            {
                TriggeredAbility { Trigger: PlayerAction { What: ObjectSelector attackers } } => attackers,
                ChooseEffect { From: [ObjectSelector chosen, ..] } => chosen,
                Exile { Objects: ObjectSelector { Quantifier: not Quantifier.Those } exiled } => exiled,
                ChangeZone { Objects: ObjectSelector { Quantifier: not Quantifier.Those } moved, To.Zone: "Battlefield" } => moved,
                _ => about,
            };
        if (about is null || about.Binding is not null)
            return (about?.Binding, ability);
        return ("#setup", (Ability)SelfReferenceRepair.Rewrite(ability, node => ReferenceEquals(node, about) ? about with { Binding = "#setup" } : node));
    }

    /// <summary>A trigger for the turn or the combat as one that lasts it, with the steps after it that go on about what it did.</summary>
    static IrNode Lasts(IrNode node)
    {
        switch (node)
        {
            case Delayed { When: PlayerEvent { Timing: Each } each } always:
                return new Lasting(always with { When = each with { Timing = null } }, new ThisTurn());
            case Delayed { When: ObjectEvent { Only: "ThisCombat", Subject: Reference } when } always:
                return new Lasting(always with { When = when with { Only = null } }, new UntilPhase(new PhaseRef("EndOfCombat")));
            // "Create two tokens that are tapped and attacking. Sacrifice them at the beginning of the next end step": those it made.
            case Sequence { Steps: { } steps } sequence:
            {
                var kept = new List<Effect>();
                foreach (var step in steps)
                    if (step is Delayed { When: PhaseEvent, Effect: Sacrifice { Objects: Reference { Binding: null } } gone } after
                        && kept.LastOrDefault() is Lasting { Effect: Delayed { When: PlayerEvent, Effect: CreateTokens made } set } lasting)
                        kept[^1] = lasting with { Effect = set with { Effect = new Sequence([made, after with { Effect = gone with { Objects = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Token", "ObjectKind")])) } }]) } };
                    else
                        kept.Add(step);
                return kept.Count == steps.Count ? node : kept is [var only] ? only : sequence with { Steps = kept };
            }
            default:
                return node;
        }
    }
}

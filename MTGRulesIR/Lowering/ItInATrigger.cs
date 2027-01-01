using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What "it" is in a triggered ability where the words between had led it astray.
/// "Whenever this creature attacks, you may sacrifice a Blood token. If you do, it gets +2/+2" (Bloodcrazed Socialite): this creature, and not the
/// token, which is gone. "Whenever a creature card is put into an opponent's graveyard from anywhere, you may pay life equal to its mana value. If
/// you do, put it onto the battlefield" (Lorcan, Warlock Collector): that card, and not the permanent whose ability it is. "Put a flood counter on
/// target land. It's an island in addition to its other types for as long as it has a flood counter on it" (Eluge, the Shoreless Sea): the land.
/// </summary>
public static class ItInATrigger
{
    const string Buried = "#buried";

    public static List<Ability> Restore(List<Ability> abilities) => abilities.Select(ability => ability switch
    {
        TriggeredAbility { Trigger: ObjectEvent { Subject: Self }, Effect: Sequence { Steps: [Optional { Effect: Sacrifice { Objects: ObjectSelector { Binding: { } given } } }, Conditional { If: OutcomeCondition { Result: "Did" } } did, ..] steps } sequence } triggered =>
            triggered with { Effect = sequence with { Steps = [steps[0], (Effect)SelfReferenceRepair.Rewrite(did, node => node is Pump { Objects: Reference { Text: "it", Binding: { } named } } pump && named == given ? pump with { Objects = new Self() } : node), .. steps.Skip(2)] } },
        TriggeredAbility { Trigger: ObjectEvent { Events: ["PutIntoAnOpponentsGraveyardFromAnywhere"], Subject: ObjectSelector { Binding: null } card } buried, Effect: { } effect } triggered when NodeWalker.Nodes(effect).Any(Unnamed) =>
            triggered with { Trigger = buried with { Subject = card with { Binding = Buried } }, Effect = (Effect)SelfReferenceRepair.Rewrite(effect, node => Unnamed(node) ? (Reference)node with { Binding = Buried } : node) },
        TriggeredAbility { Effect: Sequence { Steps: var steps } sequence } triggered when steps.Any(Marked) =>
            triggered with { Effect = sequence with { Steps = [.. steps.Select(x => Marked(x) && x is BecomesAspect { Duration: While { Condition: HasCountersCondition { Holder: Reference holder } } } kind ? kind with { Objects = holder } : x)] } },
        _ => ability,
    }).ToList();

    /// <summary>"It's an island for as long as it has a flood counter on it": one thing, which the second "it" knew and the first didn't.</summary>
    static bool Marked(Effect step) => step is BecomesAspect { Objects: { } it, Duration: While { Condition: HasCountersCondition { Holder: Reference { Binding: not null } } } } && Unnamed(it);

    static bool Unnamed(IrNode node) => node is Reference { Binding: null, Antecedent: null, Text: "it" or "its" or "it's" };
}

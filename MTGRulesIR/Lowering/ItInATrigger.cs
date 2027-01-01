using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// What "it" is in a triggered ability where the words between had led it astray.
/// "Whenever this creature attacks, you may sacrifice a Blood token. If you do, it gets +2/+2" (Bloodcrazed Socialite): this creature, and not the
/// token, which is gone. "Whenever a creature card is put into an opponent's graveyard from anywhere, you may pay life equal to its mana value. If
/// you do, put it onto the battlefield" (Lorcan, Warlock Collector): that card, and not the permanent whose ability it is.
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
        _ => ability,
    }).ToList();

    static bool Unnamed(IrNode node) => node is Reference { Binding: null, Antecedent: null, Text: "it" or "its" or "it's" };
}

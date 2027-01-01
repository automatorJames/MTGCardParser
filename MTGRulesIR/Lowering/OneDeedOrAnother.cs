using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Tap all untapped creatures that share a creature type with it or untap all tapped creatures that share a creature type with it" (Faces of
/// the Past), "put a charge counter on this artifact or remove one from it" (Jinxed Choker, Plague Boiler): an instruction to do one or the
/// other, not a price of which one part is paid. ("You may discard a card or pay {2}" is a price, and optional.)
/// </summary>
public static class OneDeedOrAnother
{
    public static List<Ability> Restore(List<Ability> abilities) => abilities.Select(ability => ability switch
    {
        TriggeredAbility { Effect: PayCost { Cost: CostChoice choice } } triggered when Deeds(choice) is { } deeds => triggered with { Effect = deeds },
        ActivatedAbility { Effect: PayCost { Cost: CostChoice choice } } activated when Deeds(choice) is { } deeds => activated with { Effect = deeds },
        SpellAbility { Effect: PayCost { Cost: CostChoice choice } } spell when Deeds(choice) is { } deeds => spell with { Effect = deeds },
        _ => ability,
    }).ToList();

    static ChoiceOf Deeds(CostChoice choice) =>
        choice.Options.All(x => x is ActionCost { Action: not PayCost }) ? new ChoiceOf([.. choice.Options.Cast<ActionCost>().Select(x => x.Action)]) : null;
}

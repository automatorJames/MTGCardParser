namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zariel, Archduke of Avernus, held whole with what it means.</summary>
/// <exampledoc>Zariel, Archduke of Avernus</exampledoc>
[WholeLine]
public class ZarielArchdukeOfAvernusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−6]: you get an emblem with \"at the end of the first combat phase on your turn, untap target creature you control. after this phase, there is an additional combat phase"];

    // First combat phase by ItsPhase.First.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -6,
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("CombatPhase", "End", You)),
                Steps(
                    new Ir.Untap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: YouControl),
                            Binding: "#1")),
                    new Ir.AdditionalPhase("CombatPhase", "AfterThisPhase", "One")),
                new Ir.ItsPhase(new("CombatPhase"), First: true))));
}

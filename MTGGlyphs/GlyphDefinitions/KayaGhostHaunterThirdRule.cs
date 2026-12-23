namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kaya, Ghost Haunter, held whole with what it means.</summary>
/// <exampledoc>Kaya, Ghost Haunter</exampledoc>
[Fallback]
public class KayaGhostHaunterThirdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−2]: you get an emblem with, \"at the beginning of your upkeep, gain control of target haunted creature for as long as it remains haunted"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -2,
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                new Ir.GainControl(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], [new("Haunted", Vocabulary: "PermanentDesignation")]),
                        Binding: "#1"),
                    new Ir.While(
                        new Ir.ObjectIs(new Ir.Reference("#1", "it"), [new("Haunted", "PermanentDesignation")], Tense: "Is"))))));
}

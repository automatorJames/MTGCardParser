namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Vodalian War Machine, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vodalian War Machine</exampledoc>
[Dependent]
public class VodalianWarMachineEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy all merfolk tapped this turn to pay for its abilities"];

    // Destroy the merfolk its abilities' costs tapped this turn.
    public Ir.IrNode Means => new Ir.Destroy(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new([CreatureType.Merfolk], [new("PaidForItsAbilitiesThisTurn", Vocabulary: "History")])));
}

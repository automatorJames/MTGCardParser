namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sanctifier en-Vec, held whole with what it means.</summary>
/// <exampledoc>Sanctifier en-Vec</exampledoc>
[Fallback]
public class SanctifierEnVecSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a black or red permanent, spell, or card not on the battlefield would be put into a graveyard, exile it instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([ManaColor.Black, ManaColor.Red])]),
                    Binding: "#1"),
                ["IsPutIntoAGraveyardFromAnywhere"]),
            new Ir.Exile(new Ir.Reference("#1", "it"))));
}

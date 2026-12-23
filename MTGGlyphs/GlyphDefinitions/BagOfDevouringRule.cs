namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bag of Devouring, held whole with what it means.</summary>
/// <exampledoc>Bag of Devouring</exampledoc>
[Fallback]
public class BagOfDevouringRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return up to x cards from among cards exiled with this artifact to their owners' hands, where x is the result"];

    // Up to the result of the cards exiled with it.
    public Ir.IrNode Means => new Ir.LetVariable(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                new Ir.Variable("X"),
                true),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")))),
        "X",
        new Ir.Special("LastDieRoll"));
}

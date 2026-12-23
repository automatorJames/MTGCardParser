namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Danse Macabre, held whole with what it means.</summary>
/// <exampledoc>Danse Macabre</exampledoc>
[Fallback]
public class DanseMacabreRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["15+ | return up to two creature cards put into graveyards this way to the battlefield under your control"];

    public Ir.IrNode Means => new Ir.DieResultRow(
        15,
        9999,
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [CardType.Creature, new("PutThereThisWay", Vocabulary: "AffectedThisWay")]),
                2,
                true),
            new("Battlefield"),
            UnderControlOf: You));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lethal Throwdown, held whole with what it means.</summary>
/// <exampledoc>Lethal Throwdown</exampledoc>
[WholeLine]
public class LethalThrowdownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target creature or planeswalker. if the modified creature was sacrificed, draw a card"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, CardType.Planeswalker]), Binding: "#3")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [PermanentDesignation.Modified])),
                    "Sacrificed"),
                new Ir.Draw(You, 1))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Curator's Ward, held whole with what it means.</summary>
/// <exampledoc>Curator's Ward</exampledoc>
[WholeLine]
public class CuratorsWardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when enchanted permanent leaves the battlefield, if it was historic, draw two cards. (artifacts, legendaries, and sagas are historic"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Permanent], [AttachedBy.Enchanted])),
            ["LeavesTheBattlefield"]),
        new Ir.Draw(You, 2),
        new Ir.IsKind(new Ir.Reference(null, "it was"), [CardGroup.Historic]));
}

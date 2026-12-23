namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Parnesse, the Subtle Brush, held whole with what it means.</summary>
/// <exampledoc>Parnesse, the Subtle Brush</exampledoc>
[WholeLine]
public class ParnesseTheSubtleBrushLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you copy a spell, up to one target opponent may also copy that spell. they may choose new targets for that copy"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])), CopyOnly: true),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            NewTargets: true,
            Controller: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
            Optional: true));
}

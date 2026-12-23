namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Twinning Staff, held whole with what it means.</summary>
/// <exampledoc>Twinning Staff</exampledoc>
[WholeLine]
public class TwinningStaffLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would copy a spell one or more times, instead copy it that many times plus an additional time. you may choose new targets for the additional copy"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])))),
            new Ir.Instead(
                new Ir.CopySpell(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])),
                    new Ir.Adjusted(new Ir.Special("ThatMany"), Adjustment: 1),
                    true))));
}

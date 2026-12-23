namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zurgo, Thunder's Decree, held whole with what it means.</summary>
/// <exampledoc>Zurgo, Thunder's Decree</exampledoc>
[WholeLine]
public class ZurgoThundersDecreeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your end step, warrior tokens you control have \"this token can't be sacrificed"];

    // During your end step, Warrior tokens you control can't be sacrificed.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Warrior], [TokenWord.Token], YouControl)),
            ["BeSacrificed"]),
        new Ir.ItsPhase(new("EndStep", Whose: You)));
}

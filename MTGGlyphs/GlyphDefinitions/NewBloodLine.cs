namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of New Blood, held whole with what it means.</summary>
/// <exampledoc>New Blood</exampledoc>
[WholeLine]
public class NewBloodLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target creature. change the text of that creature by replacing all instances of one creature type with vampire"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(You, new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.ChangeText(new Ir.Reference("#1", "that creature"), ["CreatureType"], To: "Vampire")));
}

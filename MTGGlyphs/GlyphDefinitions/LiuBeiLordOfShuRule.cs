namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Liu Bei, Lord of Shu, held whole with what it means.</summary>
/// <exampledoc>Liu Bei, Lord of Shu</exampledoc>
[Fallback]
public class LiuBeiLordOfShuRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["liu bei gets +2/+2 as long as you control a permanent named guan yu, sainted warrior or a permanent named zhang fei, fierce warrior"];

    // The commas inside the two names split the sentence for the grammar.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, 2, 2),
        new Ir.Or(
            [
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], With: [new Ir.Named("guan yu, sainted warrior")]))),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], With: [new Ir.Named("zhang fei, fierce warrior")])))]));
}

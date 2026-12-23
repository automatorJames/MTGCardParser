namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Denry Klin, Editor in Chief, held whole with what it means.</summary>
/// <exampledoc>Denry Klin, Editor in Chief</exampledoc>
[Fallback]
public class DenryKlinEditorInChiefRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["denry klin enters with your choice of a +1/+1, first strike, or vigilance counter on it"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            With: [
                new Ir.ChoiceOf(
                    [
                        new Ir.PutCounters(null, new("+1/+1", 1)),
                        new Ir.PutCounters(null, new("first strike", 1)),
                        new Ir.PutCounters(null, new("vigilance", 1))])]));
}

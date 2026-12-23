namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Officious Interrogation, held whole with what it means.</summary>
/// <exampledoc>Officious Interrogation</exampledoc>
[WholeLine]
public class OfficiousInterrogationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of target players. investigate x times, where x is the total number of creatures those players control"];

    // 'any number of target players' written as a target player.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([PlayerIdentity.Player]),
                        new Ir.Special("AnyNumber"),
                        Binding: "#1")]),
            new Ir.ForEachOf(
                new Ir.KeywordAction([new("Investigate")]),
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(new Ir.Reference("#1", "those players"))))))));
}

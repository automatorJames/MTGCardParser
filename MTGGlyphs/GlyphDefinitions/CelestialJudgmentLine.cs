namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Celestial Judgment, held whole with what it means.</summary>
/// <exampledoc>Celestial Judgment</exampledoc>
[WholeLine]
public class CelestialJudgmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each different power among creatures on the battlefield, choose a creature with that power. destroy each creature not chosen this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseForEach(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])), Characteristic: "Power"),
            new Ir.Destroy(new Ir.Reference("#unchosen", "each creature not chosen this way"))));
}

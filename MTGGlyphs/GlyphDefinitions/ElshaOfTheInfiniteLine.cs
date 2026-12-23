namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Elsha of the Infinite, held whole with what it means.</summary>
/// <exampledoc>Elsha of the Infinite</exampledoc>
[WholeLine]
public class ElshaOfTheInfiniteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast noncreature spells from the top of your library. if you cast a spell this way, you may cast it as though it had flash"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)])))],
                    new("Library", You, "Top"))),
            new Ir.StaticAbility(
                new Ir.CastAsThoughFlash(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], [Not(CardType.Creature)], With: [new Ir.CastFrom(new("Library", You, "Top"))]))))]);
}

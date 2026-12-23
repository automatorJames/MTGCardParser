namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Winter Blast, held whole with what it means.</summary>
/// <exampledoc>Winter Blast</exampledoc>
[WholeLine]
public class WinterBlastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap x target creatures. ", Nib.This, " deals 2 damage to each of those creatures with flying"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Tap(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Variable("X"), Binding: "#1")),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        2,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Each,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.HasKeywords(["Flying"]),
                                    new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those creatures", "creature"))])))])));
}

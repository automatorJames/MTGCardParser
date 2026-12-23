namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Showstopping Surprise, held whole with what it means.</summary>
/// <exampledoc>Showstopping Surprise</exampledoc>
[WholeLine]
public class ShowstoppingSurpriseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature you control. turn it face up if it's face down. then it deals damage equal to its power to each other creature"];

    // Turn target creature you control face up. it deals damage equal to its power to each other creature.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.TurnFace(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    "FaceUp")),
            new Ir.SpellAbility(
                new Ir.DealDamage(
                    new Ir.Reference("#1", "it", "creature"),
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "its", "creature"), "Power"),
                            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature]), Other: true, Binding: "#2"))]))]);
}

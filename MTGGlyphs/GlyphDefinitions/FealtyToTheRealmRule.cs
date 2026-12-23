namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fealty to the Realm, held whole with what it means.</summary>
/// <exampledoc>Fealty to the Realm</exampledoc>
[Fallback]
public class FealtyToTheRealmRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the monarch controls enchanted creature"];

    // Whoever is the monarch now.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GainControl(
            Player(Ir.PlayerKind.Monarch),
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]))));
}

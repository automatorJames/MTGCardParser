namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Spy Kit, held whole with what it means.</summary>
/// <exampledoc>Spy Kit</exampledoc>
[Fallback]
public class SpyKitRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +1/+1 and has all names of nonlegendary creature cards in addition to its name"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])), 1, 1)),
            new Ir.StaticAbility(
                new Ir.NameGiven(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                    true))]);
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jace, Mirror Mage, held whole with what it means.</summary>
/// <exampledoc>Jace, Mirror Mage</exampledoc>
[WholeLine]
public class JaceMirrorMageLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when jace enters, if jace was kicked, create a token that's a copy of jace, except it's not legendary and its starting loyalty is 1"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                ThisCard,
                Exceptions: [
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], Negated: true),
                    new Ir.SetStats(new Ir.Reference(null, "it"), "Loyalty", 1)]),
            1),
        new Ir.WasCastWith(ThisCard, "Kicked"));
}

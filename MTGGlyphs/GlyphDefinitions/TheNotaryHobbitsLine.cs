namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Notary Hobbits, held whole with what it means.</summary>
/// <exampledoc>The Notary Hobbits</exampledoc>
[WholeLine]
public class TheNotaryHobbitsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enter, if they're not a token, create two tokens that are copies of them, except the tokens aren't legendary"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.CreateTokens(
            new Ir.TokenCopy(
                ThisCard,
                Exceptions: [new Ir.BecomesAspect(new Ir.Reference(null, "the tokens"), [Supertype.Legendary], Negated: true)]),
            2),
        new Ir.ObjectIs(ThisCard, [TokenWord.Token], true, "Is"));
}

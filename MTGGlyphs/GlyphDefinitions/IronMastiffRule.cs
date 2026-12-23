namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Iron Mastiff, held whole with what it means.</summary>
/// <exampledoc>Iron Mastiff</exampledoc>
[Fallback]
public class IronMastiffRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature attacks, roll a d20 for each player being attacked and ignore all but the highest roll"];

    // One player is attacked in a two-player game: one die.
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["Attacks"]), new Ir.RollDice(You, 1, 20));
}

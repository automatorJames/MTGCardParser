namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arden Angel, held whole with what it means.</summary>
/// <exampledoc>Arden Angel</exampledoc>
[WholeLine]
public class ArdenAngelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if ", Nib.This, " is in your graveyard, roll a four-sided die. if the result is 1, return ", Nib.This, " from your graveyard to the battlefield"];

    // Firemane Angel's in-graveyard upkeep trigger; a d4 roll, returning itself on a 1.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.RollDice(You, 1, 4),
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.Special("LastDieRoll"), Ir.Comparison.Equal, 1),
                new Ir.ChangeZone(ThisCard, new("Battlefield")))),
        new Ir.IsInZone(ThisCard, new("Graveyard", You)));
}

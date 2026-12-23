namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Estinien Varlineau, held whole with what it means.</summary>
/// <exampledoc>Estinien Varlineau</exampledoc>
[Fallback]
public class EstinienVarlineauRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your second main phase, you draw x cards and lose x life, where x is the number of your opponents who were dealt combat damage by ", Nib.This, " or a dragon this turn"];

    // One opponent, so x is 1 or 0.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("SecondMainPhase", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Or(
                [
                    new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAnOpponent"]), "ThisTurn"),
                    new Ir.Happened(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Dragon])),
                            ["DealsCombatDamageToAnOpponent"]),
                        "ThisTurn")]),
            Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1))));
}

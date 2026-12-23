namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rasaad yn Bashir, held whole with what it means.</summary>
/// <exampledoc>Rasaad yn Bashir</exampledoc>
[Fallback]
public class RasaadYnBashirRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " attacks, if you have the initiative, double the toughness of each creature you control until end of turn"];

    // As God-Eternal Rhonas.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.DoubleStats(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], Controller: YouControl)),
            "Toughness",
            new Ir.UntilPhase(new("EndOfTurn"))),
        new Ir.HasDesignation(You, "Initiative"));
}

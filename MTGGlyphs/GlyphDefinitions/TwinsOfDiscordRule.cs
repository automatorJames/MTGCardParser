namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Twins of Discord, held whole with what it means.</summary>
/// <exampledoc>Twins of Discord</exampledoc>
[Fallback]
public class TwinsOfDiscordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures with mana value of that quality can't block this turn"];

    // As Thanos chooses.
    public Ir.IrNode Means => new Ir.CombatRestriction(
        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenQuality")])),
        ["Block"],
        Duration: new Ir.ThisTurn());
}

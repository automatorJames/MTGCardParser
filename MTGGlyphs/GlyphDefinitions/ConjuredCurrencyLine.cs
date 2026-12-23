namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Conjured Currency, held whole with what it means.</summary>
/// <exampledoc>Conjured Currency</exampledoc>
[WholeLine]
public class ConjuredCurrencyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you may exchange control of this enchantment and target permanent you neither own nor control"];

    // "nor own" is not expressed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Optional(
            new Ir.ExchangeControl(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Permanent], Controller: new(You, Negated: true), With: [new Ir.OwnedByController()]),
                        Binding: "#1")]),
            You));
}

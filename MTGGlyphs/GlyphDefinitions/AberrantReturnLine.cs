namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aberrant Return, held whole with what it means.</summary>
/// <exampledoc>Aberrant Return</exampledoc>
[WholeLine]
public class AberrantReturnLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put one, two, or three target creature cards from graveyards onto the battlefield under your control. each of them enters with an additional -1/-1 counter on it"];

    // Each with its counter.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")),
                new Ir.Special("OneTwoOrThree")),
            new("Battlefield"),
            UnderControlOf: You,
            With: [new Ir.PutCounters(new Ir.Reference(null, "it"), new("-1/-1", 1, true))]));
}

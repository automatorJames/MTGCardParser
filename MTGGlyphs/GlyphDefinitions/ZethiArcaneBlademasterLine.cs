namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zethi, Arcane Blademaster, held whole with what it means.</summary>
/// <exampledoc>Zethi, Arcane Blademaster</exampledoc>
[WholeLine]
public class ZethiArcaneBlademasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, exile up to x target instant cards from your graveyard, where x is the number of times zethi was kicked. put a kick counter on each of them"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.LetVariable(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Instant], Zone: new("Graveyard", You)),
                    new Ir.Variable("X"),
                    true),
                WithCounters: new("kick", 1)),
            "X",
            new Ir.Special("TimesKicked")));
}

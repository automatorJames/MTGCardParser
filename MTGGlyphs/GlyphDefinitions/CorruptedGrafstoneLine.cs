namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Corrupted Grafstone, held whole with what it means.</summary>
/// <exampledoc>Corrupted Grafstone</exampledoc>
[WholeLine]
public class CorruptedGrafstoneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose a color of a card in your graveyard. add one mana of that color"];

    // The color need not be among your graveyard's cards.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AddMana(
            [
                new Ir.ManaChoice(
                    1,
                    "AnyColorAmong",
                    Producer: new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))))]));
}

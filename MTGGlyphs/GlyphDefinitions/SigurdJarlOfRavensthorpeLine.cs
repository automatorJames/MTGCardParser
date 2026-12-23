namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sigurd, Jarl of Ravensthorpe, held whole with what it means.</summary>
/// <exampledoc>Sigurd, Jarl of Ravensthorpe</exampledoc>
[WholeLine]
public class SigurdJarlOfRavensthorpeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["boast — {1}: put a lore counter on target saga you control or remove one from it. (activate only if this creature attacked this turn and only once each turn"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "boast",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{1}"])],
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([new("Saga", "EnchantmentType")], Controller: YouControl),
                            Binding: "#1")]),
                new Ir.ChoiceOf(
                    [
                        new Ir.PutCounters(new Ir.Reference("#1", "it"), new("lore", 1)),
                        new Ir.RemoveCounters(new Ir.Reference("#1", "it"), new("lore", 1))]))));
}

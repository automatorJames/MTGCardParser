namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Flowstone Sculpture, held whole with what it means.</summary>
/// <exampledoc>Flowstone Sculpture</exampledoc>
[WholeLine]
public class FlowstoneSculptureLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, discard a card: put a +1/+1 counter on this creature or this creature gains flying, first strike, or trample. (this effect lasts indefinitely"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.ActionCost(new Ir.Discard(You, 1))],
        new Ir.ChoiceOf(
            [
                new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                new Ir.Pump(ThisCard, Keywords: [new("Flying")]),
                new Ir.Pump(ThisCard, Keywords: [new("FirstStrike")]),
                new Ir.Pump(ThisCard, Keywords: [new("Trample")])]));
}

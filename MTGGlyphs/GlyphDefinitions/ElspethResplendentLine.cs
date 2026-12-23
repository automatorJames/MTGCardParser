namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Elspeth Resplendent, held whole with what it means.</summary>
/// <exampledoc>Elspeth Resplendent</exampledoc>
[WholeLine]
public class ElspethResplendentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+1]: choose up to one target creature. put a +1/+1 counter and a counter from among flying, first strike, lifelink, or vigilance on it"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        1,
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#1"),
                new("+1/+1", 1)),
            new Ir.ChoiceOf(
                [
                    new Ir.PutCounters(new Ir.Reference("#1", "it"), new("flying", 1)),
                    new Ir.PutCounters(new Ir.Reference("#1", "it"), new("first strike", 1)),
                    new Ir.PutCounters(new Ir.Reference("#1", "it"), new("lifelink", 1)),
                    new Ir.PutCounters(new Ir.Reference("#1", "it"), new("vigilance", 1))])));
}

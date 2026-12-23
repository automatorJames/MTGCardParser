namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Change of Plans, held whole with what it means.</summary>
/// <exampledoc>Change of Plans</exampledoc>
[WholeLine]
public class ChangeOfPlansLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each of x target creatures you control connive. you may have any number of them phase out. (to have a creature connive, draw a card, then discard a card. if you discarded a nonland card, put a +1/+1 counter on that creature. treat phased-out permanents and anything attached to them as though they don't exist until their controller's next turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.KeywordAction(
                [new("Connive")],
                Objects: new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: YouControl),
                    new Ir.Variable("X"),
                    Binding: "#1")),
            new Ir.Phasing(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                    new Ir.Special("AnyNumber")),
                "Out")));
}

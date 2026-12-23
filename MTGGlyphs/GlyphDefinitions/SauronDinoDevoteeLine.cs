namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sauron, Dino Devotee, held whole with what it means.</summary>
/// <exampledoc>Sauron, Dino Devotee</exampledoc>
[WholeLine]
public class SauronDinoDevoteeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• turn people into dinosaurs — put a saurian counter on another target creature. it's a green dinosaur with base power and toughness 5/5 for as long as it has a saurian counter on it"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Other: true, Binding: "#1"),
                new("saurian", 1)),
            new Ir.Lasting(
                new Ir.Animate(new Ir.Reference("#1", "it"), 5, 5, ["Green"], ["Dinosaur"], ["Creature"]),
                new Ir.While(new Ir.HasCountersCondition(new Ir.Reference("#1", "it"), new("saurian", 1), Tense: "Has")))));
}

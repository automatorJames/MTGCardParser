namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aradesh, the Founder, held whole with what it means.</summary>
/// <exampledoc>Aradesh, the Founder</exampledoc>
[WholeLine]
public class AradeshTheFounderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control attacks, if it enlisted a creature this combat, the creature that attacked gains double strike until end of turn. if that creature's power is 4 or greater, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["EnlistsACreature"]),
        Steps(
            new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("DoubleStrike")], Duration: new Ir.ThisTurn()),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature"), "Power"),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.Draw(You, 1))));
}

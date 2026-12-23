namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aloy, Savior of Meridian, held whole with what it means.</summary>
/// <exampledoc>Aloy, Savior of Meridian</exampledoc>
[WholeLine]
public class AloySaviorOfMeridianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["in you, all things are possible — whenever one or more artifact creatures you control attack, discover x, where x is the greatest power among them. (exile cards from the top of your library until you exile a nonland card with that mana value or less. cast it without paying its mana cost or put it into your hand. put the rest on the bottom in a random order"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "in you, all things are possible",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], [CardType.Artifact], YouControl),
                    new Ir.Special("OneOrMore"),
                    Binding: "#1"),
                ["Attacks"]),
            new Ir.LetVariable(
                new Ir.KeywordAction([new("Discover", new Ir.Variable("X"))]),
                "X",
                new Ir.Extreme("Power", new Ir.Reference("#1", "them")))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Andúril, Flame of the West, held whole with what it means.</summary>
/// <exampledoc>Andúril, Flame of the West</exampledoc>
[WholeLine]
public class AndRilFlameOfTheWestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature attacks, create two tapped 1/1 white spirit creature tokens with flying. if that creature is legendary, instead create two of those tokens that are tapped and attacking"];

    // Captain's Claws's tapped-and-attacking tokens when the equipped creature is legendary (Ellywick Tumblestrum's legendary check), tapped ones otherwise.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            ["Attacks"]),
        new Ir.Conditional(
            new Ir.ObjectIs(new Ir.Reference("#1", "that creature", "creature"), [Supertype.Legendary], Tense: "Is"),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Spirit"],
                    ["White"],
                    1,
                    1,
                    Keywords: [new("Flying")],
                    Tapped: true,
                    Attacking: true),
                2),
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Spirit"], ["White"], 1, 1, Keywords: [new("Flying")], Tapped: true),
                2)));
}

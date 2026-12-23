namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Adipose Offspring, held whole with what it means.</summary>
/// <exampledoc>Adipose Offspring</exampledoc>
[WholeLine]
public class AdiposeOffspringLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, create a 2/2 white alien creature token. if this creature's emerge cost was paid, instead create x of those tokens, where x is the sacrificed creature's toughness"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "Emerged"),
            new Ir.LetVariable(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Alien"], ["White"], 2, 2), new Ir.Variable("X")),
                "X",
                new Ir.Special("EmergeSacrificeToughness")),
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Alien"], ["White"], 2, 2), 1)));
}

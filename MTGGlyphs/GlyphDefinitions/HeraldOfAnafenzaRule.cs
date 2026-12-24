namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Herald of Anafenza, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Herald of Anafenza</exampledoc>
[Fallback]
public class HeraldOfAnafenzaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you activate this creature's outlast ability, create a 1/1 white warrior creature token"];

    // Not an ability something else gave it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "Activate",
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Ability], [new("Outlast", Vocabulary: "Keyword")], With: [new Ir.Related(Ir.Relation.AbilityOf, ThisCard)]))),
        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Warrior"], ["White"], 1, 1), 1));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Blood of the Martyr, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Blood of the Martyr</exampledoc>
[Fallback]
public class BloodOfTheMartyrRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, if damage would be dealt to any creature, you may have that damage dealt to you instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                    [new(null, new Ir.Reference("#1", "any creature", "creature"))])),
            new Ir.Optional(
                new Ir.Instead(
                    new Ir.DealDamage(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source])),
                        [new(new Ir.Special("ThatMuch"), You)])),
                You),
            new Ir.UntilPhase(new("EndOfTurn"))));
}

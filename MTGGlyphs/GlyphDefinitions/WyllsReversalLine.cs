namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Wyll's Reversal, held whole with what it means.</summary>
/// <exampledoc>Wyll's Reversal</exampledoc>
[WholeLine]
public class WyllsReversalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target spell or ability with one or more targets. roll a d20 and add the greatest power among creatures you control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([StackAbilityKind.SpellOrAbility], With: [new Ir.Targeting(null, "OneOrMore")]),
                        Binding: "#1")]),
            new Ir.RollDice(
                You,
                1,
                20,
                Modifier: new Ir.Extreme(
                    "Power",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl))))));
}

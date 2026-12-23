namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Coalition Victory, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Coalition Victory</exampledoc>
[Fallback]
public class CoalitionVictoryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you win the game if you control a land of each basic land type and a creature of each color"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Plains]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Island]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Swamp]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Mountain]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [LandType.Forest]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [ManaColor.White]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [ManaColor.Blue]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [ManaColor.Black]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [ManaColor.Red]))),
                    new Ir.Controls(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [ManaColor.Green])))]),
            new Ir.GameOutcome(You, "Win")));
}

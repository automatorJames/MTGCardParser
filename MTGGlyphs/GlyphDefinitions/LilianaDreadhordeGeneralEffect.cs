namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Liliana, Dreadhorde General, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Liliana, Dreadhorde General</exampledoc>
[Dependent]
public class LilianaDreadhordeGeneralEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent chooses a permanent they control of each permanent type and sacrifices the rest"];

    // Each opponent in turn chooses a permanent they control of each permanent type (artifact, battle, creature, enchantment, land, planeswalker), each a different permanent, and sacrifices the rest.
    public Ir.IrNode Means => Steps(
        new Ir.ChooseEffect(
            Player(Ir.PlayerKind.EachOpponent),
            From: [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Artifact], Controller: new(new Ir.Reference(null, "they")))),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Battle], Controller: new(new Ir.Reference(null, "they")))),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], Controller: new(new Ir.Reference(null, "they")))),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Enchantment], Controller: new(new Ir.Reference(null, "they")))),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: new(new Ir.Reference(null, "they")))),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Planeswalker], Controller: new(new Ir.Reference(null, "they"))))]),
        new Ir.Sacrifice(Player(Ir.PlayerKind.EachOpponent), new Ir.ObjectSelector(Ir.Quantifier.Rest, null)));
}

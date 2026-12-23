namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Valki, God of Lies, held whole with what it means.</summary>
/// <exampledoc>Valki, God of Lies // Tibalt, Cosmic Impostor</exampledoc>
[WholeLine]
public class ValkiGodOfLiesSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}: choose a creature card exiled with valki with mana value x. valki becomes a copy of that card"];

    // A card it exiled with mana value X: it becomes a copy of that card.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{x}"])],
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [
                                new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)]),
                        Binding: "#3")]),
            new Ir.BecomeCopy(ThisCard, new Ir.Reference("#3", "that card"), "Becomes")));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Duplicant, held whole with what it means.</summary>
/// <exampledoc>Duplicant</exampledoc>
[WholeLine]
public class DuplicantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as a card exiled with this creature is a creature card, this creature has the power, toughness, and creature types of the last creature card exiled with it. it's still a shapeshifter"];

    // While a creature card exiled with it remains, it has the power, toughness and creature types of the last one exiled with it, and is still a Shapeshifter (Characteristics.TakenFrom).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.HasCharacteristicsOf(
            ThisCard,
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
            ["Power", "Toughness", "CreatureTypes"],
            true,
            "Shapeshifter"),
        new Ir.ThereAre(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))));
}

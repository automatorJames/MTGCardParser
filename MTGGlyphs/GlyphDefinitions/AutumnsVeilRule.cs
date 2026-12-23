namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Autumn's Veil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Autumn's Veil</exampledoc>
/// <examplecapture>spells you control can't be countered by blue or black spells this turn, and creatures you control can't be the targets of blue or black spells this turn</examplecapture>
[Fallback]
public class AutumnsVeilRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells you control can't be countered by blue or black spells this turn, and creatures you control can't be the targets of blue or black spells this turn"];

    // Can't be countered by blue/black spells (BeCounteredBy restriction and held rule) and can't be targeted by blue/black spells, as Display of Dominance.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CantBeTargeted(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Control")])),
                ["Countered"],
                Duration: new Ir.ThisTurn(),
                ByQualifiers: [ManaColor.Blue]),
            new Ir.CantBeTargeted(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Control")])),
                ["Countered"],
                Duration: new Ir.ThisTurn(),
                ByQualifiers: [ManaColor.Black]),
            new Ir.CantBeTargeted(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                ["Spells"],
                Duration: new Ir.ThisTurn(),
                ByQualifiers: [ManaColor.Blue]),
            new Ir.CantBeTargeted(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                ["Spells"],
                Duration: new Ir.ThisTurn(),
                ByQualifiers: [ManaColor.Black])));
}

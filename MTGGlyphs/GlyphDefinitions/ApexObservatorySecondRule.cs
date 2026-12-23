namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Apex Observatory, held whole with what it means.</summary>
/// <exampledoc>Apex Observatory</exampledoc>
[Fallback]
public class ApexObservatorySecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: the next spell you cast this turn of the chosen type can be cast without paying its mana cost"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.AlternativeCostOffer(
            new(
                new Ir.PayMana(["{0}"]),
                "Mana",
                Spells: new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        [SpellOrdinal.Next, SpellTurnScope.ThisTurn],
                        With: [new Ir.CastBy(You, "Cast", ThisTurn: true), new Ir.OfChosen("OfTheChosenType")])))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Marshland Bloodcaster, held whole with what it means.</summary>
/// <exampledoc>Marshland Bloodcaster</exampledoc>
[Fallback]
public class MarshlandBloodcasterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{b}, {t}: rather than pay the mana cost of the next spell you cast this turn, you may pay life equal to that spell's mana value"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{b}"]), new Ir.TapSelf()],
        new Ir.AlternativeCostOffer(
            new(
                new Ir.PayLife(new Ir.CharacteristicOf(ThisCard, "ManaValue")),
                "Mana",
                Spells: new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        [SpellOrdinal.Next, SpellTurnScope.ThisTurn],
                        With: [new Ir.CastBy(You, "Cast", ThisTurn: true)])))));
}

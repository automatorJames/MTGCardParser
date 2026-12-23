namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Senu, Keen-Eyed Protector, held whole with what it means.</summary>
/// <exampledoc>Senu, Keen-Eyed Protector</exampledoc>
[Fallback]
public class SenuKeenEyedProtectorSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when a legendary creature you control attacks and isn't blocked, if this card is exiled, put it onto the battlefield attacking"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Supertype.Legendary], YouControl)),
            ["AttacksAndIsntBlocked"]),
        new Ir.ChangeZone(ThisCard, new("Battlefield"), States: ["Attacking"]),
        new Ir.IsInZone(ThisCard, new("Exile")));
}

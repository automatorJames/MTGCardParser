namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Syr Konrad, the Grim, held whole with what it means.</summary>
/// <exampledoc>Syr Konrad, the Grim</exampledoc>
[WholeLine]
public class SyrKonradTheGrimLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another creature dies, or a creature card is put into a graveyard from anywhere other than the battlefield, or a creature card leaves your graveyard, syr konrad deals 1 damage to each opponent"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent(
            [
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1"),
                    ["Dies"]),
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]), Binding: "#2"),
                    ["IsPutIntoAGraveyardFromAnywhereOtherThanTheBattlefield"]),
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]), Binding: "#3"),
                    ["LeavesYourGraveyard"],
                    ZoneOwner: You)]),
        new Ir.DealDamage(ThisCard, [new(1, Player(Ir.PlayerKind.EachOpponent))]));
}

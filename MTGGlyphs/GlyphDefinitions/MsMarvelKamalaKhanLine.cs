namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ms. Marvel, Kamala Khan, held whole with what it means.</summary>
/// <exampledoc>Ms. Marvel, Kamala Khan</exampledoc>
[WholeLine]
public class MsMarvelKamalaKhanLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["embiggen fist — whenever you cast a spell that targets a creature you control, draw a card. until end of turn, ms. marvel gains \"ms. marvel's base power is equal to the number of cards in your hand"];

    // Draw, then until end of turn her base power is the number of cards in your hand.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "embiggen fist",
        new Ir.TriggeredAbility(
            new Ir.SpellCastEvent(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Spell],
                        With: [
                            new Ir.Targeting(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([CardType.Creature], Controller: YouControl),
                                    Binding: "#1"))]))),
            Steps(
                new Ir.Draw(You, 1),
                new Ir.Lasting(
                    new Ir.GrantAbility(
                        ThisCard,
                        new Ir.StaticAbility(
                            new Ir.SetStats(
                                ThisCard,
                                "Power",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))))))),
                    new Ir.UntilPhase(new("EndOfTurn"))))));
}

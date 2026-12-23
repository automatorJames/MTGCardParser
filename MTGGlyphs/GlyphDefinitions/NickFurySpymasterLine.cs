namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nick Fury, Spymaster, held whole with what it means.</summary>
/// <exampledoc>Nick Fury, Spymaster</exampledoc>
[WholeLine]
public class NickFurySpymasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control attacks alone, draw a card. then you may put a creature card with mana value 3 or less from your hand onto the battlefield. it enters tapped and attacking and gains indestructible until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["AttacksAlone"]),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual)],
                            Zone: new("Hand", You))),
                    new("Battlefield"),
                    true,
                    States: ["Attacking"]),
                You),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                Keywords: [new("Indestructible")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}

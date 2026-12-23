namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Emeria Shepherd, held whole with what it means.</summary>
/// <exampledoc>Emeria Shepherd</exampledoc>
[WholeLine]
public class EmeriaShepherdLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["landfall — whenever a land you control enters, you may return target nonland permanent card from your graveyard to your hand. if that land is a plains, you may return that nonland permanent card to the battlefield instead"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Landfall",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl), Binding: "#1"),
                ["EntersTheBattlefield"]),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "that land"), [LandType.Plains]),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Permanent, Not(CardType.Land)], Zone: new("Graveyard", You)),
                            Binding: "#2"),
                        new("Battlefield")),
                    You),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Permanent, Not(CardType.Land)], Zone: new("Graveyard", You)),
                            Binding: "#2"),
                        new("Hand", You)),
                    You))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guardian Project, held whole with what it means.</summary>
/// <exampledoc>Guardian Project</exampledoc>
[WholeLine]
public class GuardianProjectLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken creature you control enters, if it doesn't have the same name as another creature you control or a creature card in your graveyard, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [Not(TokenWord.Token)], YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Draw(You, 1),
        new Ir.Not(
            new Ir.ThereAre(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                Controller: YouControl,
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it"))]),
                            Other: true),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Card],
                                [CardType.Creature],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it"))],
                                Zone: new("Graveyard", You)))],
                    Ir.Connective.Or))));
}

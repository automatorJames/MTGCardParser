namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dawn Evangel, held whole with what it means.</summary>
/// <exampledoc>Dawn Evangel</exampledoc>
[WholeLine]
public class DawnEvangelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature dies, if an aura you controlled was attached to it, return target creature card with mana value 2 or less from your graveyard to your hand"];

    // Intervening if: an aura you controlled was attached to the creature as it died; return target creature card with mana value 2 or less.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"), ["Dies"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 2, Ir.Comparison.LessOrEqual)],
                    Zone: new("Graveyard", You))),
            new("Hand", You)),
        new Ir.CountCondition(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CreatureType.Aura],
                    Controller: YouControl,
                    With: [new Ir.Related(Ir.Relation.AttachedTo, new Ir.Reference("#1", "it"))])),
            Ir.Comparison.GreaterOrEqual,
            1));
}

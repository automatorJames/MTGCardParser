namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rinoa, Angel Wing, held whole with what it means.</summary>
/// <exampledoc>Rinoa, Angel Wing</exampledoc>
[Fallback]
public class RinoaAngelWingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more attacking creatures you control die, you may return one of them to the battlefield tapped under its owner's control with a flying counter on it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], [CombatState.Attacking], YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Dies"]),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))]),
                    1),
                new("Battlefield"),
                true,
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")),
                With: [new Ir.PutCounters(null, new("flying", 1))]),
            You));
}

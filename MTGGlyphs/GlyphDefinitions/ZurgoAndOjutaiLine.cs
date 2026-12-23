namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zurgo and Ojutai, held whole with what it means.</summary>
/// <exampledoc>Zurgo and Ojutai</exampledoc>
[WholeLine]
public class ZurgoAndOjutaiLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more dragons you control deal combat damage to a player or battle, look at the top three cards of your library. put one of them into your hand and the rest on the bottom of your library in any order. you may return one of those dragons to its owner's hand"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Dragon], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["DealsCombatDamageToAPlayerOrBattle"]),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "AnyOrder")),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CreatureType.Dragon],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those dragons", "dragon"))]),
                        1),
                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))),
                You)));
}

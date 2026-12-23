namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yidaro, Wandering Monster, held whole with what it means.</summary>
/// <exampledoc>Yidaro, Wandering Monster</exampledoc>
[WholeLine]
public class YidaroWanderingMonsterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cycle this card, shuffle it into your library from your graveyard. if you've cycled a card named ", Nib.This, " four or more times this game, put it onto the battlefield from your graveyard instead. (do this before you draw"];

    // Cycled, it shuffles back in; the fourth cycle of its name this game puts it onto the battlefield.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "CyclesThisCard"),
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.PlayerAction(
                    You,
                    "Cycled",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Ir.Distinction.NamedThis])),
                    Count: new Ir.Bound(4, Ir.Comparison.GreaterOrEqual)),
                "ThisGame"),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                    1),
                new("Battlefield")),
            new Ir.ShuffleInto(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                    1),
                new("Library", You))));
}

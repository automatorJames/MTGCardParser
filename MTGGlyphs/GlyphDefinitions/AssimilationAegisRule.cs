namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Assimilation Aegis, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Assimilation Aegis</exampledoc>
[Fallback]
public class AssimilationAegisRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this equipment becomes attached to a creature, for as long as this equipment remains attached to it, that creature becomes a copy of a creature card exiled with this equipment"];

    // The equipped creature becomes a copy of a creature card exiled with this equipment for as long as the equipment stays attached to it (Game.EndLapsedCopies).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            ThisCard,
            ["BecomesAttached"],
            Other: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#2")),
        new Ir.BecomeCopy(
            new Ir.Reference("#2", "that creature", "creature"),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                    Zone: new("Exile"))),
            "Becomes",
            new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "AttachedToIt")))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Blade of Shared Souls, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Blade of Shared Souls</exampledoc>
[Fallback]
public class BladeOfSharedSoulsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this equipment becomes attached to a creature, for as long as this equipment remains attached to it, you may have that creature become a copy of another target creature you control"];

    // The equipped creature becomes a copy of another target creature you control for as long as this equipment stays attached to it (a copy layer that ends when the equipment leaves or moves: Game.EndLapsedCopies).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            ThisCard,
            ["BecomesAttached"],
            Other: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#2")),
        new Ir.Optional(
            new Ir.BecomeCopy(
                new Ir.Reference("#2", "that creature", "creature"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        Controller: YouControl,
                        With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference(null, "that creature", "creature"))]),
                    Binding: "#3"),
                "Becomes",
                new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "AttachedToIt")))),
            You));
}

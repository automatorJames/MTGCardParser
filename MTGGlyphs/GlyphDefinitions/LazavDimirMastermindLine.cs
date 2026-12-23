namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lazav, Dimir Mastermind, held whole with what it means.</summary>
/// <exampledoc>Lazav, Dimir Mastermind</exampledoc>
[WholeLine]
public class LazavDimirMastermindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature card is put into an opponent's graveyard from anywhere, you may have lazav become a copy of that card, except its name is ", Nib.This, ", it's legendary in addition to its other types, and it has hexproof and this ability"];

    // Becomes a copy of the creature card but keeps its name, is legendary, and has hexproof and this ability.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]), Binding: "#1"),
            ["PutIntoAnOpponentsGraveyardFromAnywhere"]),
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.Reference("#1", "that card", "card"),
                "Becomes",
                Exceptions: [
                    new Ir.KeepsName(),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], true),
                    new Ir.GrantAbility(new Ir.Reference(null, "it"), new Ir.SameAbility(), [new("Hexproof")])]),
            You));
}

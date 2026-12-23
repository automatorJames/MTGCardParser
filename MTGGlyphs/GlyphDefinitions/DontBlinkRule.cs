namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Don't Blink, held whole with what it means.</summary>
/// <exampledoc>Don't Blink</exampledoc>
[Fallback]
public class DontBlinkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, if one or more creatures would enter from exile or after being cast from exile, their owners shuffle them into their libraries instead"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
                ["EntersFromExile"]),
            new Ir.ShuffleInto(
                new Ir.Reference("#1", "it"),
                new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")))),
            new Ir.UntilPhase(new("EndOfTurn"))));
}

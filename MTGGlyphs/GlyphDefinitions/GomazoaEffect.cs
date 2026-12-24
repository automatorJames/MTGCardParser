namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Gomazoa, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Gomazoa</exampledoc>
[Dependent]
public class GomazoaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put this creature and each creature it's blocking on top of their owners' libraries, then those players shuffle"];

    public Ir.IrNode Means => Steps(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard, "BlockedBy")]))]),
            new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")), "Top")),
        new Ir.Shuffle(new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "those players"))));
}

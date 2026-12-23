namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Vortex Elemental, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vortex Elemental</exampledoc>
[Dependent]
public class VortexElementalEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put this creature and each creature blocking or blocked by it on top of their owners' libraries, then those players shuffle"];

    public Ir.IrNode Means => Steps(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard)]),
                        Binding: "#1")]),
            new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their")), "Top")),
        new Ir.Shuffle(new Ir.Reference(null, "those players")));
}

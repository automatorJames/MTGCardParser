namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Elesh Norn, Mother of Machines, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Elesh Norn, Mother of Machines</exampledoc>
[Fallback]
public class EleshNornMotherOfMachinesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["permanents entering don't cause abilities of permanents your opponents control to trigger"];

    // Hushwing Gryff's rule, kept to the abilities of the permanents named (Holders).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.EventsDontTrigger(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
            ["Entering"],
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.YourOpponents))))));
}

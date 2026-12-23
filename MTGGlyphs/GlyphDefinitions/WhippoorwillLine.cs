namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Whippoorwill, held whole with what it means.</summary>
/// <exampledoc>Whippoorwill</exampledoc>
[WholeLine]
public class WhippoorwillLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{g}{g}, {t}: target creature can't be regenerated this turn. damage that would be dealt to that creature this turn can't be prevented or dealt instead to another permanent or player. when the creature dies this turn, exile the creature"];

    // Damage to that creature this turn can't be prevented or dealt instead to anything else; 'when the creature dies this turn' as a delayed trigger the activation sets up.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{g}", "{g}"]), new Ir.TapSelf()],
        Steps(
            new Ir.CantBeRegenerated(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                new Ir.ThisTurn()),
            new Ir.DamageCantBePrevented(
                Duration: new Ir.ThisTurn(),
                To: new Ir.Reference("#1", "that creature", "creature"),
                NoRedirect: true),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference("#1", "the creature", "creature"), ["Dies"], Only: "ThisTurn"),
                new Ir.Exile(new Ir.Reference("#1", "the creature", "creature")))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Curse of Echoes, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Curse of Echoes</exampledoc>
/// <examplecapture>each other player may copy that spell and may choose new targets for the copy they control</examplecapture>
[Dependent]
public class CurseOfEchoesEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other player may copy that spell and may choose new targets for the copy they control"];

    // Each player other than the caster (the enchanted player) is asked in turn order; one who says yes copies it, controls the copy and may choose new targets for it.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            NewTargets: true,
            Controller: Player(Ir.PlayerKind.ThatPlayer)),
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [Ir.ObjectKind.Player],
                With: [
                    new Ir.Related(
                        Ir.Relation.OtherThan,
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.ControllerOf,
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell]))))])));
}

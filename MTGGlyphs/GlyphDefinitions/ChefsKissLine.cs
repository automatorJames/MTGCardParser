namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chef's Kiss, held whole with what it means.</summary>
/// <exampledoc>Chef's Kiss</exampledoc>
[WholeLine]
public class ChefsKissLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target spell that targets only a single permanent or player. copy it, then reselect the targets at random for the spell and the copy. the new targets can't be you or a permanent you control"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Spell],
                        With: [
                            new Ir.Targeting(
                                new Ir.Union(
                                    [
                                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent])),
                                        Player(Ir.PlayerKind.AnyPlayer)],
                                    Ir.Connective.Or),
                                "OnlyASingle")]),
                    Binding: "#1")),
            new Ir.CopySpell(new Ir.Reference("#1", "it")),
            new Ir.ReselectTargetAtRandom(
                new Ir.Union(
                    [new Ir.Reference("#1", "it"), new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy]))]),
                true)));
}

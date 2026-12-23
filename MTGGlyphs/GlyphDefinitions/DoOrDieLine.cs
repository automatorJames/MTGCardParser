namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Do or Die, held whole with what it means.</summary>
/// <exampledoc>Do or Die</exampledoc>
[WholeLine]
public class DoOrDieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["separate all creatures target player controls into two piles. destroy all creatures in the pile of that player's choice. they can't be regenerated"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.SeparateIntoPiles(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                    Binding: "#2"),
                2,
                By: You),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.ThatPlayer))]),
                    1)),
            new Ir.CantBeRegenerated(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new(Qualifiers: [Ir.AffectedThisWay.DestroyedThisWay])))));
}

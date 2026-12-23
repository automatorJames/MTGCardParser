namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mindblaze, held whole with what it means.</summary>
/// <exampledoc>Mindblaze</exampledoc>
[WholeLine]
public class MindblazeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a nonland card name and a number greater than 0. target player reveals their library. if that library contains exactly the chosen number of cards with the chosen name, ", Nib.This, " deals 8 damage to that player. then that player shuffles"];

    // Name a nonland card and a number from 1; target player reveals their library; 8 damage to them on exactly that many; they shuffle.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["NonlandCardName"]),
            new Ir.ChooseEffect(You, ["Number"], Range: [1, 99]),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Library", new Ir.Reference("#1", "that player", "player"))))),
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.OfChosen("WithTheChosenName")],
                            Zone: new("Library", new Ir.Reference("#1", "that player", "player")))),
                    Ir.Comparison.Equal,
                    new Ir.Special("ChosenNumber")),
                new Ir.DealDamage(ThisCard, [new(8, new Ir.Reference("#1", "that player", "player"))])),
            new Ir.Shuffle(new Ir.Reference("#1", "that player", "player"))));
}

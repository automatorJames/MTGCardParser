namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Call to the Void, held whole with what it means.</summary>
/// <exampledoc>Call to the Void</exampledoc>
[WholeLine]
public class CallToTheVoidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player secretly chooses a creature they control and a creature they don't control. then those choices are revealed. destroy each creature chosen this way"];

    // Two players: neither is asked with the other's choice shown.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                        Binding: "#2")]),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                        Binding: "#3"),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#4")]),
            new Ir.Destroy(
                new Ir.Union(
                    [
                        new Ir.Reference("#1", "it"),
                        new Ir.Reference("#2", "it"),
                        new Ir.Reference("#3", "it"),
                        new Ir.Reference("#4", "it")]))));
}

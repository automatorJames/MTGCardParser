namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grenzo's Rebuttal, held whole with what it means.</summary>
/// <exampledoc>Grenzo's Rebuttal</exampledoc>
[WholeLine]
public class GrenzosRebuttalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a 4/4 red ogre creature token. starting with you, each player chooses an artifact, a creature, and a land from among the permanents controlled by the player to their left. destroy each permanent chosen this way"];

    // The player to each one's left is the other player.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Ogre"], ["Red"], 4, 4), 1),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Artifact], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Land], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#3")]),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], Controller: YouControl), Binding: "#4"),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#5"),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], Controller: YouControl), Binding: "#6")]),
            new Ir.Destroy(
                new Ir.Union(
                    [
                        new Ir.Reference("#1", "each permanent chosen this way"),
                        new Ir.Reference("#2", "each permanent chosen this way"),
                        new Ir.Reference("#3", "each permanent chosen this way"),
                        new Ir.Reference("#4", "each permanent chosen this way"),
                        new Ir.Reference("#5", "each permanent chosen this way"),
                        new Ir.Reference("#6", "each permanent chosen this way")]))));
}

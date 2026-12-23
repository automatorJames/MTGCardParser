namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stardew Valley, held whole with what it means.</summary>
/// <exampledoc>Stardew Valley</exampledoc>
[WholeLine]
public class StardewValleyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}, {t}: choose target permanent you control. draw a card, then another player of your choice may gain control of that permanent. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{3}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.ChooseEffect(
                        You,
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Permanent], Controller: YouControl),
                                Binding: "#1")]),
                    new Ir.Draw(You, 1),
                    new Ir.Optional(
                        new Ir.GainControl(Player(Ir.PlayerKind.AnyOpponent), new Ir.Reference("#1", "that permanent")),
                        Player(Ir.PlayerKind.AnyOpponent)))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Phyrexian Grimoire, held whole with what it means.</summary>
/// <exampledoc>Phyrexian Grimoire</exampledoc>
[WholeLine]
public class PhyrexianGrimoireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: target opponent chooses one of the top two cards of your graveyard. exile that card and put the other one into your hand"];

    // Target opponent chooses one of the top two cards of your graveyard (Resolver Top of Graveyard); exile it, rest to hand.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseCards(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                1,
                new([Ir.ObjectKind.Card]),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Graveyard", You)),
                    2)),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new()), new("Hand", You))));
}

namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cloak and Dagger, Entwined, held whole with what it means.</summary>
/// <exampledoc>Cloak and Dagger, Entwined</exampledoc>
[WholeLine]
public class CloakAndDaggerEntwinedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when cloak and dagger enter, choose target opponent and up to one target creature they control. they reveal their hand. you may exile a nonland card from their hand or the chosen creature until cloak and dagger leave the battlefield"];

    // They reveal; exile a nonland card from their hand or the chosen creature until this leaves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#3"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(new Ir.Reference("#3", "they", "opponent"))),
                        UpTo: true,
                        Binding: "#4")]),
            new Ir.Reveal(
                new Ir.Reference("#3", "they"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.Optional(
                Steps(
                    new Ir.ChooseCards(
                        You,
                        1,
                        new(Qualifiers: [Not(CardType.Land)]),
                        new Ir.Union(
                            [
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#3", "they")))),
                                new Ir.Reference("#4", "the chosen creature")],
                            Ir.Connective.Or)),
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new Ir.UntilThisLeaves())),
                You)));
}

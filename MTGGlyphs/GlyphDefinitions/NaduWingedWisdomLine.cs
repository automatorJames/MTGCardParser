namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nadu, Winged Wisdom, held whole with what it means.</summary>
/// <exampledoc>Nadu, Winged Wisdom</exampledoc>
[WholeLine]
public class NaduWingedWisdomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures you control have \"whenever this creature becomes the target of a spell or ability, reveal the top card of your library. if it's a land card, put it onto the battlefield. otherwise, put it into your hand. this ability triggers only twice each turn"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["BecomesTarget"], By: "SpellOrAbility"),
                Steps(
                    new Ir.Reveal(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            1,
                            Binding: "#1")),
                    new Ir.Conditional(
                        new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Land]),
                        new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield")),
                        new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You))))),
            Limits: new([new("TimesEachTurn", Times: 2)])));
}

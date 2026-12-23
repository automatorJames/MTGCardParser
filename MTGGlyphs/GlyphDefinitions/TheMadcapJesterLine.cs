namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Madcap Jester, held whole with what it means.</summary>
/// <exampledoc>The Madcap Jester</exampledoc>
[WholeLine]
public class TheMadcapJesterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a spell or ability you control causes one or more cards to be exiled from an opponent's library, you may play those cards until the end of your next turn. mana of any type can be spent to cast spells this way"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card]), new Ir.Special("OneOrMore"), Binding: "#1"),
            ["ExiledFromAnOpponentsLibraryByYou"]),
        Steps(
            new Ir.Optional(
                new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Duration: new Ir.UntilPhase(new("Turn", "End", You, true))),
                You),
            new Ir.Optional(
                new Ir.SpendManaAsThough(You, AsThough: "Color", For: [new("Cast", new Ir.Reference("#1", "it"))]),
                You)));
}

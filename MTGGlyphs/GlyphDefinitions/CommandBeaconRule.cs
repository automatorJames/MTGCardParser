namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Command Beacon, held whole with what it means.</summary>
/// <exampledoc>Command Beacon</exampledoc>
[Fallback]
public class CommandBeaconRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, sacrifice this land: put your commander into your hand from the command zone"];

    // Without a commander: read as "{t}, sacrifice this land: return all commanders you control to their owner's hand.".
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [new("Commander", Vocabulary: "PermanentDesignation")], Zone: new("Command", You))),
            new("Hand", You)));
}

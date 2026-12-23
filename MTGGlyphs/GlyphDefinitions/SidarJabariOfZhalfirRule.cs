namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sidar Jabari of Zhalfir, held whole with what it means.</summary>
/// <exampledoc>Sidar Jabari of Zhalfir</exampledoc>
[Fallback]
public class SidarJabariOfZhalfirRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["eminence — whenever you attack with one or more knights, if sidar jabari is in the command zone or on the battlefield, draw a card, then discard a card"];

    // Without a commander the command zone holds no card: from the battlefield only.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "AttackedWith",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Knight]), new Ir.Special("OneOrMore"), Binding: "#1")),
        Steps(new Ir.Draw(You, 1), new Ir.Discard(You, 1)),
        new Ir.IsInZone(ThisCard, new("Battlefield")));
}

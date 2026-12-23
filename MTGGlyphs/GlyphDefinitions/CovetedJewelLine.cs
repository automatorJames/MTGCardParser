namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Coveted Jewel, held whole with what it means.</summary>
/// <exampledoc>Coveted Jewel</exampledoc>
[WholeLine]
public class CovetedJewelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more creatures an opponent controls attack you and aren't blocked, that player draws three cards and gains control of this artifact. untap it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "AttacksYouAndIsntBlocked"),
        Steps(
            new Ir.Draw(new Ir.Reference(null, "that player"), 3),
            new Ir.GainControl(new Ir.Reference(null, "that player"), ThisCard),
            new Ir.Untap(ThisCard)));
}

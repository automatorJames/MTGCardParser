namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Jin Sakai, Ghost of Tsushima, held whole with what it means.</summary>
/// <exampledoc>Jin Sakai, Ghost of Tsushima</exampledoc>
[Fallback]
public class JinSakaiGhostOfTsushimaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control attacks a player, if no other creatures are attacking that player, choose one —"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["AttacksAPlayerNoOtherDoes"]),
        new Ir.ChooseModes("One"));
}

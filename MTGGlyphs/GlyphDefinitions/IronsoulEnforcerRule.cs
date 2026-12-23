namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ironsoul Enforcer, held whole with what it means.</summary>
/// <exampledoc>Ironsoul Enforcer</exampledoc>
[Fallback]
public class IronsoulEnforcerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature or a commander you control attacks alone, return target artifact card from your graveyard to the battlefield"];

    // Without a commander: read as "whenever this creature attacks alone, return target artifact card from your graveyard to the battlefield.".
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAlone"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Graveyard", You))),
            new("Battlefield")));
}

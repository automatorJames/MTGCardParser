namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scalpelexis, held whole with what it means.</summary>
/// <exampledoc>Scalpelexis</exampledoc>
[WholeLine]
public class ScalpelexisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature deals combat damage to a player, that player exiles the top four cards of their library. if two or more of those cards have the same name, repeat this process"];

    // The repeat on duplicate names is not represented.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    4,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], With: [new Ir.ShareAspect("Name")]), 2),
                    "Exiled"),
                new Ir.Repeat())));
}

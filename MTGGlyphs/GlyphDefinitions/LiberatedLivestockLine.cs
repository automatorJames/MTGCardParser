namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Liberated Livestock, held whole with what it means.</summary>
/// <exampledoc>Liberated Livestock</exampledoc>
[WholeLine]
public class LiberatedLivestockLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature dies, create a 1/1 white cat creature token with lifelink, a 1/1 white bird creature token with flying, and a 2/4 white ox creature token. for each of those tokens, you may put an aura card from your hand and/or graveyard onto the battlefield attached to it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Dies"]),
        Steps(
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Cat"], ["White"], 1, 1, Keywords: [new("Lifelink")]), 1),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [new("Aura", Vocabulary: "EnchantmentType")], Zone: new("Hand/Graveyard", You))),
                    new("Battlefield"),
                    With: [
                        new Ir.Attach(
                            new Ir.Reference(null, "it"),
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))]),
                You),
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Bird"], ["White"], 1, 1, Keywords: [new("Flying")]), 1),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [new("Aura", Vocabulary: "EnchantmentType")], Zone: new("Hand/Graveyard", You))),
                    new("Battlefield"),
                    With: [
                        new Ir.Attach(
                            new Ir.Reference(null, "it"),
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))]),
                You),
            new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Ox"], ["White"], 2, 4), 1),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [new("Aura", Vocabulary: "EnchantmentType")], Zone: new("Hand/Graveyard", You))),
                    new("Battlefield"),
                    With: [
                        new Ir.Attach(
                            new Ir.Reference(null, "it"),
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))]),
                You)));
}

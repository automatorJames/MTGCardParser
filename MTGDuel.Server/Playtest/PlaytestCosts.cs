using System.Text.Json;
using System.Text.RegularExpressions;

namespace MTGDuel.Server.Playtest;

/// <summary>What something cost in dollars: as the platform reported it, or <see cref="Estimated"/> from its tokens at list prices.</summary>
public sealed record Cost(double Usd, bool Estimated)
{
    /// <summary>The sum of some costs (null when none is known), estimated if any part is.</summary>
    public static Cost Sum(params Cost[] parts) =>
        parts.Where(x => x is not null).ToList() is { Count: > 0 } known ? new Cost(known.Sum(x => x.Usd), known.Any(x => x.Estimated)) : null;
}

/// <summary>
/// A playtest game's cost: the player's and the auditor's (null where neither the platform's figure nor a price for the
/// model is known), their total, and the tokens each used (for a cost that can't be priced, the tokens still show).
/// </summary>
public sealed record GameCost(Cost Play, Cost Audit, Cost Total, long? PlayTokens, long? AuditTokens, string PlayModel, string AuditModel);

/// <summary>
/// What playtest games cost. Claude Code (and ClaudeApiHarness) report a session's cost (<c>total_cost_usd</c>, at
/// Anthropic's list prices), which the runner records as <c>costUsd</c>; other platforms report only tokens (DeepSeek's
/// API, Codex, Antigravity, and Claude Code pointed at DeepSeek, whose own figure would be Anthropic's prices), so their
/// cost is estimated here from the tokens and a table of list prices, and shown as an estimate. A model the table doesn't
/// know (Codex's) gets no cost. Prices are US dollars per million tokens, as published in December 2026.
/// </summary>
public static partial class PlaytestCosts
{
    /// <summary>Per million tokens: uncached input, a cache write (Anthropic's 5-minute one), a cache read, output.</summary>
    public sealed record Price(double Input, double CacheWrite, double CacheRead, double Output);

    // platform.claude.com/docs/en/about-claude/pricing. Haiku 5.5 is billed at five times this for a request whose prompt
    // is over 100k tokens, which the runner's totals can't tell: the lower rate is taken.
    static readonly Price Fable52 = new(8, 10, 0.20, 40), Fable51 = new(10, 12.5, 0.25, 50), Fable5 = new(10, 12.5, 1.00, 50);
    static readonly Price Opus55 = new(4, 5, 0.20, 20), Opus5 = new(5, 6.25, 0.50, 25), Opus41 = new(15, 18.75, 1.50, 75);
    static readonly Price Sonnet55 = new(2, 2.5, 0.10, 10), Sonnet5 = new(2, 2.5, 0.20, 10), Sonnet4 = new(3, 3.75, 0.30, 15);
    static readonly Price Haiku55 = new(0.10, 0.125, 0.01, 0.50), Haiku45 = new(1, 1.25, 0.10, 5);

    // api-docs.deepseek.com/quick_start/pricing: peak prices (01:00-04:00 and 06:00-10:00 UTC on weekdays) and half that
    // off peak. DeepSeek has no cache writes: tokens written to its cache are billed as uncached input.
    static readonly Price DeepSeekFlash = new(0.30, 0.30, 0.006, 1.20), DeepSeekPro = new(1.32, 1.32, 0.044, 3.96);

    [GeneratedRegex(@"(fable|mythos|opus|sonnet|haiku)(?:[-_ .]?(\d+))?(?:[-_.](\d)(?!\d))?")]
    private static partial Regex ClaudeModel();

    /// <summary>
    /// A model's list price (null: unknown). Claude models by name or by Claude Code's aliases (opus, sonnet, haiku, fable:
    /// the latest of each); DeepSeek's by name, at the price of the hour <paramref name="atUtc"/> (peak or off peak).
    /// </summary>
    public static Price PriceOf(string model, DateTime atUtc)
    {
        if (string.IsNullOrWhiteSpace(model))
            return null;
        var name = model.Trim().ToLowerInvariant();
        var bracket = name.IndexOf('[');
        if (bracket > 0)
            name = name[..bracket];  // "deepseek-flash[1m]", "opus[1m]": a context-window suffix
        if (name.StartsWith("deepseek", StringComparison.Ordinal))
        {
            var price = name.Contains("pro") ? DeepSeekPro : name.Contains("flash") ? DeepSeekFlash : null;
            return price is null || DeepSeekPeak(atUtc) ? price : new Price(price.Input / 2, price.CacheWrite / 2, price.CacheRead / 2, price.Output / 2);
        }
        if (name.Contains("claude-3") || ClaudeModel().Match(name) is not { Success: true } m)
            return null;
        var family = m.Groups[1].Value;
        int? major = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : null;
        int? minor = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : null;
        return (family, major, minor) switch
        {
            ("fable" or "mythos", null, _) => Fable52,
            ("fable" or "mythos", 5, 2) => Fable52,
            ("fable" or "mythos", 5, 1) => Fable51,
            ("fable" or "mythos", 5, _) => Fable5,
            ("opus", null, _) => Opus55,
            ("opus", 5, 5) => Opus55,
            ("opus", 5, _) => Opus5,
            ("opus", 4, >= 5) => Opus5,
            ("opus", 4, _) => Opus41,
            ("sonnet", null, _) => Sonnet55,
            ("sonnet", 5, 5) => Sonnet55,
            ("sonnet", 5, _) => Sonnet5,
            ("sonnet", 4, _) => Sonnet4,
            ("haiku", null, _) => Haiku55,
            ("haiku", 5, 5) => Haiku55,
            ("haiku", 4, 5) => Haiku45,
            _ => null,
        };
    }

    /// <summary>DeepSeek's peak hours: 01:00-04:00 and 06:00-10:00 UTC, Monday to Friday (Chinese public holidays, off peak, aren't known here).</summary>
    public static bool DeepSeekPeak(DateTime atUtc) =>
        atUtc.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && atUtc.Hour is (>= 1 and < 4) or (>= 6 and < 10);

    static long Number(JsonElement usage, string name) =>
        usage.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : 0;

    /// <summary>The tokens a phase's usage (game.json's play or audit) records, or null when it records none.</summary>
    public static long? Tokens(JsonElement usage) =>
        usage.ValueKind != JsonValueKind.Object ? null : Number(usage, "inputTokens") + Number(usage, "cacheReadTokens") + Number(usage, "cacheWriteTokens") + Number(usage, "outputTokens");

    /// <summary>
    /// A phase's cost: the platform's own figure (<c>costUsd</c>) when it gave one, otherwise its tokens at the model's list
    /// price (the model the platform said it ran on, else the one it was asked for), otherwise null.
    /// </summary>
    public static Cost Of(JsonElement usage, string model, DateTime atUtc)
    {
        if (usage.ValueKind != JsonValueKind.Object)
            return null;
        if (usage.TryGetProperty("costUsd", out var reported) && reported.ValueKind == JsonValueKind.Number)
            return new Cost(reported.GetDouble(), false);
        if (Tokens(usage) is not > 0)
            return null;
        var used = usage.TryGetProperty("model", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : model;
        if (PriceOf(used, atUtc) is not { } price)
            return null;
        var usd = (Number(usage, "inputTokens") * price.Input + Number(usage, "cacheWriteTokens") * price.CacheWrite
            + Number(usage, "cacheReadTokens") * price.CacheRead + Number(usage, "outputTokens") * price.Output) / 1_000_000;
        return new Cost(usd, true);
    }
}

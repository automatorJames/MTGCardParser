using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;

namespace MTGWorld.Server;

/// <summary>Signing in and out from elsewhere: a page with a form, a cookie that says who signed in and when, and a limit to how often one may guess.</summary>
public sealed class SignIn(Accounts accounts, IDataProtectionProvider protection)
{
    public const string In = "/signin", Out = "/signout", Cookie = "overworld.session";

    /// <summary>How long one stays signed in without coming back, and how old the cookie gets before it is made anew.</summary>
    static readonly TimeSpan Lasts = TimeSpan.FromDays(60), Renewed = TimeSpan.FromDays(1);

    /// <summary>So many wrong passwords from one address, within so long.</summary>
    const int Tries = 10;
    static readonly TimeSpan Within = TimeSpan.FromMinutes(5);

    readonly IDataProtector _protector = protection.CreateProtector("Overworld.Session.v1");
    readonly ConcurrentDictionary<string, (int Count, DateTime Since)> _wrong = new();

    /// <summary>Whoever the request's cookie says it is, if they still may; or null.</summary>
    public Visitor Who(HttpContext http)
    {
        if (http.Request.Cookies[Cookie] is not { Length: > 0 } cookie)
            return null;
        string[] parts;
        try
        {
            parts = _protector.Unprotect(cookie).Split('|');
        }
        catch (CryptographicException)
        {
            return null;
        }
        if (parts is not [var id, var stamp, var ticks] || DateTime.UtcNow - new DateTime(long.Parse(ticks), DateTimeKind.Utc) is var age && age > Lasts || accounts.Still(int.Parse(id), stamp) is not { } who)
            return null;
        if (age > Renewed && http.Request.Path == "/")
            Give(http, who);
        return who;
    }

    void Give(HttpContext http, Visitor who) => http.Response.Cookies.Append(Cookie, _protector.Protect($"{who.Account}|{who.Stamp}|{DateTime.UtcNow.Ticks}"), Options(DateTime.UtcNow + Lasts));

    /// <summary>The browser sees https, which ends at Cloudflare: so the cookie is for https alone, though it reaches us without.</summary>
    static CookieOptions Options(DateTimeOffset? until) => new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/", Expires = until, IsEssential = true };

    /// <summary>Answers for the two addresses that are open to everybody. Whether another page is asking has been looked at already.</summary>
    public async Task Answer(HttpContext http)
    {
        var post = HttpMethods.IsPost(http.Request.Method);
        if (http.Request.Path == Out)
        {
            if (post)
                http.Response.Cookies.Delete(Cookie, Options(null));
            http.Response.Redirect(post ? In : "/");
            return;
        }
        if (!post)
        {
            if (Who(http) is not null)
                http.Response.Redirect("/");
            else
                await Page(http, StatusCodes.Status200OK);
            return;
        }
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            size.MaxRequestBodySize = 8192;
        if (!http.Request.HasFormContentType)
        {
            http.Response.StatusCode = StatusCodes.Status415UnsupportedMediaType;
            return;
        }
        var form = await http.Request.ReadFormAsync();
        // Cloudflare says from where: to us everybody comes from cloudflared, on this computer.
        var from = http.Request.Headers["Cf-Connecting-Ip"].ToString();
        if (_wrong.TryGetValue(from, out var wrong) && wrong.Count >= Tries && DateTime.UtcNow - wrong.Since < Within)
        {
            await Page(http, StatusCodes.Status429TooManyRequests, "Too many tries. Wait a few minutes, then try again.", form["name"]);
            return;
        }
        if (accounts.SignIn(form["name"], form["password"]) is { } who)
        {
            _wrong.TryRemove(from, out _);
            Give(http, who);
            http.Response.Redirect("/");
            return;
        }
        if (_wrong.Count > 10_000)
            _wrong.Clear();
        _wrong.AddOrUpdate(from, (1, DateTime.UtcNow), (_, x) => DateTime.UtcNow - x.Since < Within ? (x.Count + 1, x.Since) : (1, DateTime.UtcNow));
        await Page(http, StatusCodes.Status401Unauthorized, "That name and password don\u2019t match an account.", form["name"]);
    }

    static Task Page(HttpContext http, int status, string trouble = null, string name = null)
    {
        http.Response.StatusCode = status;
        http.Response.ContentType = "text/html; charset=utf-8";
        http.Response.Headers.CacheControl = "no-store";
        return http.Response.WriteAsync($$"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8" /><meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>Sign in · Overworld</title><link rel="icon" type="image/svg+xml" href="/favicon.svg" />
              <style>
                * { box-sizing: border-box; }
                body { margin: 0; min-height: 100vh; display: grid; place-items: center; font: 17px/1.4 Georgia, serif; color: #f4ead2; background: #17131f url(/title/green.jpg) center / cover fixed; }
                form { width: min(340px, calc(100vw - 32px)); display: flex; flex-direction: column; gap: 14px; padding: 22px 24px 24px; background: #1d1628f0; border: 1px solid #a48b5f; border-radius: 7px; box-shadow: 0 10px 34px #0008; }
                h1 { margin: 0; font-weight: 400; font-size: 30px; color: #ffd98a; }
                label { display: flex; flex-direction: column; gap: 5px; font-size: 15px; color: #cfc3b4; }
                input { font: inherit; color: #f4ead2; background: #17131f; border: 1px solid #55465f; border-radius: 4px; padding: 9px 11px; }
                input:focus-visible { outline: 2px solid #ffd98a; }
                button { font: inherit; color: inherit; padding: 10px; background: #6a4f86; border: 1px solid #ffd98a; border-radius: 5px; cursor: pointer; }
                p { margin: 0; color: #f0a08e; font-size: 15px; }
              </style>
            </head>
            <body>
              <form method="post" action="{{In}}">
                <h1>Overworld</h1>
                {{(trouble is null ? "" : $"<p role=\"alert\">{WebUtility.HtmlEncode(trouble)}</p>")}}
                <label>Name<input name="name" value="{{WebUtility.HtmlEncode(name)}}" autocomplete="username" autocapitalize="none" spellcheck="false" required{{(string.IsNullOrEmpty(name) ? " autofocus" : "")}} /></label>
                <label>Password<input name="password" type="password" autocomplete="current-password" required{{(string.IsNullOrEmpty(name) ? "" : " autofocus")}} /></label>
                <button>Sign in</button>
              </form>
            </body>
            </html>
            """);
    }
}

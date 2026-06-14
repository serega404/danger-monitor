using System.Net;
using DangerMonitor.Api.Persistence;
using DangerMonitor.Api.State;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DangerMonitor.Api.Controllers;

/// <summary>
/// HTML-страницы администрирования, защищенные Basic Auth.
/// </summary>
[ApiController]
[Authorize(AuthenticationSchemes = "Basic")]
[Route("admin")]
[Produces("text/html")]
public sealed class AdminController(DangerMonitorDbContext db, IThreatStateManager stateManager) : Controller
{
    /// <summary>
    /// Показывает текущий статус опасности в защищенной Basic Auth админ-панели.
    /// </summary>
    /// <remarks>
    /// Требует HTTP Basic authentication с учетными данными из секции AdminAuth.
    /// </remarks>
    [HttpGet("")]
    [HttpGet("status")]
    [EndpointSummary("Админ-страница статуса")]
    [EndpointDescription("HTML-страница админ-панели с общим статусом опасности, статусом БПЛА и ракетной угрозы. Требует HTTP Basic authentication.")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ContentResult> Status(CancellationToken cancellationToken)
    {
        var state = await stateManager.GetCurrentAsync(cancellationToken);
        var html = $"""
<!doctype html><html><head><meta charset="utf-8"><title>Danger Monitor</title><style>{Css}</style></head>
<body><nav><a href="/admin/status">Status</a><a href="/admin/messages">Messages</a><a href="/admin/disagreements">Disagreements</a></nav>
<main><h1>Current status</h1>
<section><h2>Overall: {state.OverallLevel}</h2></section>
<section><h2>Drone</h2><p>{state.DroneState.DangerLevel} / {Html(state.DroneState.RawLocation)} / stale={state.DroneState.IsStale}</p><p>{Html(state.DroneState.Reason)}</p></section>
<section><h2>Missile</h2><p>{state.MissileState.DangerLevel} / {Html(state.MissileState.RawLocation)} / stale={state.MissileState.IsStale}</p><p>{Html(state.MissileState.Reason)}</p></section>
</main></body></html>
""";
        return HtmlContent(html);
    }

    /// <summary>
    /// Показывает последние Telegram-сообщения в защищенной Basic Auth админ-панели.
    /// </summary>
    /// <remarks>
    /// Требует HTTP Basic authentication с учетными данными из секции AdminAuth.
    /// </remarks>
    [HttpGet("messages")]
    [EndpointSummary("Админ-страница сообщений")]
    [EndpointDescription("HTML-страница админ-панели со списком последних сохраненных Telegram-сообщений и результатов классификаторов. Требует HTTP Basic authentication.")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ContentResult> Messages(CancellationToken cancellationToken)
    {
        var messages = await db.TelegramMessages.AsNoTracking()
            .Include(x => x.Classifications)
            .ToListAsync(cancellationToken);

        var rows = string.Join('\n', messages
            .OrderByDescending(x => x.TelegramDate)
            .Take(100)
            .Select(m => $"""
<article><h2>{Html(m.SourceChannel)} #{m.TelegramMessageId}</h2><pre>{Html(m.RawText)}</pre>
<p><b>Clean:</b> {Html(m.CleanText)}</p>
{string.Join("", m.Classifications.Select(c => $"<p><b>{Html(c.ClassifierName)}</b>: {c.MessageKind}, {c.ThreatType}, {c.DangerLevel}, {c.LocationScope}, conf={c.Confidence:0.00}<br>{Html(c.Reason)} {Html(c.Error)}</p>"))}
</article>
"""));

        return HtmlContent(Page("Messages", rows));
    }

    /// <summary>
    /// Показывает расхождения классификаторов в защищенной Basic Auth админ-панели.
    /// </summary>
    /// <remarks>
    /// Требует HTTP Basic authentication с учетными данными из секции AdminAuth.
    /// </remarks>
    [HttpGet("disagreements")]
    [EndpointSummary("Админ-страница расхождений")]
    [EndpointDescription("HTML-страница админ-панели со списком последних расхождений между классификаторами. Требует HTTP Basic authentication.")]
    [ProducesResponseType<string>(StatusCodes.Status200OK, "text/html")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ContentResult> Disagreements(CancellationToken cancellationToken)
    {
        var rows = await db.ClassifierDisagreements.AsNoTracking()
            .Include(x => x.TelegramMessage)
            .ToListAsync(cancellationToken);

        var html = string.Join('\n', rows
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .Select(d => $"""
<article class="disagreement"><h2>Message #{d.TelegramMessageId}</h2><p>{Html(d.DifferenceSummary)}</p><pre>{Html(d.TelegramMessage?.RawText)}</pre><p>reviewed={d.IsReviewed}</p></article>
"""));
        return HtmlContent(Page("Disagreements", html));
    }

    private static ContentResult HtmlContent(string html) => new() { Content = html, ContentType = "text/html; charset=utf-8" };
    private static string Html(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string Page(string title, string body) => $"""
<!doctype html><html><head><meta charset="utf-8"><title>{Html(title)}</title><style>{Css}</style></head>
<body><nav><a href="/admin/status">Status</a><a href="/admin/messages">Messages</a><a href="/admin/disagreements">Disagreements</a></nav><main><h1>{Html(title)}</h1>{body}</main></body></html>
""";

    private const string Css = """
body{font-family:system-ui,-apple-system,Segoe UI,sans-serif;margin:0;background:#f6f7f9;color:#18202a}nav{display:flex;gap:16px;padding:12px 24px;background:#17202a}nav a{color:white;text-decoration:none}main{max-width:1100px;margin:24px auto;padding:0 16px}article,section{background:white;border:1px solid #d9dee7;border-radius:8px;padding:16px;margin:12px 0}pre{white-space:pre-wrap;background:#f0f2f5;padding:12px;border-radius:6px}.disagreement{border-color:#c2410c}
""";
}

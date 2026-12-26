using System.Globalization;
using System.Net;
using RestaurantAI.Domain.Entities;
using RestaurantAI.Domain.Enums;

namespace RestaurantAI.Application.Features.Notifications;

internal static class LotusWelcome
{
    // Only replace the stock copy. Preserve edits made in the restaurant's template editor.
    private const string Original = "Hi {{customerFirstName}},\n\nThanks for joining {{restaurantName}}.\n\nYour welcome reward is {{rewardTitle}}.\nReward code: {{rewardCode}}\nValid until {{expiryDate}}.\n\nShow this code to the cashier before paying on your next visit.";
    private const string Photos = "https://res.cloudinary.com/sywxhgqj/image/upload/c_pad,w_400,h_400,b_rgb:f8edda/";

    public static string Render(string body, string name, string title, string code, string date,
        string unsubscribe, string expandedHtml)
    {
        var standard = body.ReplaceLineEndings("\n") == Original ||
            body == Templates.Default(NotificationKind.Welcome, ConsentType.MarketingEmail).Body;
        var message = standard && code.Length > 0
            ? Reward(name, title, code, date, unsubscribe) : expandedHtml;
        return $"""
            <!doctype html>
            <html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Welcome to Lotus Grove Colombo</title></head>
            <body style="margin:0;background:#edece4;color:#143e34;font-family:Arial,sans-serif">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0" style="background:#edece4">
            <tr><td align="center" style="padding:16px 8px">
            <table role="presentation" width="600" cellspacing="0" cellpadding="0" style="width:100%;max-width:600px;background:#fffdf6;border-top:4px solid #c49548">
            <tr><td align="center" bgcolor="#103e35" style="padding:22px;color:#fff9eb;font:36px/42px Georgia,serif">
            Lotus Grove<div style="color:#f3ce82;font:bold 11px/20px Arial,sans-serif;letter-spacing:5px">COLOMBO</div></td></tr>
            <tr><td bgcolor="#f8edda" style="padding:4% 5%">
            <table role="presentation" width="100%" cellspacing="0" cellpadding="0"><tr>
            {Dish("v1798170588/restaurantai/lotus/coconut-roti-0b98f9e20846f01e.jpg", "Coconut roti")}
            {Dish("v1798170583/restaurantai/lotus/fresh-lime-juice-e4fa425208858a98.jpg", "Fresh lime and mint")}
            {Dish("v1798170595/restaurantai/lotus/vegetable-kottu-13afe90a40750899.jpg", "Vegetable kottu")}
            </tr></table></td></tr>
            <tr><td align="center" style="padding:28px 7%;font:16px/25px Arial,sans-serif;overflow-wrap:anywhere;word-break:break-word">
            {message}
            </td></tr>
            <tr><td align="center" style="border-top:1px solid #e3d5b9;padding:18px;color:#50655c;font:13px/21px Arial,sans-serif">
            Lotus Grove &nbsp; &middot; &nbsp; Colombo, Sri Lanka
            </td></tr></table></td></tr></table></body></html>
            """;
    }

    private static string Dish(string path, string description) =>
        $"""<td width="33%" align="center"><img src="{Photos}{path}" alt="{description}" width="180" style="width:100%;height:auto;display:block;border:0"></td>""";

    private static string Reward(string name, string title, string code, string date, string unsubscribe)
    {
        var optOut = Uri.TryCreate(unsubscribe, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http"
            ? $"""<a style="color:#50655c;font-size:13px" href="{WebUtility.HtmlEncode(unsubscribe)}">Unsubscribe</a>"""
            : "";
        if (DateTime.TryParseExact(date, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            date = local.ToString("d MMM yyyy 'at' h:mm tt", CultureInfo.InvariantCulture);
        var expiry = date.Length == 0 ? "" : $"Valid until {WebUtility.HtmlEncode(date)} (Colombo time)";
        return $"""
            <h1 style="margin:0 0 10px;font:normal 32px/38px Georgia,serif">Welcome, {WebUtility.HtmlEncode(name)}!</h1>
            <p style="margin:0 0 22px">Thank you for joining Lotus Grove Rewards.</p>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#103e35;border:2px solid #c49548">
            <tr><td align="center" style="padding:24px 12px;color:#fffaf0">
            <div style="letter-spacing:3px;color:#f3ce82;font:bold 11px/18px Arial,sans-serif">YOUR WELCOME GIFT</div>
            <h2 style="margin:10px 0 16px;font:normal 25px/31px Georgia,serif">{WebUtility.HtmlEncode(title)}</h2>
            <div style="display:inline-block;padding:10px 16px;background:#f9dfa6;color:#103e35;font:bold 22px/28px 'Courier New',monospace;letter-spacing:2px">{WebUtility.HtmlEncode(code)}</div>
            <div style="margin-top:14px;font:13px/20px Arial,sans-serif">{expiry}</div>
            </td></tr></table>
            <p style="margin:20px auto 12px;max-width:365px">On your next visit, show this code to the cashier before you pay.</p>
            {optOut}
            """;
    }
}

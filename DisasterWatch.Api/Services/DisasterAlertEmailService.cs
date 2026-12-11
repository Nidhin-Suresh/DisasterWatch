using System.Globalization;
using System.Net;
using System.Text;
using DisasterWatch.Api.Models;
using DisasterWatch.Api.Services.Interfaces;

namespace DisasterWatch.Api.Services;

public class DisasterAlertEmailService
    : IDisasterAlertEmailService
{
    private const int MaxDisplayedAlerts = 10;

    private readonly IEmailService _emailService;

    private readonly IConfiguration _configuration;

    public DisasterAlertEmailService(
        IEmailService emailService,
        IConfiguration configuration)
    {
        _emailService = emailService;
        _configuration = configuration;
    }

    // Send an individual disaster alert email.

    public Task SendAlertEmailAsync(
        ApplicationUser user,
        SavedLocation location,
        DisasterEvent disaster,
        Alert alert,
        CancellationToken cancellationToken = default)
    {
        var items = new List<DisasterAlertEmailItem>
        {
            new DisasterAlertEmailItem(
                alert,
                location,
                disaster)
        };

        return SendGroupedAlertEmailAsync(
            user,
            items,
            cancellationToken);
    }

    // Send one email containing all newly generated
    // alerts for a particular user.

    public async Task SendGroupedAlertEmailAsync(
        ApplicationUser user,
        IReadOnlyList<DisasterAlertEmailItem> alerts,
        CancellationToken cancellationToken = default)
    {
        if (!user.IsActive ||
            !user.EmailConfirmed ||
            string.IsNullOrWhiteSpace(user.Email) ||
            alerts.Count == 0)
        {
            return;
        }

        // Additional ownership validation.

        var ownedAlerts = alerts
            .Where(item =>
                item.Location.UserId == user.Id &&
                item.Alert.SavedLocationId ==
                    item.Location.Id &&
                item.Alert.DisasterEventId ==
                    item.Disaster.Id)
            .OrderByDescending(item =>
                item.Disaster.OccurredAt)
            .ThenByDescending(item =>
                item.Alert.Id)
            .ToList();

        if (ownedAlerts.Count == 0)
        {
            return;
        }

        var totalAlerts = ownedAlerts.Count;

        var totalLocations = ownedAlerts
            .Select(item => item.Location.Id)
            .Distinct()
            .Count();

        var displayedAlerts = ownedAlerts
            .Take(MaxDisplayedAlerts)
            .ToList();

        var remainingAlerts =
            totalAlerts - displayedAlerts.Count;

        var isGrouped = totalAlerts > 1;

        var recipientName =
            string.IsNullOrWhiteSpace(user.FullName)
                ? "DisasterWatch User"
                : user.FullName;

        var safeName = Encode(recipientName);

        var clientBaseUrl =
            (_configuration["Client:BaseUrl"] ??
             "http://localhost:4200")
            .TrimEnd('/');

        var alertsUrl = $"{clientBaseUrl}/alerts";

        var safeAlertsUrl = Encode(alertsUrl);

        var firstLocationName =
            ownedAlerts[0].Location.Name
                .Replace("\r", " ")
                .Replace("\n", " ");

        var subject = isGrouped
            ? $"DisasterWatch: {totalAlerts} New Disaster Alerts"
            : $"DisasterWatch Alert: Event near {firstLocationName}";

        var heading = isGrouped
            ? $"{totalAlerts} New Disaster Alerts"
            : "New Disaster Alert";

        var description = isGrouped
            ? "Multiple reported disaster events have matched your saved monitoring locations."
            : "A reported disaster event has been detected within your saved monitoring area.";

        var introduction = isGrouped
            ? "Here is a summary of your newly generated disaster alerts."
            : "DisasterWatch has identified a reported disaster event near one of your saved locations.";

        var buttonText = isGrouped
            ? "View All Disaster Alerts"
            : "View Disaster Alerts";

        // Summary statistics are displayed only
        // when multiple alerts are included.

        var summaryHtml = isGrouped
            ? $"""
                <table role="presentation"
                       width="100%"
                       cellspacing="0"
                       cellpadding="0"
                       style="margin:24px 0;">

                    <tr>
                        <td width="48%"
                            align="center"
                            style="background:#f1f5f9;
                                   border:1px solid #e2e8f0;
                                   border-radius:8px;
                                   padding:20px 10px;">

                            <div style="font-size:30px;
                                        font-weight:700;
                                        color:#172554;">
                                {totalAlerts}
                            </div>

                            <div style="font-size:13px;
                                        color:#64748b;
                                        margin-top:6px;">
                                New alerts
                            </div>

                        </td>

                        <td width="4%">&nbsp;</td>

                        <td width="48%"
                            align="center"
                            style="background:#f1f5f9;
                                   border:1px solid #e2e8f0;
                                   border-radius:8px;
                                   padding:20px 10px;">

                            <div style="font-size:30px;
                                        font-weight:700;
                                        color:#172554;">
                                {totalLocations}
                            </div>

                            <div style="font-size:13px;
                                        color:#64748b;
                                        margin-top:6px;">
                                Saved locations
                            </div>

                        </td>
                    </tr>

                </table>
                """
            : string.Empty;

        var alertCards = new StringBuilder();

        var textBuilder = new StringBuilder();

        textBuilder.AppendLine(
            $"DisasterWatch - {heading}");

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            $"Hello {recipientName},");

        textBuilder.AppendLine();

        textBuilder.AppendLine(description);

        textBuilder.AppendLine();

        if (isGrouped)
        {
            textBuilder.AppendLine(
                $"Total new alerts: {totalAlerts}");

            textBuilder.AppendLine(
                $"Saved locations: {totalLocations}");

            textBuilder.AppendLine();
        }

        for (var index = 0;
             index < displayedAlerts.Count;
             index++)
        {
            var item = displayedAlerts[index];

            alertCards.Append(
                BuildAlertCard(
                    item,
                    index + 1,
                    isGrouped));

            AppendPlainTextAlert(
                textBuilder,
                item,
                index + 1,
                isGrouped);
        }

        var remainingHtml = string.Empty;

        if (remainingAlerts > 0)
        {
            var remainingMessage =
                $"Showing the {displayedAlerts.Count} most recent events. " +
                $"{remainingAlerts} additional alerts are available in your DisasterWatch account.";

            remainingHtml = $"""
                <div style="background:#eff6ff;
                            border:1px solid #bfdbfe;
                            border-radius:8px;
                            padding:16px;
                            margin:20px 0;
                            text-align:center;">

                    <p style="margin:0;
                              color:#1e40af;
                              font-size:13px;
                              line-height:1.7;">

                        {Encode(remainingMessage)}

                    </p>

                </div>
                """;

            textBuilder.AppendLine(
                remainingMessage);

            textBuilder.AppendLine();
        }

        var htmlContent = $"""
            <!DOCTYPE html>
            <html lang="en">

            <head>
                <meta charset="UTF-8">

                <meta name="viewport"
                      content="width=device-width, initial-scale=1.0">

                <title>DisasterWatch Alert</title>
            </head>

            <body style="margin:0;
                         padding:24px 12px;
                         background:#f1f5f9;
                         font-family:Arial,sans-serif;
                         color:#334155;">

                <table role="presentation"
                       width="100%"
                       cellspacing="0"
                       cellpadding="0">

                    <tr>
                        <td align="center">

                            <table role="presentation"
                                   width="100%"
                                   cellspacing="0"
                                   cellpadding="0"
                                   style="max-width:600px;
                                          background:#ffffff;
                                          border:1px solid #e2e8f0;
                                          border-radius:12px;
                                          overflow:hidden;">

                                <tr>
                                    <td style="background:#111827;
                                               padding:28px;
                                               color:#ffffff;">

                                        <h1 style="margin:0 0 8px;
                                                   font-size:26px;">
                                            DisasterWatch
                                        </h1>

                                        <p style="margin:0;
                                                  font-size:13px;
                                                  color:#cbd5e1;">

                                            Disaster Monitoring
                                            &amp; Alert System

                                        </p>

                                    </td>
                                </tr>

                                <tr>
                                    <td style="padding:28px;">

                                        <div style="background:#fef2f2;
                                                    border:1px solid #fecaca;
                                                    border-left:4px solid #dc2626;
                                                    border-radius:8px;
                                                    padding:18px;
                                                    margin-bottom:24px;">

                                            <h2 style="margin:0 0 8px;
                                                       color:#b91c1c;
                                                       font-size:21px;">

                                                {heading}

                                            </h2>

                                            <p style="margin:0;
                                                      color:#991b1b;
                                                      font-size:14px;
                                                      line-height:1.6;">

                                                {description}

                                            </p>

                                        </div>

                                        <p style="font-size:15px;
                                                  line-height:1.7;">

                                            Hello {safeName},

                                        </p>

                                        <p style="font-size:14px;
                                                  line-height:1.7;">

                                            {introduction}

                                        </p>

                                        {summaryHtml}

                                        {alertCards}

                                        {remainingHtml}

                                        <div style="text-align:center;
                                                    margin:28px 0;">

                                            <a href="{safeAlertsUrl}"
                                               style="display:inline-block;
                                                      background:#2563eb;
                                                      color:#ffffff;
                                                      text-decoration:none;
                                                      font-size:14px;
                                                      font-weight:600;
                                                      padding:14px 28px;
                                                      border-radius:7px;">

                                                {buttonText}

                                            </a>

                                        </div>

                                        <div style="background:#f8fafc;
                                                    border:1px solid #e2e8f0;
                                                    border-radius:8px;
                                                    padding:16px;">

                                            <p style="margin:0;
                                                      color:#475569;
                                                      font-size:12px;
                                                      line-height:1.7;">

                                                Monitor official emergency
                                                advisories and follow
                                                instructions from local
                                                authorities.

                                                DisasterWatch is an
                                                informational monitoring
                                                platform and not an official
                                                emergency warning service.

                                                Reported event locations
                                                and times may be approximate.

                                            </p>

                                        </div>

                                    </td>
                                </tr>

                                <tr>
                                    <td style="background:#f1f5f9;
                                               padding:22px;
                                               text-align:center;
                                               border-top:1px solid #e2e8f0;">

                                        <p style="margin:0 0 8px;
                                                  font-size:14px;
                                                  font-weight:600;
                                                  color:#475569;">

                                            DisasterWatch

                                        </p>

                                        <p style="margin:0;
                                                  font-size:12px;
                                                  line-height:1.6;
                                                  color:#64748b;">

                                            This is an automated
                                            disaster alert notification.

                                            You received this email because
                                            reported disaster events matched
                                            your saved monitoring locations.

                                        </p>

                                    </td>
                                </tr>

                            </table>

                        </td>
                    </tr>

                </table>

            </body>
            </html>
            """;

        textBuilder.AppendLine(
            "View your disaster alerts:");

        textBuilder.AppendLine(alertsUrl);

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "Monitor official emergency advisories and follow instructions from local authorities.");

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "DisasterWatch is an informational monitoring platform and not an official emergency warning service.");

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "Reported event locations and times may be approximate.");

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            "This is an automated notification from DisasterWatch.");

        await _emailService.SendEmailAsync(
            recipientEmail: user.Email,
            recipientName: recipientName,
            subject: subject,
            htmlContent: htmlContent,
            textContent: textBuilder.ToString(),
            cancellationToken: cancellationToken);
    }

    // Construct an individual alert card.

    private static string BuildAlertCard(
        DisasterAlertEmailItem item,
        int index,
        bool isGrouped)
    {
        var alert = item.Alert;

        var location = item.Location;

        var disaster = item.Disaster;

        var title =
            string.IsNullOrWhiteSpace(disaster.Title)
                ? "Reported disaster event"
                : disaster.Title;

        if (isGrouped)
        {
            title = $"{index}. {title}";
        }

        var rows = new StringBuilder();

        rows.Append(
            BuildDetailRow(
                "Disaster type",
                DisplayValue(disaster.Type)));

        if (disaster.Magnitude.HasValue)
        {
            rows.Append(
                BuildDetailRow(
                    "Magnitude",
                    FormatNumber(
                        disaster.Magnitude.Value)));
        }

        rows.Append(
            BuildDetailRow(
                "Saved location",
                location.Name));

        rows.Append(
            BuildDetailRow(
                "Distance",
                $"{FormatNumber(alert.DistanceKm, "0.00")} km",
                highlight: true));

        rows.Append(
            BuildDetailRow(
                "Monitoring radius",
                $"{FormatNumber(location.AlertRadiusKm)} km"));

        rows.Append(
            BuildDetailRow(
                "Data source",
                DisplayValue(disaster.Source)));

        rows.Append(
            BuildDetailRow(
                "Event time",
                FormatEventTime(
                    disaster.OccurredAt)));

        rows.Append(
            BuildDetailRow(
                "Alert generated",
                FormatAlertTime(
                    alert.CreatedAt),
                lastRow: true));

        return $"""
            <div style="border:1px solid #e2e8f0;
                        border-radius:8px;
                        padding:20px;
                        margin:20px 0;">

                <h3 style="margin:0 0 16px;
                           font-size:18px;
                           line-height:1.5;
                           color:#172554;">

                    {Encode(title)}

                </h3>

                <table role="presentation"
                       width="100%"
                       cellspacing="0"
                       cellpadding="0"
                       style="font-size:14px;">

                    {rows}

                </table>

            </div>
            """;
    }

    // Construct a reusable email detail row.

    private static string BuildDetailRow(
        string label,
        string value,
        bool highlight = false,
        bool lastRow = false)
    {
        var border = lastRow
            ? string.Empty
            : "border-bottom:1px solid #e2e8f0;";

        var valueColor = highlight
            ? "#b91c1c"
            : "#1e293b";

        return $"""
            <tr>

                <td width="40%"
                    style="padding:12px 8px 12px 0;
                           color:#64748b;
                           vertical-align:top;
                           {border}">

                    {Encode(label)}

                </td>

                <td width="60%"
                    style="padding:12px 0;
                           color:{valueColor};
                           font-weight:600;
                           text-align:right;
                           overflow-wrap:anywhere;
                           {border}">

                    {Encode(value)}

                </td>

            </tr>
            """;
    }

    // Construct the plain-text version of an alert.

    private static void AppendPlainTextAlert(
        StringBuilder builder,
        DisasterAlertEmailItem item,
        int index,
        bool isGrouped)
    {
        var disaster = item.Disaster;

        var location = item.Location;

        var alert = item.Alert;

        builder.AppendLine(
            "----------------------------------------");

        var title =
            string.IsNullOrWhiteSpace(disaster.Title)
                ? "Reported disaster event"
                : disaster.Title;

        builder.AppendLine(
            isGrouped
                ? $"{index}. {title}"
                : title);

        builder.AppendLine(
            $"Type: {DisplayValue(disaster.Type)}");

        if (disaster.Magnitude.HasValue)
        {
            builder.AppendLine(
                $"Magnitude: {FormatNumber(disaster.Magnitude.Value)}");
        }

        builder.AppendLine(
            $"Saved location: {location.Name}");

        builder.AppendLine(
            $"Distance: {FormatNumber(alert.DistanceKm, "0.00")} km");

        builder.AppendLine(
            $"Monitoring radius: {FormatNumber(location.AlertRadiusKm)} km");

        builder.AppendLine(
            $"Data source: {DisplayValue(disaster.Source)}");

        builder.AppendLine(
            $"Event time: {FormatEventTime(disaster.OccurredAt)}");

        builder.AppendLine(
            $"Alert generated: {FormatAlertTime(alert.CreatedAt)}");

        builder.AppendLine();
    }

    private static string Encode(string? value)
    {
        return WebUtility.HtmlEncode(
            value ?? string.Empty);
    }

    private static string DisplayValue(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? "Not available"
            : value;
    }

    private static string FormatNumber(
        double value,
        string format = "0.##")
    {
        return value.ToString(
            format,
            CultureInfo.InvariantCulture);
    }

    private static string FormatEventTime(
        DateTimeOffset value)
    {
        return value
            .ToUniversalTime()
            .ToString(
                "dd MMMM yyyy, HH:mm 'UTC'",
                CultureInfo.InvariantCulture);
    }

    private static string FormatAlertTime(
        DateTime value)
    {
        // Alert timestamps are stored in UTC.

        var utcValue =
            value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(
                    value,
                    DateTimeKind.Utc)
                : value.ToUniversalTime();

        return utcValue.ToString(
            "dd MMMM yyyy, HH:mm 'UTC'",
            CultureInfo.InvariantCulture);
    }
}
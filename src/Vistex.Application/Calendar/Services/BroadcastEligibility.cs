namespace Vistex.Application.Calendar.Services;

/// <summary>
/// Which calendar rows may expose a Watch CTA. Document/data prints are excluded;
/// Speaks / press conferences / FOMC press-style events are included.
/// </summary>
public static class BroadcastEligibility
{
    public static bool IsEligible(string title, string? eventType)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        var lower = title.Trim().ToLowerInvariant();
        if (IsDocumentOrDataPrint(lower))
        {
            return false;
        }

        var type = (eventType ?? string.Empty).Trim().ToLowerInvariant();
        if (type == "speech")
        {
            return true;
        }

        return lower.Contains("speaks", StringComparison.Ordinal)
            || lower.Contains("speech", StringComparison.Ordinal)
            || lower.Contains("press conference", StringComparison.Ordinal)
            || lower.Contains("jackson hole", StringComparison.Ordinal)
            || (lower.Contains("fomc", StringComparison.Ordinal)
                && (lower.Contains("press", StringComparison.Ordinal)
                    || lower.Contains("speak", StringComparison.Ordinal)
                    || lower.Contains("chair", StringComparison.Ordinal)));
    }

    private static bool IsDocumentOrDataPrint(string lower)
    {
        if (lower.Contains("votes", StringComparison.Ordinal))
        {
            return true;
        }

        if (lower.Contains("monetary policy report", StringComparison.Ordinal)
            || lower.Contains("monetary policy summary", StringComparison.Ordinal))
        {
            return true;
        }

        if (lower.Contains("monetary policy statement", StringComparison.Ordinal)
            && !lower.Contains("speak", StringComparison.Ordinal))
        {
            return true;
        }

        if (lower.Contains(" m/m", StringComparison.Ordinal)
            || lower.Contains(" y/y", StringComparison.Ordinal)
            || lower.Contains(" q/q", StringComparison.Ordinal))
        {
            return true;
        }

        // Rate prints (not speeches).
        if (lower.Contains("bank rate", StringComparison.Ordinal)
            && !lower.Contains("speak", StringComparison.Ordinal)
            && !lower.Contains("press", StringComparison.Ordinal))
        {
            return true;
        }

        if (lower.Contains("interest rate decision", StringComparison.Ordinal)
            && !lower.Contains("speak", StringComparison.Ordinal)
            && !lower.Contains("press", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }
}

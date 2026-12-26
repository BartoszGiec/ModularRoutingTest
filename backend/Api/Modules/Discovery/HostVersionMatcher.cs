namespace Api.Modules.Discovery;

/// <summary>Minimal version-range matcher (decision 8): ranges like "1.x", "1.2.x", "*".
/// A segment equal to x/X/* is a wildcard; the rest are compared numerically segment by
/// segment, up to the range length. A range longer than the version or containing a
/// non-numeric, non-wildcard segment is incompatible. Zero dependencies.</summary>
public static class HostVersionMatcher
{
    public static bool IsCompatible(string? hostVersion, string? range)
    {
        if (hostVersion is null || range is null)
        {
            return false;
        }

        var rangeSegments = range.Split('.');
        if (rangeSegments.Length == 0 || rangeSegments.Any(string.IsNullOrWhiteSpace))
        {
            return false;
        }

        var versionSegments = hostVersion.Split('.');
        if (versionSegments.Any(string.IsNullOrWhiteSpace) || rangeSegments.Length > versionSegments.Length)
        {
            return false;
        }

        for (var i = 0; i < rangeSegments.Length; i++)
        {
            var segment = rangeSegments[i];
            if (segment is "x" or "X" or "*")
            {
                continue;
            }

            if (!int.TryParse(segment, out var rangePart)
                || !int.TryParse(versionSegments[i], out var versionPart)
                || rangePart != versionPart)
            {
                return false;
            }
        }

        return true;
    }
}

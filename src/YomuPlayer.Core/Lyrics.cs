using System.Text.RegularExpressions;

namespace YomuPlayer.Core;

// Parses LRC timestamped lyrics ([mm:ss.xx] text, one or more tags per line, optional
// [offset:+ms] shift). Metadata tags ([ti:...], [ar:...], [length:...]) and word-level
// <mm:ss.xx> karaoke tags are ignored; a word-timed line keeps its line-start time.
public static partial class LrcParser
{
    [GeneratedRegex(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]")]
    private static partial Regex TimestampRegex();

    [GeneratedRegex(@"\[offset:\s*([+-]?\d+)\s*\]", RegexOptions.IgnoreCase)]
    private static partial Regex OffsetRegex();

    [GeneratedRegex(@"<\d{1,3}:\d{2}(?:[.:]\d{1,3})?>")]
    private static partial Regex WordTagRegex();

    public static IReadOnlyList<SyncedLine> Parse(string? lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc)) return Array.Empty<SyncedLine>();

        long offsetMs = 0;
        var offsetMatch = OffsetRegex().Match(lrc);
        if (offsetMatch.Success && long.TryParse(offsetMatch.Groups[1].Value, out var parsed))
            offsetMs = parsed;

        var lines = new List<SyncedLine>();
        foreach (var rawLine in lrc.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var matches = TimestampRegex().Matches(rawLine);
            if (matches.Count == 0) continue;

            var textStart = matches[^1].Index + matches[^1].Length;
            var text = WordTagRegex().Replace(rawLine[textStart..], "").Trim();
            if (text.Length == 0) continue;

            foreach (Match match in matches)
            {
                var minutes = int.Parse(match.Groups[1].Value);
                var seconds = int.Parse(match.Groups[2].Value);
                var fractionMs = 0;
                if (match.Groups[3].Success)
                {
                    var digits = match.Groups[3].Value;
                    fractionMs = int.Parse(digits) * (digits.Length == 1 ? 100 : digits.Length == 2 ? 10 : 1);
                }
                var time = TimeSpan.FromMilliseconds(minutes * 60_000L + seconds * 1000L + fractionMs - offsetMs);
                if (time < TimeSpan.Zero) time = TimeSpan.Zero;
                lines.Add(new SyncedLine(time, text));
            }
        }

        lines.Sort((a, b) => a.Time.CompareTo(b.Time));
        return lines;
    }
}

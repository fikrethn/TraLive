namespace TraLive.Core;

public sealed record SubtitleCandidate(string Text, long Revision);

/// <summary>Called under the pipeline lock. Keeps growing/overlapping subtitles together without joining unrelated dialogue.</summary>
public sealed class SubtitleBuffer(int settleMs, int blankHoldMs, int maxWaitMs = 1800)
{
    private string _raw = "", _text = "";
    private long _changedAt, _startedAt, _rawChangedAt, _blankAt = -1, _revision, _committed = -1;
    public bool Observe(string raw, long now)
    {
        if (raw.Length == 0)
        {
            if (_blankAt < 0) _blankAt = now;
            if (_text.Length > 0 && now - _blankAt >= blankHoldMs)
            { _raw = _text = ""; _revision++; _committed = -1; return true; }
            return false;
        }
        _blankAt = -1;
        if (raw == _raw)
        {
            if (_text != raw && _text.StartsWith(raw, StringComparison.Ordinal) && now - _rawChangedAt >= Math.Max(500, settleMs * 2))
            { _text = raw; _changedAt = now; _startedAt = now; _revision++; }
            return false;
        }
        _rawChangedAt = now;
        var joined = Join(_text, raw);
        if (_text.Length == 0 || joined == raw && !raw.StartsWith(_text, StringComparison.Ordinal)) _startedAt = now;
        _raw = raw;
        if (joined != _text) { _text = joined; _changedAt = now; _revision++; }
        return false;
    }
    public SubtitleCandidate? Ready(long now)
    {
        if (_text.Length == 0 || _revision == _committed || _blankAt >= 0) return null;
        if (now - _changedAt < settleMs && now - _startedAt < maxWaitMs) return null;
        return new(_text, _revision);
    }
    public bool IsCurrent(SubtitleCandidate candidate) => candidate.Revision == _revision && _text.Length > 0 && _blankAt < 0;
    public void Commit(SubtitleCandidate candidate, long now) { if (IsCurrent(candidate)) { _committed = candidate.Revision; _startedAt = now; } }
    public static string Join(string previous, string current)
    {
        if (previous.Length == 0 || previous == current || current.StartsWith(previous, StringComparison.Ordinal)) return current;
        // A transient missing tail must not replace a fuller subtitle with a fragment.
        if (previous.StartsWith(current, StringComparison.Ordinal) && current.Length >= 4) return previous;
        var left = previous.Split(' '); var right = current.Split(' ');
        for (int count = Math.Min(32, Math.Min(left.Length, right.Length)); count >= 2; count--)
        {
            if (!left.TakeLast(count).SequenceEqual(right.Take(count), StringComparer.Ordinal)) continue;
            var joined = previous + " " + string.Join(" ", right.Skip(count));
            return joined.Length <= 600 ? joined.TrimEnd() : current;
        }
        return current;
    }
}

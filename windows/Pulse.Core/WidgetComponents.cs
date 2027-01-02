namespace Pulse.Core;

/// <summary>
/// Keeps draft component row order stable while toggling visibility.
/// Only enabled names are serialized to the comma-separated Parts contract.
/// Mirrors mac/WidgetComponents.swift.
/// </summary>
public sealed class WidgetComponents
{
    public static readonly string[] Names =
        ["Earnings", "Growth", "Chart", "Top apps", "Goal", "Metrics"];

    private readonly List<string> _rows;
    private readonly HashSet<string> _enabled;

    public WidgetComponents(string parts = "")
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var visible = new List<string>();
        if (!string.IsNullOrWhiteSpace(parts))
        {
            foreach (var raw in parts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Names.Contains(raw, StringComparer.Ordinal) && seen.Add(raw))
                {
                    visible.Add(raw);
                }
            }
        }

        _rows = [.. visible, .. Names.Where(n => !seen.Contains(n))];
        _enabled = seen;
    }

    public IReadOnlyList<string> Rows => _rows;

    public string Parts => string.Join(",", _rows.Where(IsEnabled));

    public bool IsEnabled(string name) => _enabled.Contains(name);

    public void SetEnabled(string name, bool on)
    {
        if (!_rows.Contains(name, StringComparer.Ordinal)) return;
        if (on) _enabled.Add(name);
        else _enabled.Remove(name);
    }

    /// <summary>
    /// Returns the adjacent visible component in the given direction (-1 up, +1 down),
    /// skipping hidden rows so they stay anchored in place.
    /// </summary>
    public string? Neighbor(string name, int step)
    {
        if (step != -1 && step != 1) return null;
        var visible = _rows.Where(IsEnabled).ToList();
        var index = visible.IndexOf(name);
        if (index < 0) return null;
        var target = index + step;
        return target >= 0 && target < visible.Count ? visible[target] : null;
    }

    /// <summary>
    /// Swaps the component with its adjacent visible neighbor, leaving hidden rows anchored.
    /// </summary>
    public void Move(string name, int step)
    {
        var other = Neighbor(name, step);
        if (other is null) return;
        var from = _rows.IndexOf(name);
        var to = _rows.IndexOf(other);
        if (from < 0 || to < 0) return;
        (_rows[from], _rows[to]) = (_rows[to], _rows[from]);
    }

    public WidgetComponents Clone() => new(Parts);
}

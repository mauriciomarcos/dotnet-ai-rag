namespace WebBlazor.Services;

public sealed class RecentActivityItem
{
    public required string Name { get; init; }
    public required string Kind { get; init; }
    public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.Now;
}

public sealed class RecentActivityStore
{
    private readonly object _gate = new();
    private readonly List<RecentActivityItem> _items =
    [
        new() { Name = "politica_ti", Kind = "ingestão", UpdatedAt = DateTimeOffset.Now.AddMinutes(-42) },
        new() { Name = "Consulta · plano de saúde", Kind = "consulta", UpdatedAt = DateTimeOffset.Now.AddHours(-2) },
        new() { Name = "Manual_Corporativo_RH_TI_2026.pdf", Kind = "arquivo", UpdatedAt = DateTimeOffset.Now.AddDays(-1) }
    ];

    public IReadOnlyList<RecentActivityItem> GetRecent(int take = 8)
    {
        lock (_gate)
        {
            return _items
                .OrderByDescending(i => i.UpdatedAt)
                .Take(take)
                .ToList();
        }
    }

    public void Add(string name, string kind)
    {
        lock (_gate)
        {
            _items.RemoveAll(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
            _items.Insert(0, new RecentActivityItem
            {
                Name = name,
                Kind = kind,
                UpdatedAt = DateTimeOffset.Now
            });

            if (_items.Count > 30)
            {
                _items.RemoveRange(30, _items.Count - 30);
            }
        }
    }
}

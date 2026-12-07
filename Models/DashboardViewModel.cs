namespace DemoMVC1.Models;

public sealed record DashboardLink(string Title, string Description, string Controller, string Action);

public sealed record DashboardViewModel(
    string Role,
    string Title,
    string Description,
    bool IsDemoAccount,
    IReadOnlyList<DashboardLink> Links);

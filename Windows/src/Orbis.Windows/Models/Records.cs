using System;
using System.Collections.Generic;

namespace Orbis.Windows.Models;

public sealed record SessionTab(string Url, string Title, bool IsPrivate);
public sealed record HistoryEntry(string Url, string Title, DateTimeOffset VisitedAt);
public sealed record Bookmark(string Url, string Title);
public sealed record Shortcut(string Title, string Url, string? IconUrl = null);
public sealed record Suggestion(string Title, string Url);

public sealed class SessionData
{
    public List<SessionTab> Tabs { get; set; } = new();
    public string? ActiveUrl { get; set; }
}

public sealed class Settings
{
    public string Theme { get; set; } = "System";   // Light / Dark / System
    public string SearchEngine { get; set; } = "https://www.google.com/search?q={0}";
    public string HomeUrl { get; set; } = "https://www.google.com";
    public bool RestoreSession { get; set; } = true;
    public bool AdBlockEnabled { get; set; } = true;
    public bool AutoTranslate { get; set; } = true;
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 13;
    public int CornerRadius { get; set; } = 8;
    public List<Shortcut> Shortcuts { get; set; } = new();
}
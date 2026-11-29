using System;

namespace Orbis.Windows.Models;

/// <summary>A space / tab group. Maps to a WebView2 profile name in a later phase.</summary>
public sealed record Space(Guid Id, string Name, string ProfileName)
{
    public static Space Default { get; } = new(Guid.Parse("00000000-0000-0000-0000-000000000001"), "Default", "Default");
}
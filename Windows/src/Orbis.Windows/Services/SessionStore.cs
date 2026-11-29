using System.Collections.Generic;
using Orbis.Windows.Models;

namespace Orbis.Windows.Services;

/// <summary>Last session's tabs, for restore-on-launch.</summary>
public sealed class SessionStore
{
    private readonly string _path = JsonStore.AppData("session.json");
    private readonly object _gate = new();

    public SessionData Data { get; private set; } = new();

    public SessionStore()
    {
        Data = JsonStore.Load(_path, new SessionData());
    }

    public void Save(SessionData data)
    {
        lock (_gate)
        {
            Data = data;
            JsonStore.Save(_path, data);
        }
    }
}
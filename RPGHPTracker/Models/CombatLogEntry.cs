using System;

namespace RPGHPTracker.Models;

public sealed record CombatLogEntry(
    DateTime Timestamp,
    string EnemyName,
    string ActionLabel,
    string Details,
    string AccentHex)
{
    public string TimeText => Timestamp.ToString("HH:mm:ss");
}

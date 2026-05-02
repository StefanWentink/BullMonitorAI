namespace BullMonitor.Data.Abstractions.Enums;

/// <summary>Thesis integrity classification for a held portfolio position.</summary>
public enum ThesisStatus
{
    /// <summary>No threshold breaches — the original buy thesis remains supported.</summary>
    Intact,

    /// <summary>One threshold breach — monitor closely but no immediate action required.</summary>
    Watch,

    /// <summary>Two or more threshold breaches — the thesis is broken; consider exiting.</summary>
    Exit,
}

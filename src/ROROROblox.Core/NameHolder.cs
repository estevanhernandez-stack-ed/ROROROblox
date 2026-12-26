namespace ROROROblox.Core;

/// <summary>
/// Who owns the singleton name when this holder does not. The two kinds mean opposite things:
/// a compatible tool keeps multi-instance working, Roblox itself ends it.
/// </summary>
public enum NameHolder
{
    /// <summary>Nobody, or this holder itself.</summary>
    None,

    /// <summary>Another RoRoRo or a compatible tool, holding the name as a Mutex.</summary>
    CompatibleTool,

    /// <summary>Roblox, holding the name as an Event.</summary>
    Roblox,
}

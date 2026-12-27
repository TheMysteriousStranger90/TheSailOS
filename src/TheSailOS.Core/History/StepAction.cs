namespace TheSailOS.Core.History;

/// <summary>What a step was, for people.</summary>
public enum StepAction
{
    Create,
    Write,
    Delete,
    Rename,
    Move,
    Trash,

    /// <summary>Something came back from the trash.</summary>
    Untrash,
    EmptyTrash,
    Setting,

    /// <summary>The settings of the desktop of a user.</summary>
    Preferences,
    Snapshot,
    Undo,
    Redo,
    Restore,
}

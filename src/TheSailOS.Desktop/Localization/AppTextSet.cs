namespace TheSailOS.Desktop.Localization;

/// <summary>The texts of the applications in one language. Every property is required, as in <see cref="TextSet"/>.</summary>
public sealed partial class AppTextSet
{
    public required string Files { get; init; }

    public required string FilesHint { get; init; }

    public required string Terminal { get; init; }

    public required string TerminalHint { get; init; }

    public required string Editor { get; init; }

    public required string EditorHint { get; init; }

    public required string Images { get; init; }

    public required string ImagesHint { get; init; }

    public required string Monitor { get; init; }

    public required string MonitorHint { get; init; }

    public required string Log { get; init; }

    public required string LogHint { get; init; }

    public required string DisksApp { get; init; }

    public required string DisksHint { get; init; }

    public required string Calculator { get; init; }

    public required string CalculatorHint { get; init; }

    public required string NewTab { get; init; }

    public required string Open { get; init; }

    public required string Home { get; init; }

    public required string Documents { get; init; }

    public required string Downloads { get; init; }

    public required string Disk { get; init; }

    public required string Trash { get; init; }

    public required string Back { get; init; }

    public required string Forward { get; init; }

    public required string Up { get; init; }

    public required string SearchHere { get; init; }

    public required string NewFolder { get; init; }

    public required string NewFolderName { get; init; }

    public required string NewFile { get; init; }

    public required string NewFileName { get; init; }

    public required string Copy { get; init; }

    public required string Cut { get; init; }

    public required string Paste { get; init; }

    public required string Rename { get; init; }

    public required string MoveToTrash { get; init; }

    public required string RestoreFile { get; init; }

    public required string EmptyTrash { get; init; }

    public required string EmptyTrashQuestion { get; init; }

    public required string DeleteForGood { get; init; }

    public required string CannotBeUndone { get; init; }

    public required string ShowHidden { get; init; }

    public required string Reload { get; init; }

    public required string Size { get; init; }

    public required string Kind { get; init; }

    public required string EmptyFolder { get; init; }

    public required string ItemCount { get; init; }

    public required string SelectedCount { get; init; }

    public required string OpenInEditor { get; init; }

    public required string TerminalHere { get; init; }

    public required string CommandRunning { get; init; }

    public required string CommandWillEnd { get; init; }

    public required string Untitled { get; init; }

    public required string LineAndColumn { get; init; }

    public required string CloseWithoutSaving { get; init; }

    public required string DoNotSave { get; init; }

    public required string ReplaceFile { get; init; }

    public required string Replace { get; init; }

    public required string Saved { get; init; }

    public required string FilePath { get; init; }

    public required string NameNeeded { get; init; }

    public required string FileTooLarge { get; init; }

    public required string Undo { get; init; }

    public required string Redo { get; init; }

    public required string Find { get; init; }

    public required string ReplaceWith { get; init; }

    public required string ReplaceAll { get; init; }

    public required string ReplacedCount { get; init; }

    public required string TextNotFound { get; init; }

    public required string Fit { get; init; }

    public required string UseAsWallpaper { get; init; }

    public required string NoPicture { get; init; }

    public required string Processor { get; init; }

    public required string Memory { get; init; }

    public required string MemoryUse { get; init; }

    public required string Load { get; init; }

    public required string ProcessorTime { get; init; }

    public required string StopProcess { get; init; }

    public required string LogNeedsAdministrator { get; init; }

    public required string ReadLog { get; init; }

    public required string ImportantOnly { get; init; }

    public required string FilterLog { get; init; }

    public required string EventCount { get; init; }

    public required string FreeOf { get; init; }

    public required string LargestDirectories { get; init; }

    public required string SetUpDisk { get; init; }

    public required string EraseDisk { get; init; }

    public required string EraseDiskHint { get; init; }

    public required string Erase { get; init; }

    public required string DiskReady { get; init; }

    public required string Screenshot { get; init; }

    public required string ScreenshotSaved { get; init; }

    public required string History { get; init; }

    /// <summary>The names of <see cref="Apps.Common.FileKind"/> in its order.</summary>
    public required IReadOnlyList<string> KindNames { get; init; }

    /// <summary>The names of <see cref="Core.Processes.ProcessKind"/> in its order.</summary>
    public required IReadOnlyList<string> ProcessKinds { get; init; }

    /// <summary>The names of <see cref="Core.Logging.EventLevel"/> in its order.</summary>
    public required IReadOnlyList<string> LevelNames { get; init; }
}

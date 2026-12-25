namespace Cells.Core;

public static partial class AppPaths
{
    // One instance per data folder, so a test copy with CELLS_DATA_DIR can run next to the real one.
    public static string SyncName(string kind) => $@"Local\Cells.{StableHash(DataDir.ToLowerInvariant()):x8}.{kind}";

    public static void Signal(string kind)
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(SyncName(kind));
            ev.Set();
        }
        catch (WaitHandleCannotBeOpenedException) { }
    }
}

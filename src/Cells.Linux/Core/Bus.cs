using Tmds.DBus.Protocol;

namespace Cells.Core;

// D-Bus connections shared by the providers and the daemon, reopened after the bus or a service restarts.
static class Bus
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    static readonly object gate = new();
    static DBusConnection? system, session;

    public static DBusConnection System() => Get(ref system, DBusAddress.System);
    public static DBusConnection Session() => Get(ref session, DBusAddress.Session);

    static DBusConnection Get(ref DBusConnection? slot, string? address)
    {
        lock (gate)
        {
            if (slot != null) return slot;
            var c = new DBusConnection(address ?? throw new InvalidOperationException("No D-Bus address"));
            try { Wait(c.ConnectAsync().AsTask()); }
            catch
            {
                c.Dispose();
                throw;
            }
            return slot = c;
        }
    }

    // Forgets a broken connection. Errors a service replied with leave it usable.
    public static void Failed(Exception ex)
    {
        if (ex is DBusErrorReplyException) return;
        lock (gate)
        {
            system?.Dispose();
            session?.Dispose();
            system = session = null;
        }
    }

    public static void Wait(Task task) => task.WaitAsync(Patience).GetAwaiter().GetResult();
    public static T Wait<T>(Task<T> task) => task.WaitAsync(Patience).GetAwaiter().GetResult();

    public static MessageBuffer Message(DBusConnection c, string service, string path, string member, string iface,
        string? signature = null, Body? body = null)
    {
        var w = c.GetMessageWriter();
        try
        {
            w.WriteMethodCallHeader(service, path, iface, member, signature, MessageFlags.None);
            body?.Invoke(ref w);
            return w.CreateMessage();
        }
        finally { w.Dispose(); }
    }

    public delegate void Body(ref MessageWriter writer);
}

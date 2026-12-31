using System;
using System.Threading;

/// Keeps two engines in memory: the one that is heard, and the next one. A file is read on another thread, so that getting
/// into a car never stops the picture. The rooms for the sound are used again and again.
public sealed class EngineShelf
{
    sealed class Place
    {
        public string id; public byte[] file = Array.Empty<byte>(); public int size; public short[] room = Array.Empty<short>();
        public volatile EngineVoice.Bank bank; public volatile bool reading; public volatile string fault; public int used;
    }

    readonly Place[] places = { new Place(), new Place() };
    int time;

    public bool Has(string id) => places[0].id == id || places[1].id == id;

    /// The engine, or null while it is not ready.
    public EngineVoice.Bank Get(string id)
    {
        foreach (var p in places) if (p.id == id && !p.reading) { p.used = ++time; return p.bank; }
        return null;
    }

    /// What went wrong with a file, once.
    public string Fault() { foreach (var p in places) if (!p.reading && p.fault != null) { string f = p.fault; p.fault = null; return f; } return null; }

    /// Begins to read this engine, if it is not here yet. size: bytes of its file; copy: writes them into a room that is large
    /// enough. heard: engines that are still played and must stay. False: there is no room now, ask again later.
    public bool Want(string id, int size, Action<byte[]> copy, Func<EngineVoice.Bank, bool> heard)
    {
        Place free = null;
        foreach (var p in places)
        {
            if (p.id == id) return true;
            if (p.reading || p.bank != null && heard(p.bank)) continue;
            if (free == null || p.used < free.used) free = p;
        }
        if (free == null) return false;
        free.id = id; free.used = ++time; free.bank = null; free.fault = null; free.size = size;
        if (free.file.Length < size) free.file = new byte[size + size / 8];
        copy(free.file);
        free.reading = true;
        if (!ThreadPool.QueueUserWorkItem(Read, free)) Read(free);
        return true;
    }

    static void Read(object o)
    {
        var p = (Place)o;
        try
        {
            if (!EngineFile.Is(p.file, p.size)) throw new ArgumentException("not an engine file");
            int n = EngineFile.Samples(p.file);
            if (p.room.Length < n) p.room = new short[n + n / 8];
            p.bank = EngineFile.Read(p.file, p.size, p.room);
        }
        catch (Exception e) { p.bank = null; p.fault = p.id + ": " + e.Message; }
        p.reading = false;
    }
}

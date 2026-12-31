using System;

/// Reads one engine (Assets/Audio/Engine/<name>.bytes, written by Tools/audio/engines/pack.py): the table of its turns and the
/// sound itself, 4 bits per sample. About 90 seconds of sound are ready in a few hundredths of a second, on any thread.
public static class EngineFile
{
    public const int Order = 10;                           // the next sample is guessed from this many before it
    const int Head = 4 + 4 + 4 + 16, PartSize = 28, ClipSize = 20, PieceSize = 12 + 4 * Order;

    static readonly int[] Steps =
    {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307,
        337, 371, 408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358,
        5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767
    };
    static readonly int[] Move = { -1, -1, -1, -1, 2, 4, 6, 8 };

    public static bool Is(byte[] f, int size) => size > Head && f[0] == 'U' && f[1] == 'Z' && f[2] == 'E' && f[3] == '2';
    /// Samples that room needs.
    public static int Samples(byte[] f) => BitConverter.ToInt32(f, 4);

    /// The engine in the first size bytes of f. Its sound goes to room, which may be longer than needed and is kept by the engine.
    public static EngineVoice.Bank Read(byte[] f, int size, short[] room)
    {
        if (!Is(f, size)) throw new ArgumentException("not an engine file");
        int samples = Samples(f); float margin = BitConverter.ToSingle(f, 8);
        int parts = BitConverter.ToInt32(f, 12), clips = BitConverter.ToInt32(f, 16), links = BitConverter.ToInt32(f, 20), pieces = BitConverter.ToInt32(f, 24);
        if (room.Length < samples) throw new ArgumentException("engine file: too little room");
        int at = Head; var part = new EngineVoice.Part[parts]; var clip = new EngineVoice.Clip[clips]; var link = new byte[links];
        for (int i = 0; i < parts; i++, at += PartSize)
            part[i] = new EngineVoice.Part
            {
                layer = f[at], side = f[at + 1], count = BitConverter.ToUInt16(f, at + 2), rpm = BitConverter.ToSingle(f, at + 4), length = BitConverter.ToInt32(f, at + 8),
                span = BitConverter.ToInt32(f, at + 12), start = BitConverter.ToInt32(f, at + 16), gain = BitConverter.ToSingle(f, at + 20), link = BitConverter.ToInt32(f, at + 24)
            };
        for (int i = 0; i < clips; i++, at += ClipSize)
            clip[i] = new EngineVoice.Clip { kind = f[at], layer = f[at + 1], start = BitConverter.ToInt32(f, at + 4), length = BitConverter.ToInt32(f, at + 8), rate = BitConverter.ToSingle(f, at + 12), gain = BitConverter.ToSingle(f, at + 16) };
        Buffer.BlockCopy(f, at, link, 0, links); at += links;
        int sound = at + pieces * PieceSize; var a = new float[Order];
        for (int i = 0; i < pieces; i++, at += PieceSize)
        {
            int start = BitConverter.ToInt32(f, at), count = BitConverter.ToInt32(f, at + 4), step = BitConverter.ToInt32(f, at + 8), bytes = (count + 1) / 2;
            for (int k = 0; k < Order; k++) a[k] = BitConverter.ToSingle(f, at + 12 + 4 * k);
            if (start < 0 || count < 0 || start + count > samples || sound + bytes > size) throw new ArgumentException("engine file: damaged");
            Piece(f, sound, room, start, count, step, a); sound += bytes;
        }
        return new EngineVoice.Bank(room, part, link, margin, clip);
    }

    static void Piece(byte[] f, int from, short[] x, int start, int count, int step, float[] a)
    {
        float a0 = a[0], a1 = a[1], a2 = a[2], a3 = a[3], a4 = a[4], a5 = a[5], a6 = a[6], a7 = a[7], a8 = a[8], a9 = a[9];
        float h0 = 0, h1 = 0, h2 = 0, h3 = 0, h4 = 0, h5 = 0, h6 = 0, h7 = 0, h8 = 0, h9 = 0;
        for (int i = 0; i < count; i++)
        {
            int b = f[from + (i >> 1)], c = (i & 1) == 0 ? b & 15 : b >> 4, m = c & 7;
            float q = (2 * m + 1) * Steps[step] * 0.125f;
            float y = a0 * h0 + a1 * h1 + a2 * h2 + a3 * h3 + a4 * h4 + a5 * h5 + a6 * h6 + a7 * h7 + a8 * h8 + a9 * h9 + (c > 7 ? -q : q);
            int o = (int)Math.Floor(y + 0.5f); if (o > 32767) o = 32767; else if (o < -32768) o = -32768;
            x[start + i] = (short)o;
            h9 = h8; h8 = h7; h7 = h6; h6 = h5; h5 = h4; h4 = h3; h3 = h2; h2 = h1; h1 = h0; h0 = o;
            step += Move[m]; if (step < 0) step = 0; else if (step > 88) step = 88;
        }
    }
}

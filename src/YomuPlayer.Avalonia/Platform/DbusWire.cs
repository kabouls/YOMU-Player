using System.Net;
using System.Net.Sockets;
using System.Text;

namespace YomuPlayer.Avalonia;

// Shared little-endian D-Bus wire format for the hand-rolled clients (MPRIS, GlobalShortcuts
// portal). Encoding follows libdbus exactly, including the array-length rule: the length field
// is 4-aligned and padding to the element alignment after it is NOT counted in the length
// (counting it makes dbus-daemon's validator disconnect the client - verified on the wire).
internal sealed record DbusPath(string Value);

// Header SIGNATURE fields must be encoded as D-Bus signature type 'g', not string 's' -
// the daemon silently drops messages whose header signature field has the wrong type.
internal sealed record DbusSignature(string Value);

internal sealed record ParsedMessage(
    byte Type, byte Flags, uint Serial, string? Path, string? Interface, string? Member,
    string? Sender, string? Signature, bool IsIntrospect, byte[] Body, string? ErrorName = null, uint ReplySerial = 0);


internal static class DbusWire
{
    internal static byte[] BuildMessage(byte type, uint serial, byte[] body,
        Action<List<(byte Code, object Value)>> buildFields, byte flags = 0)
    {
        var fields = new List<(byte Code, object Value)>();
        buildFields(fields);

        var headerFields = new MsgBuilder();
        foreach (var (code, value) in fields)
        {
            // Header fields are structs: each one starts at an 8-byte boundary.
            headerFields.Align(8);
            headerFields.WriteByte(code);
            headerFields.WriteVariant(value);
        }
        var headerBytes = headerFields.ToArray();

        var message = new MsgBuilder();
        message.WriteByte((byte)'l');
        message.WriteByte(type);
        message.WriteByte(flags);
        message.WriteByte(1); // protocol version
        message.WriteUInt32((uint)body.Length);
        message.WriteUInt32(serial);
        message.WriteUInt32((uint)headerBytes.Length);
        message.WriteRaw(headerBytes);
        message.Align(8);
        message.WriteRaw(body);
        return message.ToArray();
    }



    internal static EndPoint UnixEndPoint(string address)
    {
        // Forms: unix:path=/run/user/1000/bus | unix:abstract=/tmp/dbus-XXX,guid=...
        // (commas/semicolons inside values are %-escaped by the daemon)
        var first = address.Split(';')[0];
        var eq = first.IndexOf('=');
        var raw = eq >= 0 ? first[(eq + 1)..] : first;
        var end = raw.IndexOf(',');
        var value = (end >= 0 ? raw[..end] : raw)
            .Replace("%2C", ",", StringComparison.OrdinalIgnoreCase)
            .Replace("%3D", "=", StringComparison.OrdinalIgnoreCase);
        return first.StartsWith("unix:abstract=", StringComparison.Ordinal)
            ? new UnixDomainSocketEndPoint("\0" + value)
            : new UnixDomainSocketEndPoint(value);
    }

    internal static string ToHex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    [System.Runtime.InteropServices.DllImport("libc.so.6", EntryPoint = "getuid")]
    internal static extern uint GetUid();
}

// Little-endian D-Bus marshaler for the subset of types MPRIS needs.
internal sealed class MsgBuilder
{
    private readonly List<byte> _bytes = new();

    public byte[] ToArray() => _bytes.ToArray();
    public void Align(int alignment) { while (_bytes.Count % alignment != 0) _bytes.Add(0); }
    public void WriteByte(byte value) => _bytes.Add(value);
    public void WriteRaw(ReadOnlySpan<byte> data) => _bytes.AddRange(data.ToArray());

    public void WriteUInt32(uint value)
    {
        Align(4);
        _bytes.AddRange(BitConverter.GetBytes(value));
    }

    private void WriteUInt32At(int offset, uint value)
    {
        var bytes = BitConverter.GetBytes(value);
        for (var i = 0; i < 4; i++) _bytes[offset + i] = bytes[i];
    }

    public void WriteInt64(long value)
    {
        Align(8);
        _bytes.AddRange(BitConverter.GetBytes(value));
    }

    public void WriteDouble(double value)
    {
        Align(8);
        _bytes.AddRange(BitConverter.GetBytes(value));
    }

    public void WriteBool(bool value) => WriteUInt32(value ? 1u : 0u);

    public void WriteString(string value)
    {
        Align(4);
        var bytes = Encoding.UTF8.GetBytes(value);
        _bytes.AddRange(BitConverter.GetBytes((uint)bytes.Length));
        _bytes.AddRange(bytes);
        _bytes.Add(0);
    }

    public void WriteObjectPath(string value) => WriteString(value);

    // Signature values: 1-byte length + chars + null, alignment 1 (no padding).
    public void WriteSignatureValue(string value)
    {
        var bytes = Encoding.ASCII.GetBytes(value);
        _bytes.Add((byte)bytes.Length);
        _bytes.AddRange(bytes);
        _bytes.Add(0);
    }

    public void WriteStringArray(IReadOnlyList<string> values)
    {
        Align(4);
        var lengthPos = _bytes.Count;
        _bytes.AddRange(new byte[4]);
        var start = _bytes.Count;
        foreach (var value in values) WriteString(value);
        WriteUInt32At(lengthPos, (uint)(_bytes.Count - start));
    }

    public void WriteDict(IReadOnlyDictionary<string, object> dict)
    {
        // libdbus wire format: the array length field is 4-aligned, then padding to the
        // element (struct) alignment follows the length and is NOT counted in the length.
        // (Counting it, or 8-aligning the length field, makes the daemon's validator read
        // past the array end and disconnect the client - verified byte-for-byte vs GIO.)
        Align(4);
        var lengthPos = _bytes.Count;
        _bytes.AddRange(new byte[4]);
        Align(8);
        var start = _bytes.Count;
        foreach (var (key, value) in dict)
        {
            Align(8);
            WriteString(key);
            WriteVariant(value);
        }
        WriteUInt32At(lengthPos, (uint)(_bytes.Count - start));
    }

    // a{ss} written directly (no variant wrapper) - portal shortcut definitions need it.
    public void WriteStringDict(IReadOnlyDictionary<string, string> dict)
    {
        Align(4);
        var lengthPos = _bytes.Count;
        _bytes.AddRange(new byte[4]);
        Align(8);
        var start = _bytes.Count;
        foreach (var (key, value) in dict)
        {
            Align(8);
            WriteString(key);
            WriteString(value);
        }
        WriteUInt32At(lengthPos, (uint)(_bytes.Count - start));
    }

    // A variant wrapping an a{ss}: signature, padding to the array's 4-byte length
    // alignment, then the dict itself.
    public void WriteVariantStringDict(IReadOnlyDictionary<string, string> dict)
    {
        var sigBytes = Encoding.ASCII.GetBytes("a{ss}");
        _bytes.Add((byte)sigBytes.Length);
        _bytes.AddRange(sigBytes);
        _bytes.Add(0);
        Align(4);
        WriteStringDict(dict);
    }

    // Reserves a 4-aligned uint32 slot and returns its offset for PatchUInt32 (array lengths
    // in hand-assembled nested structures like the portal's a{sava{ss}} shortcuts argument).
    public int ReserveUInt32()
    {
        Align(4);
        var pos = _bytes.Count;
        _bytes.AddRange(new byte[4]);
        return pos;
    }

    public void PatchUInt32(int offset, uint value) => WriteUInt32At(offset, value);

    public int Count => _bytes.Count;

    public void WriteVariant(object? value)
    {
        var (signature, alignment) = value switch
        {
            null => ("s", 4),
            string => ("s", 4),
            bool => ("b", 4),
            double => ("d", 8),
            long => ("x", 8),
            int => ("i", 4),
            uint => ("u", 4),
            DbusPath => ("o", 4),
            DbusSignature => ("g", 1),
            string[] => ("as", 4),
            Dictionary<string, object> => ("a{sv}", 4),
            _ => ("s", 4)
        };

        // Variant signature (align 1), then padding to the value's alignment, then the value.
        var sigBytes = Encoding.ASCII.GetBytes(signature);
        _bytes.Add((byte)sigBytes.Length);
        _bytes.AddRange(sigBytes);
        _bytes.Add(0);
        Align(alignment);

        switch (value)
        {
            case null: WriteString(""); break;
            case string str: WriteString(str); break;
            case bool b: WriteBool(b); break;
            case double d: WriteDouble(d); break;
            case long l: WriteInt64(l); break;
            case int i: WriteUInt32((uint)i); break;
            case uint u: WriteUInt32(u); break;
            case DbusPath path: WriteObjectPath(path.Value); break;
            case DbusSignature sig: WriteSignatureValue(sig.Value); break;
            case string[] array: WriteStringArray(array); break;
            case Dictionary<string, object> dict: WriteDict(dict); break;
            default: WriteString(value.ToString() ?? ""); break;
        }
    }
}

internal sealed class MsgReader
{
    private readonly byte[] _data;
    private int _pos;

    public MsgReader(byte[] data) => _data = data;

    public int Pos { get => _pos; set => _pos = value; }

    private void Align(int alignment)
    {
        while (_pos % alignment != 0 && _pos < _data.Length) _pos++;
    }

    public uint ReadUInt32()
    {
        Align(4);
        var value = BitConverter.ToUInt32(_data, _pos);
        _pos += 4;
        return value;
    }

    public long ReadInt64()
    {
        Align(8);
        var value = BitConverter.ToInt64(_data, _pos);
        _pos += 8;
        return value;
    }

    public string ReadString()
    {
        var length = (int)ReadUInt32();
        var value = Encoding.UTF8.GetString(_data, _pos, length);
        _pos += length + 1;
        return value;
    }

    public object? ReadVariant()
    {
        // Signature: 1-byte length + chars + null (align 1).
        var sigLength = _data[_pos++];
        var signature = Encoding.ASCII.GetString(_data, _pos, sigLength);
        _pos += sigLength + 1;

        return signature switch
        {
            "b" => ReadUInt32() != 0,
            "d" => ReadDouble(),
            "s" or "o" => ReadString(),
            "g" => ReadSignatureValue(),
            "x" => ReadInt64(),
            "t" => ReadUInt64(),
            "u" => ReadUInt32(),
            "i" => (int)ReadUInt32(),
            _ => null
        };
    }

    public ulong ReadUInt64()
    {
        Align(8);
        var value = BitConverter.ToUInt64(_data, _pos);
        _pos += 8;
        return value;
    }

    // Parses an a{sv} body value following the libdbus layout (length excludes the
    // alignment padding after it). Used for portal Response results.
    public Dictionary<string, object?> ReadVariantDict()
    {
        Align(4);
        var length = (int)BitConverter.ToUInt32(_data, _pos);
        _pos += 4;
        Align(8);
        var end = _pos + length;
        var result = new Dictionary<string, object?>();
        while (_pos < end)
        {
            Align(8);
            var key = ReadString();
            result[key] = ReadVariant();
        }
        return result;
    }

    // Signature values are encoded like strings but with 1-byte length and no alignment.
    private string ReadSignatureValue()
    {
        var length = _data[_pos++];
        var value = Encoding.ASCII.GetString(_data, _pos, length);
        _pos += length + 1;
        return value;
    }

    private double ReadDouble()
    {
        Align(8);
        var value = BitConverter.ToDouble(_data, _pos);
        _pos += 8;
        return value;
    }
}


// Buffered socket reader shared by the line-based AUTH phase and framed messages.
internal sealed class SocketReader
{
    private readonly Socket _socket;
    private readonly Queue<byte[]> _chunks = new();
    private byte[] _current = Array.Empty<byte>();
    private int _currentPos;

    public SocketReader(Socket socket) => _socket = socket;

    private async Task<bool> FillAsync(CancellationToken ct)
    {
        var buffer = new byte[8192];
        var read = await _socket.ReceiveAsync(buffer, SocketFlags.None, ct);
        if (read == 0) return false;
        _chunks.Enqueue(buffer[..read]);
        return true;
    }

    private async Task<int> ReadByteAsync(CancellationToken ct)
    {
        while (_currentPos >= _current.Length)
        {
            if (_chunks.Count > 0)
            {
                _current = _chunks.Dequeue();
                _currentPos = 0;
                continue;
            }
            if (!await FillAsync(ct)) return -1;
        }
        return _current[_currentPos++];
    }

    public async Task<string> ReadLineAsync(CancellationToken ct)
    {
        var bytes = new List<byte>();
        int b;
        while ((b = await ReadByteAsync(ct)) >= 0)
        {
            if (b == '\n') break;
            if (b != '\r') bytes.Add((byte)b);
        }
        return Encoding.ASCII.GetString(bytes.ToArray());
    }

    public async Task<byte[]> ReadExactAsync(int count, CancellationToken ct)
    {
        var result = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            if (_currentPos >= _current.Length)
            {
                if (_chunks.Count > 0)
                {
                    _current = _chunks.Dequeue();
                    _currentPos = 0;
                }
                else if (!await FillAsync(ct))
                {
                    break;
                }
                continue;
            }
            var take = Math.Min(count - offset, _current.Length - _currentPos);
            Array.Copy(_current, _currentPos, result, offset, take);
            _currentPos += take;
            offset += take;
        }
        return result;
    }

    public async Task<ParsedMessage?> ReadMessageAsync(CancellationToken ct)
    {
        var header = await ReadExactAsync(16, ct);
        if (header.Length < 16) return null;
        if (header[0] is not ((byte)'l' or (byte)'B')) return null; // peer closed the connection

        var bodyLength = BitConverter.ToUInt32(header, 4);
        var headerLength = BitConverter.ToUInt32(header, 12);
        if (bodyLength > 16 * 1024 * 1024 || headerLength > 1024 * 1024)
            throw new InvalidOperationException("Implausible D-Bus message size");

        var fieldsBytes = await ReadExactAsync((int)headerLength, ct);
        var pad = (8 - ((16 + (int)headerLength) % 8)) % 8;
        if (pad > 0) _ = await ReadExactAsync(pad, ct);
        var body = await ReadExactAsync((int)bodyLength, ct);

        string? path = null, iface = null, member = null, sender = null, signature = null, errorName = null;
        uint replySerial = 0;
        var reader = new MsgReader(fieldsBytes);
        var end = fieldsBytes.Length;
        while (reader.Pos < end)
        {
            // Each header field is a struct at an 8-byte boundary (relative to message start;
            // the fields array starts at offset 16, itself 8-aligned, so local offsets match).
            while (reader.Pos % 8 != 0) reader.Pos++;
            if (reader.Pos >= end) break;
            var code = fieldsBytes[reader.Pos++];
            var value = reader.ReadVariant();
            switch (code)
            {
                case 1: path = value as string; break;
                case 2: iface = value as string; break;
                case 3: member = value as string; break;
                case 4: errorName = value as string; break;
                case 5: replySerial = value is uint u ? u : 0; break;
                case 6: break; // destination (not needed)
                case 7: sender = value as string; break;
                case 8: signature = value as string; break;
            }
        }

        var isIntrospect = iface == "org.freedesktop.DBus.Introspectable" && member == "Introspect";
        return new ParsedMessage(header[1], header[2], BitConverter.ToUInt32(header, 8),
            path, iface, member, sender, signature, isIntrospect, body, errorName, replySerial);
    }
}
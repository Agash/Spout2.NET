using System.Buffers.Text;
using System.Globalization;

namespace Spout2.NET.Protocol;

// A sender's buffer of data in Spout 2.007 (spoutDX::CreateMemoryBuffer). The first 16 bytes hold the buffer's size as
// decimal text, and the data follows. How much of it is in use is not stated: a writer ends shorter data with NUL,
// which suits the text applications put there, and a reader takes the whole.
internal sealed class DataBuffer : IDisposable
{
    private const int HeaderLength = 16;

    // The SDK makes the map this much larger than the size it states.
    private const int Extra = 32;

    private readonly SharedMemory _map;
    private readonly int _capacity;

    private DataBuffer(SharedMemory map, int capacity)
    {
        _map = map;
        _capacity = capacity;
    }

    public static DataBuffer Create(string sender, int capacity)
    {
        var map = SharedMemory.CreateOrOpen(SpoutName.DataMap(sender), capacity + Extra);
        try
        {
            using SharedMemory.Lock held = map.Acquire();
            if (!held.IsHeld)
            {
                throw new SpoutException("The sender's metadata is busy.");
            }

            if (held.Bytes.Length < HeaderLength + capacity)
            {
                throw new SpoutException(
                    $"Another program holds a smaller buffer for \"{sender}\" open."
                );
            }

            Span<byte> header = held.Bytes[..HeaderLength];
            header.Clear();
            _ = Utf8Formatter.TryFormat(capacity, header, out _);
        }
        catch
        {
            map.Dispose();
            throw;
        }

        return new DataBuffer(map, capacity);
    }

    // Copies the sender's buffer, cut to the destination. False when it has none.
    public static bool TryRead(string sender, Span<byte> destination, out int bytesWritten)
    {
        string name = SpoutName.DataMap(sender);
        bytesWritten = 0;

        // The size decides how much of the map is opened.
        int capacity;
        using (var header = SharedMemoryView.Open(name, HeaderLength + 1))
        {
            if (
                !TryReadCapacity(header.Bytes, out capacity)
                || capacity > int.MaxValue - HeaderLength
            )
            {
                return false;
            }
        }

        using var buffer = SharedMemoryView.Open(name, HeaderLength + capacity);
        if (!buffer.IsOpen)
        {
            return false;
        }

        bytesWritten = Math.Min(capacity, destination.Length);
        buffer.Bytes.Slice(HeaderLength, bytesWritten).CopyTo(destination);
        return true;
    }

    // Whether a map starts with the size of a buffer: digits, and NUL up to the data.
    public static bool TryReadCapacity(ReadOnlySpan<byte> map, out int capacity)
    {
        capacity = 0;
        return map.Length > HeaderLength
            && Utf8Parser.TryParse(map[..HeaderLength], out capacity, out int digits)
            && capacity > 0
            && map[0] is >= (byte)'0' and <= (byte)'9'
            && digits < HeaderLength
            && !map[digits..HeaderLength].ContainsAnyExcept((byte)0);
    }

    public void Write(ReadOnlySpan<byte> data)
    {
        if (data.Length > _capacity)
        {
            throw new ArgumentException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The sender has room for {_capacity} bytes of metadata; there are {data.Length}."
                ),
                nameof(data)
            );
        }

        using SharedMemory.Lock held = _map.Acquire();
        if (!held.IsHeld)
        {
            throw new SpoutException("The sender's metadata is busy.");
        }

        Span<byte> body = held.Bytes.Slice(HeaderLength, _capacity);
        data.CopyTo(body);
        if (data.Length < body.Length)
        {
            body[data.Length] = 0;
        }
    }

    public void Dispose() => _map.Dispose();
}

using System.Runtime.InteropServices;
using Spout2.NET.Protocol;

namespace Spout2.NET.Tests.Support;

/// <summary>A sender built on other Spout code: an entry in the registry with a record of the test's making.</summary>
internal sealed class FakeSender : IDisposable
{
    private readonly SharedMemory _record;

    public FakeSender(string purpose, in SenderRecord record)
    {
        Name = SenderNames.Create(purpose);
        _record = SharedMemory.CreateOrOpen(Name, SenderRecord.Size);
        Write(record);
        SenderRegistry.Register(Name);
    }

    public string Name { get; }

    public void Write(in SenderRecord record)
    {
        using SharedMemory.Lock held = _record.Acquire();

        // SAFETY: a record is plain numbers and bytes, without padding.
        unsafe
        {
            MemoryMarshal.Write(held.Bytes, record);
        }
    }

    public void Dispose()
    {
        SenderRegistry.Release(Name);
        _record.Dispose();
    }
}

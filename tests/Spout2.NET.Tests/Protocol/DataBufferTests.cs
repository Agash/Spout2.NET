using System.Text;
using Spout2.NET.Protocol;
using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class DataBufferTests
{
    [TestMethod]
    public void ABuffer_IsLaidOutAsTheSdks()
    {
        string name = SenderNames.Create("buffer");
        byte[] read = new byte[200];
        Assert.IsFalse(DataBuffer.TryRead(name, read, out _));
        using var buffer = DataBuffer.Create(name, 100);
        buffer.Write("abcdef"u8);
        buffer.Write("xyz"u8);
        using (var view = SharedMemoryView.Open(SpoutName.DataMap(name), 132))
        {
            Assert.AreEqual("100\0", Encoding.ASCII.GetString(view.Bytes[..4]));
            Assert.AreEqual("xyz\0ef", Encoding.ASCII.GetString(view.Bytes[16..22]));
        }

        Assert.IsTrue(DataBuffer.TryRead(name, read, out int length));
        Assert.AreEqual(100, length);
        buffer.Write(new byte[100]);
        _ = Assert.ThrowsExactly<ArgumentException>(() => buffer.Write(new byte[101]));
    }

    [TestMethod]
    [DataRow("100", 100)]
    [DataRow("0", null)]
    [DataRow("-5", null)]
    [DataRow("+5", null)]
    [DataRow("12a", null)]
    [DataRow("", null)]
    [DataRow("1234567890123456", null)]
    public void TheSize_IsDigitsUpToNul(string header, int? expected)
    {
        byte[] map = new byte[64];
        _ = Encoding.ASCII.GetBytes(header, map);
        Assert.AreEqual(
            expected,
            DataBuffer.TryReadCapacity(map, out int capacity) ? capacity : null
        );
    }

    [TestMethod]
    public void ASmallerBufferOfAnotherProgram_IsReported()
    {
        string name = SenderNames.Create("smaller");
        using var other = DataBuffer.Create(name, 16);
        _ = Assert.ThrowsExactly<SpoutException>(() => DataBuffer.Create(name, 1 << 16));
    }
}

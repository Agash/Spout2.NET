using System.Runtime.InteropServices;
using Spout2.NET.Protocol;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SenderRecordTests
{
    [TestMethod]
    public void TheLayout_IsTheSdks()
    {
        SenderRecord.DescriptionField description = default;
        SpoutName.WriteDescription("a.exe", description);
        SenderRecord record = new()
        {
            SharedHandle = 1,
            Width = 2,
            Height = 3,
            Format = 4,
            Usage = 5,
            Description = description,
            PartnerId = 6,
        };
        byte[] expected = new byte[280];
        expected[0] = 1;
        expected[4] = 2;
        expected[8] = 3;
        expected[12] = 4;
        expected[16] = 5;
        "a.exe"u8.CopyTo(expected.AsSpan(20));
        expected[276] = 6;
        byte[] written = new byte[SenderRecord.Size];

        // SAFETY: a record is plain numbers and bytes, without padding.
        unsafe
        {
            MemoryMarshal.Write(written, record);
        }

        Assert.AreSequenceEqual(expected, written);
    }

    [TestMethod]
    public void Records_DifferInAllButTheUsage()
    {
        SenderRecord record = new()
        {
            SharedHandle = 1,
            Width = 2,
            Height = 3,
        };
        Assert.IsTrue(record.Equals(record with { Usage = 5 }));
        Assert.IsFalse(record.Equals(record with { SharedHandle = 5 }));
        Assert.IsFalse(record.Equals(record with { Width = 5 }));
        Assert.IsFalse(record.Equals(record with { Height = 5 }));
        Assert.IsFalse(record.Equals(record with { Format = 5 }));
        Assert.IsFalse(record.Equals(record with { PartnerId = 5 }));
        SenderRecord.DescriptionField description = default;
        SpoutName.WriteDescription("application.exe", description);
        Assert.IsFalse(record.Equals(record with { Description = description }));
    }
}

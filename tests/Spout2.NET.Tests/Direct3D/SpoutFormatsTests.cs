using Spout2.NET.Direct3D;

namespace Spout2.NET.Tests.Direct3D;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutFormatsTests
{
    [TestMethod]
    [DataRow(0U, SpoutFormat.Bgra8Unorm)]
    [DataRow(21U, SpoutFormat.Bgra8Unorm)]
    [DataRow(22U, SpoutFormat.Bgra8Unorm)]
    [DataRow(10U, SpoutFormat.Rgba16Float)]
    [DataRow(61U, (SpoutFormat)61)]
    public void ARecordsFormat_CanBeDirect3D9s(uint recorded, SpoutFormat expected) =>
        Assert.AreEqual(expected, SpoutFormats.FromRecord(recorded));
}

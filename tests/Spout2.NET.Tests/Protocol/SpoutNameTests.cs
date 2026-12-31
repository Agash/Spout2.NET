using System.Text;
using Spout2.NET.Protocol;

namespace Spout2.NET.Tests.Protocol;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class SpoutNameTests
{
    [TestMethod]
    public void ASlot_HoldsAName()
    {
        byte[] slot = new byte[SpoutName.SlotLength];
        Assert.IsNull(SpoutName.Read(slot));
        SpoutName.Write("Camera 1", slot);
        Assert.AreEqual("Camera 1", SpoutName.Read(slot));
        Assert.IsTrue(SpoutName.Holds(slot, "Camera 1"));
        Assert.IsFalse(SpoutName.Holds(slot, "Camera"), "The start of a name is another name.");
        Assert.IsFalse(SpoutName.Holds(slot, "Camera 10"));
        Assert.IsFalse(SpoutName.Holds(slot, new string('a', 300)));

        SpoutName.Write("Cam", slot);
        Assert.AreEqual("Cam", SpoutName.Read(slot));
        Assert.IsFalse(slot.AsSpan(3).ContainsAnyExcept((byte)0));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("a\0b")]
    public void AName_ThatNoSlotHolds_IsRefused(string name) =>
        _ = Assert.ThrowsExactly<ArgumentException>(() => SpoutName.Validate(name));

    [TestMethod]
    public void AName_EndsWithinItsSlot()
    {
        SpoutName.Validate(new string('a', 255));
        _ = Assert.ThrowsExactly<ArgumentException>(() => SpoutName.Validate(new string('a', 256)));
    }

    [TestMethod]
    public void ACharacterTheCodePageDoesNotHave_IsRefused()
    {
        if (SpoutName.HoldsEveryCharacter)
        {
            Assert.Inconclusive("The system's code page is UTF-8.");
        }

        _ = Assert.ThrowsExactly<ArgumentException>(() => SpoutName.Validate("\U0001F4A5"));
    }

    [TestMethod]
    public void ADescription_IsCutToItsField()
    {
        byte[] field = new byte[8];
        SpoutName.WriteDescription("0123456789", field);
        Assert.AreEqual("0123456\0", Encoding.ASCII.GetString(field));
        SpoutName.WriteDescription("short", field);
        Assert.AreEqual("short\0\0\0", Encoding.ASCII.GetString(field));
    }

    [TestMethod]
    public void Names_SortByTheirBytes() =>
        Assert.IsLessThan(0, SpoutName.CompareBytes("B", "a"), "No culture sorts them so.");
}

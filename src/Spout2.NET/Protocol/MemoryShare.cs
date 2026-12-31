using Microsoft.Win32;

namespace Spout2.NET.Protocol;

// Spout 2.006 can share frames through CPU memory where the graphics driver cannot share textures: the rows are in a
// map named after the sender, 8-bit RGBA without padding. Nothing in the sender's record says so. It is a setting of
// the whole user account, and such a sender still registers a texture, which stays empty.
internal static class MemoryShare
{
    public const SpoutFormat Format = SpoutFormat.Rgba8Unorm;

    private const int BytesPerPixel = 4;

    // Whether the user has switched the memory share on.
    public static bool IsEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SenderRegistry.SettingsKey);
            return key?.GetValue("MemoryShare") is 1;
        }
    }

    // Whether the sender shares through memory. Later senders ignore the setting, and use the same name for their
    // buffer of data.
    public static bool IsUsedBy(string sender, in SenderRecord record, bool isEnabled)
    {
        if (record.SharedHandle == 0)
        {
            return true;
        }

        if (!isEnabled)
        {
            return false;
        }

        using SharedMemoryView frame = Open(sender, record);
        return frame.IsOpen;
    }

    // The sender's current frame. It is opened for each one: the sender makes the map anew for another size, and would
    // get the old one back while a receiver held it.
    public static SharedMemoryView Open(string sender, in SenderRecord record)
    {
        long length = (long)record.Width * record.Height * BytesPerPixel;
        if (length > int.MaxValue)
        {
            return default;
        }

        var frame = SharedMemoryView.Open(SpoutName.DataMap(sender), (int)length);
        if (!DataBuffer.TryReadCapacity(frame.Bytes, out _))
        {
            return frame;
        }

        frame.Dispose();
        return default;
    }
}

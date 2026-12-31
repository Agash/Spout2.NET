using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Spout2.NET.Protocol;

// The registry every Spout application shares (spoutSenderNames in the SDK):
//
// - "SpoutSenderNames": slots of 256 bytes with the names of the senders, sorted, up to the first empty one.
// - "ActiveSenderName": the name receivers follow when they are not given one.
// - "<sender>": the sender's record. It is there while the sender's process holds it, so a name without one belongs
//   to a sender that is gone, and is taken out.
//
// A map lives only while some process has it open, so the first two are opened once and held.
internal static class SenderRegistry
{
    public const string SettingsKey = @"Software\Leading Edge\Spout";

    private const int DefaultMaxSenders = 64;

    // Spout Settings can raise the limit; every application reads the same value.
    private static readonly int _maxSenders = ReadMaxSenders();

    private static readonly Lazy<SharedMemory> _names = new(static () =>
        SharedMemory.CreateOrOpen(SpoutName.RegistryMap, _maxSenders * SpoutName.SlotLength)
    );

    private static readonly Lazy<SharedMemory> _active = new(static () =>
        SharedMemory.CreateOrOpen(SpoutName.ActiveSenderMap, SpoutName.SlotLength)
    );

    public static List<string> GetNames()
    {
        using SharedMemory.Lock held = _names.Value.Acquire();
        if (!held.IsHeld)
        {
            return [];
        }

        List<string> names = Read(held.Bytes);
        if (names.RemoveAll(static name => !SharedMemoryView.Exists(name)) > 0)
        {
            Write(names, held.Bytes);
        }

        return names;
    }

    public static bool Contains(string name) => GetNames().Contains(name, StringComparer.Ordinal);

    // Adds a sender and makes it the active one, as the SDK does when a sender starts.
    public static void Register(string name)
    {
        using (SharedMemory.Lock held = _names.Value.Acquire())
        {
            if (!held.IsHeld)
            {
                throw new SpoutException("The registry of Spout senders is busy.");
            }

            List<string> names = Read(held.Bytes);
            _ = names.RemoveAll(static known => !SharedMemoryView.Exists(known));
            if (names.Contains(name, StringComparer.Ordinal))
            {
                throw new SpoutException($"There is a Spout sender named \"{name}\" already.");
            }

            if (names.Count >= Slots(held.Bytes))
            {
                throw new SpoutException(
                    $"The registry of Spout senders is full: it holds {names.Count}."
                );
            }

            names.Add(name);
            Write(names, held.Bytes);
        }

        SetActive(name);
    }

    public static void Release(string name)
    {
        using SharedMemory.Lock held = _names.Value.Acquire();
        if (!held.IsHeld)
        {
            return;
        }

        List<string> names = Read(held.Bytes);
        if (!names.Remove(name))
        {
            return;
        }

        Write(names, held.Bytes);

        // The SDK makes the first of those left the active one.
        if (names.Count > 0 && (names.Count == 1 || GetActive(current: null) == name))
        {
            SetActive(names[0]);
        }
    }

    // The active sender's name, whether or not the sender is still there. The current name is handed back while it
    // stays active, so a receiver makes no string for every frame.
    public static string? GetActive(string? current)
    {
        using SharedMemory.Lock held = _active.Value.Acquire();
        if (!held.IsHeld)
        {
            return current;
        }

        ReadOnlySpan<byte> slot = held.Bytes[..SpoutName.SlotLength];
        return current is not null && SpoutName.Holds(slot, current)
            ? current
            : SpoutName.Read(slot);
    }

    public static bool TrySetActive(string name)
    {
        if (!Contains(name))
        {
            return false;
        }

        SetActive(name);
        return true;
    }

    // A sender's record. A sender is there once it has stated a size.
    public static bool TryRead(string name, out SenderRecord record)
    {
        using var view = SharedMemoryView.Open(name, SenderRecord.Size);

        // SAFETY: a record is plain numbers and bytes, and every value of them is one.
        record = view.IsOpen ? unsafe(MemoryMarshal.Read<SenderRecord>(view.Bytes)) : default;
        return record is { Width: > 0 and <= int.MaxValue, Height: > 0 and <= int.MaxValue };
    }

    private static void SetActive(string name)
    {
        using SharedMemory.Lock held = _active.Value.Acquire();
        if (held.IsHeld)
        {
            SpoutName.Write(name, held.Bytes[..SpoutName.SlotLength]);
        }
    }

    // Whoever made the map may have had another limit.
    private static int Slots(ReadOnlySpan<byte> registry) =>
        Math.Min(_maxSenders, registry.Length / SpoutName.SlotLength);

    private static List<string> Read(ReadOnlySpan<byte> registry)
    {
        List<string> names = [];
        for (int slot = 0; slot < Slots(registry); slot++)
        {
            if (
                SpoutName.Read(registry.Slice(slot * SpoutName.SlotLength, SpoutName.SlotLength))
                is not { } name
            )
            {
                break;
            }

            names.Add(name);
        }

        return names;
    }

    private static void Write(List<string> names, Span<byte> registry)
    {
        names.Sort(SpoutName.CompareBytes);
        int slots = Slots(registry);
        for (int slot = 0; slot < Math.Min(names.Count, slots); slot++)
        {
            SpoutName.Write(
                names[slot],
                registry.Slice(slot * SpoutName.SlotLength, SpoutName.SlotLength)
            );
        }

        if (names.Count < slots)
        {
            registry[names.Count * SpoutName.SlotLength] = 0;
        }
    }

    private static int ReadMaxSenders()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(SettingsKey);
        return key?.GetValue("MaxSenders") is int and > 0 and var value ? value : DefaultMaxSenders;
    }
}

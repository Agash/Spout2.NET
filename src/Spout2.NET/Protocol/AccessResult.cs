namespace Spout2.NET.Protocol;

// How taking a texture's lock went.
internal enum AccessResult
{
    Taken,

    // From a process that died with it.
    TakenOver,

    // The other side kept it for the whole timeout.
    Busy,
}

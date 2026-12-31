namespace Spout2.NET;

// What a receiver's handler was given.
internal enum Delivery
{
    // Nothing new.
    None,

    // A frame with a number.
    Counted,

    // A frame of a sender that does not count them.
    Uncounted,
}

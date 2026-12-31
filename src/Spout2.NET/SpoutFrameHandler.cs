namespace Spout2.NET;

/// <summary>Takes a frame.</summary>
/// <typeparam name="TTexture">The textures of the device's graphics API.</typeparam>
/// <param name="frame">The frame, which ends when the call returns.</param>
public delegate void SpoutFrameHandler<TTexture>(in SpoutFrame<TTexture> frame)
    where TTexture : struct;

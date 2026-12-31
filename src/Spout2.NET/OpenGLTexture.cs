namespace Spout2.NET;

/// <summary>A texture of the device's OpenGL context.</summary>
/// <param name="Name">The texture's name.</param>
/// <param name="Target">The texture's kind.</param>
public readonly record struct OpenGLTexture(
    uint Name,
    OpenGLTextureTarget Target = OpenGLTextureTarget.Texture2D
)
{
    /// <summary>
    /// Gets a value indicating whether the first row is the top of the image, as in Direct3D. In OpenGL it is the
    /// bottom, so that is the default. A copy between textures that differ turns the image over.
    /// </summary>
    public bool IsTopDown { get; init; }
}

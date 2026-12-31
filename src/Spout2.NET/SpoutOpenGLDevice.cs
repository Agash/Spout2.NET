using System.Diagnostics.CodeAnalysis;
using Spout2.NET.Direct3D;
using Spout2.NET.Native;
using Spout2.NET.OpenGL;
using Spout2.NET.Protocol;

namespace Spout2.NET;

/// <summary>
/// An application's OpenGL context: its textures are linked to Spout's shared textures through
/// <c>WGL_NV_DX_interop2</c>, as the Spout SDK's OpenGL classes do.
/// </summary>
/// <remarks>
/// Use the device, its senders, receivers and frames on the thread the context is current on.
/// </remarks>
public sealed class SpoutOpenGLDevice : SpoutDevice<OpenGLTexture>
{
    private readonly OpenGLInterop _interop;

    private SpoutOpenGLDevice(
        D3D11Context direct3D,
        OpenGLInterop interop,
        SpoutDeviceOptions? options
    )
        : base(direct3D, options) => _interop = interop;

    internal override bool ConvertsFormats => true;

    internal override uint PartnerId => SenderRecord.OpenGLInterop;

    /// <summary>Uses the OpenGL context that is current on the calling thread.</summary>
    /// <param name="options">What the device uses of the application.</param>
    /// <returns>The device.</returns>
    /// <exception cref="InvalidOperationException">No OpenGL context is current.</exception>
    /// <exception cref="SpoutException">The context cannot share with Direct3D.</exception>
    [SuppressMessage("Reliability", "CA2000", Justification = "The device disposes the interop.")]
    public static SpoutOpenGLDevice FromCurrentContext(SpoutDeviceOptions? options = null)
    {
        var gl = OpenGLFunctions.LoadCurrent();

        // OpenGL does not say which GPU it runs on, and opens only a device on its own.
        foreach (
            SpoutAdapter adapter in DxgiAdapters.GetAll().OrderBy(static found => found.IsSoftware)
        )
        {
            var direct3D = D3D11Context.Create(adapter.Luid);
            if (OpenGLInterop.OpenOrNull(gl, direct3D.Device) is { } interop)
            {
                return new SpoutOpenGLDevice(direct3D, interop, options);
            }

            direct3D.Dispose();
        }

        throw new SpoutException("The OpenGL context shares with no GPU's Direct3D 11 device.");
    }

    internal override TextureView<OpenGLTexture> View(
        ComPtr<ID3D11Texture2D> texture,
        nint sharedHandle
    ) => _interop.Link(texture);

    internal override FrameShape Describe(OpenGLTexture texture, string parameter) =>
        _interop.Describe(texture, parameter);

    internal override void Copy(OpenGLTexture source, OpenGLTexture destination) =>
        _interop.Copy(source, destination);

    internal override void Finish(TextureView<OpenGLTexture> view)
    {
        _interop.Finish();
        view.Unlock();
        Direct3D.Finish();
    }

    private protected override void Dispose(bool disposing)
    {
        _interop.Dispose();
        base.Dispose(disposing);
    }
}

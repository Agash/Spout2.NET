using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class OpenGLSharingTests(TestContext context) : SharingTests<OpenGLTexture>(context)
{
    private protected override TestApplication<OpenGLTexture> CreateApplication() =>
        new OpenGLApplication();
}

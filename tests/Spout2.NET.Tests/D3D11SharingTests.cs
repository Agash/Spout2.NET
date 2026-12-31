using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class D3D11SharingTests(TestContext context) : SharingTests<D3D11Texture>(context)
{
    private protected override TestApplication<D3D11Texture> CreateApplication() =>
        D3D11Application.Create();
}

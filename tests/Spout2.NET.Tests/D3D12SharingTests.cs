using Spout2.NET.Tests.Support;

namespace Spout2.NET.Tests;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public sealed class D3D12SharingTests(TestContext context) : SharingTests<D3D12Texture>(context)
{
    private protected override TestApplication<D3D12Texture> CreateApplication() =>
        D3D12Application.Create();
}

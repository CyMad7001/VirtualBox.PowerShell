using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxComInterfaceCompatibilityTests
{
    [Theory]
    [InlineData("V6_1_4", "IVirtualBox", "d0a0163f-e254-4e5b-a1f2-011cf991c38d")]
    [InlineData("V6_1_4", "IMachine", "85632c68-b5bb-4316-a900-5eb28d3413df")]
    [InlineData("V6_1_4", "IHost", "16ced992-5fdc-4aba-aff5-6a39bbd7c38b")]
    [InlineData("V6_1_4", "ISystemProperties", "027bc463-929c-40e8-bf16-fea557cd8e7e")]
    [InlineData("V6_1_4", "IConsole", "872da645-4a9b-1727-bee2-5585105b9eed")]
    [InlineData("V6_1_4", "ISession", "c0447716-ff5a-4795-b57a-ecd5fffa18a4")]
    [InlineData("V6_1_4", "IProgress", "d7b98d2b-30e8-447e-99cb-e31becae6ae4")]
    [InlineData("V7_0_6", "IVirtualBox", "7682d5eb-f00e-44f1-8ca2-99d08b1cd607")]
    [InlineData("V7_0_6", "IMachine", "300763af-5d6b-46e6-aa96-273eac15538a")]
    [InlineData("V7_0_6", "IHost", "e54f6256-97a7-4947-8a78-10c013ddf4b8")]
    [InlineData("V7_0_6", "ISystemProperties", "aac6c7cb-a371-4c58-ab51-0616896b2f2c")]
    [InlineData("V7_0_6", "IConsole", "6ac83d89-6ee7-4e33-8ae6-b257b2e81be8")]
    [InlineData("V7_0_6", "ISession", "c0447716-ff5a-4795-b57a-ecd5fffa18a4")]
    [InlineData("V7_0_6", "IProgress", "d7b98d2b-30e8-447e-99cb-e31becae6ae4")]
    [InlineData("V7_1_8", "IVirtualBox", "d644ad1e-c501-4fc7-9ab6-aa6d763bc540")]
    [InlineData("V7_1_8", "IMachine", "e36a5081-a82a-40bd-9e4e-42a44d6ce50f")]
    [InlineData("V7_1_8", "IHost", "d5dcece0-b202-4416-a138-03502784cc07")]
    [InlineData("V7_1_8", "ISystemProperties", "925084b0-625f-422f-a67d-0ede1880a56c")]
    [InlineData("V7_1_8", "IConsole", "6ac83d89-6ee7-4e33-8ae6-b257b2e81be8")]
    [InlineData("V7_1_8", "ISession", "c0447716-ff5a-4795-b57a-ecd5fffa18a4")]
    [InlineData("V7_1_8", "IProgress", "d7b98d2b-30e8-447e-99cb-e31becae6ae4")]
    [InlineData("V7_2_24", "IVirtualBox", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    [InlineData("V7_2_24", "IMachine", "e36a5081-a82a-40bd-9e4e-42a44d6ce50f")]
    [InlineData("V7_2_24", "IHost", "d5dcece0-b202-4416-a138-03502784cc07")]
    [InlineData("V7_2_24", "ISystemProperties", "925084b0-625f-422f-a67d-0ede1880a56c")]
    [InlineData("V7_2_24", "IConsole", "6ac83d89-6ee7-4e33-8ae6-b257b2e81be8")]
    [InlineData("V7_2_24", "ISession", "c0447716-ff5a-4795-b57a-ecd5fffa18a4")]
    [InlineData("V7_2_24", "IProgress", "d7b98d2b-30e8-447e-99cb-e31becae6ae4")]
    public void GeneratedInterfaceHasReleaseSpecificIid(string releaseNamespace, string interfaceName, string expectedIid)
    {
        var type = Type.GetType($"VirtualBox.Interop.{releaseNamespace}.{interfaceName}, VirtualBox.Interop", throwOnError: true);
        Assert.NotNull(type);

        var guid = type!.GetCustomAttribute<GuidAttribute>();
        Assert.NotNull(guid);
        Assert.Equal(Guid.Parse(expectedIid), Guid.Parse(guid!.Value));
    }
}

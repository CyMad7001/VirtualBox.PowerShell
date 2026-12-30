using System;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostUpdateAgentEventTests
{
    [Theory]
    [InlineData(VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType.OnUpdateAgentAvailable, 112)]
    [InlineData(VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType.OnUpdateAgentError, 113)]
    [InlineData(VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType.OnUpdateAgentSettingsChanged, 114)]
    [InlineData(VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType.OnUpdateAgentStateChanged, 115)]
    public void UpdateAgentEventIdsMatchVirtualBoxAbi(VirtualBox.Runtime.VirtualBoxHostUpdateAgentEventType value, int expected)
        => Assert.Equal(expected, (int)value);

    [Theory]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgent), "c4b1b5f4-8cdf-4923-9ef6-b92476a84109")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgent), "c4b1b5f4-8cdf-4923-9ef6-b92476a84109")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgent), "c4b1b5f4-8cdf-4923-9ef6-b92476a84109")]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgentEvent), "ff58a51d-54a1-411c-93e9-3047eb4dcd21")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgentEvent), "ff58a51d-54a1-411c-93e9-3047eb4dcd21")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgentEvent), "ff58a51d-54a1-411c-93e9-3047eb4dcd21")]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgentSettingsChangedEvent), "abef51ae-1493-49f4-aa03-efaf106bf086")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgentSettingsChangedEvent), "abef51ae-1493-49f4-aa03-efaf106bf086")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgentSettingsChangedEvent), "abef51ae-1493-49f4-aa03-efaf106bf086")]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgentErrorEvent), "2a88033d-82db-4ac2-97b5-e786c839420e")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgentErrorEvent), "2a88033d-82db-4ac2-97b5-e786c839420e")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgentErrorEvent), "2a88033d-82db-4ac2-97b5-e786c839420e")]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgentAvailableEvent), "243829cb-15b7-42a4-8664-7aa4e34993da")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgentAvailableEvent), "243829cb-15b7-42a4-8664-7aa4e34993da")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgentAvailableEvent), "243829cb-15b7-42a4-8664-7aa4e34993da")]
    [InlineData(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgentStateChangedEvent), "eb000a0e-2079-4f47-bbcc-c6b28a4e50df")]
    [InlineData(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgentStateChangedEvent), "eb000a0e-2079-4f47-bbcc-c6b28a4e50df")]
    [InlineData(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgentStateChangedEvent), "eb000a0e-2079-4f47-bbcc-c6b28a4e50df")]
    public void UpdateAgentEventInterfacesKeepStableIids(Type interfaceType, string expected)
        => Assert.Equal(Guid.Parse(expected), interfaceType.GUID);
}

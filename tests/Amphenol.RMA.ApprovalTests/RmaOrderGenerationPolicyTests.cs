using Amphenol.RMA.Models;
using Xunit;

public class RmaOrderGenerationPolicyTests
{
    [Theory]
    [InlineData(true, true, false, false, false, true)]
    [InlineData(true, false, true, false, false, true)]
    [InlineData(true, false, false, true, false, true)]
    [InlineData(true, false, false, false, true, true)]
    [InlineData(true, false, false, false, false, false)]
    [InlineData(false, true, true, true, true, false)]
    public void OnlyRequesterCustomerServiceManagerSupervisorAndItCanGenerateOrders(
        bool hasUsername, bool isRequester, bool hasManagerRole, bool hasSupervisorRole, bool hasItRole, bool expected)
    {
        Assert.Equal(expected, RmaOrderGenerationPolicy.CanGenerateOrder(
            hasUsername, isRequester, hasManagerRole, hasSupervisorRole, hasItRole));
    }
}

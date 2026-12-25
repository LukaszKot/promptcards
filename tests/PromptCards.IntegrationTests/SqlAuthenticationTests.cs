using Microsoft.Data.SqlClient;

namespace PromptCards.IntegrationTests;

public class SqlAuthenticationTests
{
    [Fact]
    public void Managed_identity_authentication_is_available() =>
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity));
}

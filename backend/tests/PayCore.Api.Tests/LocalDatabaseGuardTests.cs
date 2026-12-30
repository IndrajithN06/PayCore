using PayCore.Api.Persistence;

namespace PayCore.Api.Tests;

public class LocalDatabaseGuardTests
{
    private const string Supabase =
        "Host=aws-0-ap-south-1.pooler.supabase.com;Port=5432;Username=paycore_app.abc;Password=hidden-password";

    [Theory]
    [InlineData("Host=localhost;Port=5433")]
    [InlineData("Host=LOCALHOST")]
    [InlineData("Server=127.0.0.1;Port=5433")]
    [InlineData("Host=::1")]
    [InlineData("Host=localhost:5433")]
    public void A_database_on_this_machine_is_accepted(string connection) =>
        LocalDatabaseGuard.Check(connection, isDevelopment: true, allowRemote: false);

    [Theory]
    [InlineData(Supabase)]
    [InlineData("Host=localhost.example.com")]
    [InlineData("Host=localhost,db.example.com")]
    [InlineData("Database=paycore")]
    public void A_remote_or_missing_host_stops_a_development_run(string connection) =>
        Assert.Throws<InvalidOperationException>(
            () => LocalDatabaseGuard.Check(connection, isDevelopment: true, allowRemote: false));

    [Fact]
    public void The_error_does_not_repeat_the_password()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => LocalDatabaseGuard.Check(Supabase, isDevelopment: true, allowRemote: false));

        Assert.DoesNotContain("hidden-password", error.Message);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_remote_database_is_allowed_when_deployed_or_asked_for(bool isDevelopment, bool allowRemote) =>
        LocalDatabaseGuard.Check(Supabase, isDevelopment, allowRemote);
}

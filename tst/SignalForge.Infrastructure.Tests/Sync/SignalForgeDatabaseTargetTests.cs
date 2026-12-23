using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SignalForge.Infrastructure.Persistence;
using Xunit;

namespace SignalForge.Infrastructure.Tests.Sync;

public sealed class SignalForgeDatabaseTargetTests
{
    [Theory]
    [InlineData("Server=localhost;Database=SignalForge;Integrated Security=true")]
    [InlineData("Data Source=localhost;Initial Catalog=signalforge;Integrated Security=true")]
    [InlineData("Server=localhost;Database=BullMonitor;Initial Catalog=SignalForge;Integrated Security=true")]
    public void Validate_ExplicitSignalForgeCatalog_AcceptsConnection(string connectionString)
    {
        var action = () => SignalForgeDatabaseTarget.Validate(connectionString);

        action.Should().NotThrow();
    }

    [Theory]
    [InlineData("Server=localhost;Database=BullMonitor;Integrated Security=true")]
    [InlineData("Server=localhost;Database=SignalForge;Initial Catalog=BullMonitor;Integrated Security=true")]
    [InlineData("Server=localhost;Integrated Security=true")]
    [InlineData("Server=localhost;Database=master;Integrated Security=true")]
    [InlineData("Server=localhost;Database=SignalForgeTest;Integrated Security=true")]
    [InlineData("Database=SignalForge;Integrated Security=true")]
    [InlineData("Server=localhost;Database=SignalForge;AttachDbFilename=C:\\data\\example.mdf;Integrated Security=true")]
    [InlineData("Server=localhost;Database=SignalForge;Failover Partner=other;Integrated Security=true")]
    [InlineData("Server=localhost;Database=SignalForge;User Instance=true;Integrated Security=true")]
    public void Validate_IncorrectOrAmbiguousTarget_RejectsConnection(string connectionString)
    {
        var action = () => SignalForgeDatabaseTarget.Validate(connectionString);

        action.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("private-secret=invalid")]
    [InlineData("Server=localhost;Database=SignalForge;Connect Timeout=private-secret")]
    [InlineData("Server=localhost;Database=SignalForge;Connect Timeout=999999999999999999999999")]
    public void Validate_MalformedConnectionString_DoesNotExposeInput(string connectionString)
    {
        var action = () => SignalForgeDatabaseTarget.Validate(connectionString);

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("The SignalForge connection string is invalid. Check its SQL Server connection settings.")
            .Which.InnerException.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Registration_LegacyTarget_ThrowsBeforeAnyDatabaseAccess(bool worker)
    {
        var services = new ServiceCollection();
        var connectionString = "Server=localhost;Database=BullMonitor;Integrated Security=true";

        var action = () =>
        {
            if (worker)
            {
                services.AddSignalForgeSyncWorker(connectionString, true);
            }
            else
            {
                services.AddSignalForgePersistence(connectionString);
            }
        };

        action.Should().Throw<InvalidOperationException>().WithMessage("*SignalForge database*");
        services.Should().BeEmpty();
    }
}

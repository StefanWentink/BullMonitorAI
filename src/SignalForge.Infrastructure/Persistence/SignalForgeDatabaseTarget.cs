using Microsoft.Data.SqlClient;

namespace SignalForge.Infrastructure.Persistence;

internal static class SignalForgeDatabaseTarget
{
    internal static void Validate(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (Exception exception) when (exception is ArgumentException or FormatException or OverflowException)
        {
            throw new InvalidOperationException("The SignalForge connection string is invalid. Check its SQL Server connection settings.");
        }

        if (!string.Equals(builder.InitialCatalog, "SignalForge", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("SignalForge runtime connections must explicitly target the SignalForge database.");
        }

        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            !string.IsNullOrWhiteSpace(builder.AttachDBFilename) ||
            !string.IsNullOrWhiteSpace(builder.FailoverPartner) ||
            builder.UserInstance)
        {
            throw new InvalidOperationException("SignalForge requires an explicit SQL Server and does not support attached files, user instances, or failover partners.");
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Northgate.Api.Infrastructure;

/// <summary>Allocates the next number of a sequence inside the request's transaction (design D5, D6).</summary>
public static class NumberAllocator
{
    /// <summary>
    /// One atomic statement: concurrent requests serialize on the row and never share a number; a rollback does not consume it.
    /// A raw command is used because EF would wrap an INSERT ... RETURNING in a subquery.
    /// </summary>
    public static async Task<int> NextAsync(NorthgateDbContext db, IDbContextTransaction transaction, string prefix, int year, CancellationToken ct)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "NumberSequences" ("Prefix", "Year", "LastValue") VALUES (@prefix, @year, 1)
            ON CONFLICT ("Prefix", "Year") DO UPDATE SET "LastValue" = "NumberSequences"."LastValue" + 1
            RETURNING "LastValue"
            """;
        AddParameter(command, "prefix", prefix);
        AddParameter(command, "year", year);
        return Convert.ToInt32(await command.ExecuteScalarAsync(ct));
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

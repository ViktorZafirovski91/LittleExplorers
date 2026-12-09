using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Data;

internal static class DbErrors
{
    /// <summary>True for a unique-constraint violation on PostgreSQL (SQLSTATE 23505) or SQLite.</summary>
    public static bool IsUniqueViolation(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        if (inner is null) return false;
        var sqlState = inner.GetType().GetProperty("SqlState")?.GetValue(inner) as string;
        return sqlState == "23505" || inner.Message.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase);
    }
}

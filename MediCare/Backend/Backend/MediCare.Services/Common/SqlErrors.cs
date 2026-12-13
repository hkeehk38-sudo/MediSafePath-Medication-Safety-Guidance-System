using Microsoft.Data.SqlClient;

namespace MediCare.Services.Common;

internal static class SqlErrors
{
    public static bool IsUniqueViolation(Exception exception)
    {
        Exception? current = exception;

        while (current is not null)
        {
            if (current is SqlException sql &&
                (sql.Number == 2601 || sql.Number == 2627))
            {
                return true;
            }

            current = current.InnerException;
        }

        return false;
    }
}
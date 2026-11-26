using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace MyKusto
{
    public static class SqlReader
    {
        public static TableStream Read(DbConnection connection, SqlQuery query, IReadOnlyList<ColumnDefinition> columns, CancellationToken cancellationToken = default, long? maxRows = null, TimeSpan? timeout = null) =>
            new(columns, ReadRowsAsync(connection, query, columns, maxRows, timeout, cancellationToken));

        private static async IAsyncEnumerable<IReadOnlyList<object?>> ReadRowsAsync(DbConnection connection, SqlQuery query, IReadOnlyList<ColumnDefinition> columns, long? maxRows, TimeSpan? timeout, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = query.Sql;
            if (timeout is { } limit)
                command.CommandTimeout = Math.Max(1, (int)Math.Ceiling(limit.TotalSeconds));
            for (var i = 0; i < query.Parameters.Count; i++)
            {
                var parameter = command.CreateParameter();
                parameter.Value = query.Parameters[i] ?? DBNull.Value;
                if (query.ParameterNames != null)
                    parameter.ParameterName = query.ParameterNames[i];
                command.Parameters.Add(parameter);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var ordinals = columns.Select(c => reader.GetOrdinal(c.Name)).ToArray();
            var count = 0L;
            while (await reader.ReadAsync(cancellationToken))
            {
                if (++count > maxRows)
                    throw new QueryLimitException($"The database returned more than {maxRows} rows; narrow the query, e.g. with where or take");
                var row = new object?[columns.Count];
                for (var i = 0; i < columns.Count; i++)
                    row[i] = Normalize(reader.GetValue(ordinals[i]), columns[i].Type);
                yield return row;
            }
        }

        public static object? Normalize(object? value, ScalarType type)
        {
            if (value == null || value is DBNull)
                return null;

            return type switch
            {
                ScalarType.Long => Convert.ToInt64(value, CultureInfo.InvariantCulture),
                ScalarType.Real => Convert.ToDouble(value, CultureInfo.InvariantCulture),
                ScalarType.Decimal when value is double number => decimal.Parse(number.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture),
                ScalarType.Decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
                ScalarType.Bool => Convert.ToBoolean(value, CultureInfo.InvariantCulture),
                ScalarType.String => Convert.ToString(value, CultureInfo.InvariantCulture),
                ScalarType.DateTime => Convert.ToDateTime(value, CultureInfo.InvariantCulture),
                ScalarType.TimeSpan when value is not TimeSpan => TimeSpan.FromSeconds(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
                _ => value,
            };
        }
    }
}

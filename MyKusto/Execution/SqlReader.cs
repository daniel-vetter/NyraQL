using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace MyKusto
{
    public static class SqlReader
    {
        public static TableStream Read(DbConnection connection, SqlQuery query, IReadOnlyList<ColumnDefinition> columns, CancellationToken cancellationToken = default) =>
            new(columns, ReadRowsAsync(connection, query, columns, cancellationToken));

        private static async IAsyncEnumerable<IReadOnlyList<object?>> ReadRowsAsync(DbConnection connection, SqlQuery query, IReadOnlyList<ColumnDefinition> columns, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = query.Sql;
            foreach (var value in query.Parameters)
            {
                var parameter = command.CreateParameter();
                parameter.Value = value ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var ordinals = columns.Select(c => reader.GetOrdinal(c.Name)).ToArray();
            while (await reader.ReadAsync(cancellationToken))
            {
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
                ScalarType.Decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
                ScalarType.Bool => Convert.ToBoolean(value, CultureInfo.InvariantCulture),
                ScalarType.String => Convert.ToString(value, CultureInfo.InvariantCulture),
                ScalarType.DateTime => Convert.ToDateTime(value, CultureInfo.InvariantCulture),
                _ => value,
            };
        }
    }
}

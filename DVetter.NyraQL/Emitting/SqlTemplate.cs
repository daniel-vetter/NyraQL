using System.Text;

namespace DVetter.NyraQL
{
    public static class SqlTemplate
    {
        public static Func<SqlCall, string> Translation(string template)
        {
            GetPlaceholders(template);
            return call => Render(template, name => call[name]);
        }

        public static void ValidateTranslation(string template, FunctionDefinition function)
        {
            foreach (var name in GetPlaceholders(template))
            {
                var parameter = function.Parameters.FirstOrDefault(p => p.Name == name)
                    ?? throw new ArgumentException($"The SQL for '{function.Name}' uses {{{name}}}, but the function has no such parameter");
                if (!parameter.IsRequired)
                    throw new ArgumentException($"The SQL for '{function.Name}' uses the optional parameter {{{name}}}; translate it with code to handle a missing argument");
            }
        }

        public static IReadOnlyList<string> GetPlaceholders(string sql)
        {
            var placeholders = new List<string>();
            Render(sql, name =>
            {
                placeholders.Add(name);
                return "";
            });
            return placeholders;
        }

        public static string Render(string sql, Func<string, string> placeholder)
        {
            var result = new StringBuilder();
            for (var i = 0; i < sql.Length; i++)
            {
                var c = sql[i];
                if (c is '{' or '}' && i + 1 < sql.Length && sql[i + 1] == c)
                {
                    result.Append(c);
                    i++;
                    continue;
                }
                if (c == '}')
                    throw new FormatException($"Unexpected '}}' at position {i} in SQL template; write '}}}}' for a literal brace");
                if (c != '{')
                {
                    result.Append(c);
                    continue;
                }

                var end = sql.IndexOf('}', i + 1);
                var name = end < 0 ? "" : sql[(i + 1)..end];
                if (name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_') || !name.All(ch => char.IsLetterOrDigit(ch) || ch == '_'))
                    throw new FormatException($"Invalid placeholder at position {i} in SQL template; use {{name}} or '{{{{' for a literal brace");
                result.Append(placeholder(name));
                i = end;
            }
            return result.ToString();
        }
    }
}

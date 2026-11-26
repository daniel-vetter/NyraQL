using System.Diagnostics.CodeAnalysis;

namespace MyKusto
{
    public partial class Parser
    {
        private bool TryParsePipeExpression([NotNullWhen(true)] out ExpressionNode? expression)
        {
            if (!TryParseExpression(out expression))
                return false;

            expression = ParsePipes(expression);
            return true;
        }

        private ExpressionNode ParsePipes(ExpressionNode source)
        {
            while (TryParseTokenSkipping("|", out var pipe, ")", ","))
            {
                if (!TryParseQueryOperator(out var queryOperator))
                    queryOperator = QueryOperatorNode.CreateMissing("Query operator expected");
                source = new PipeExpressionNode(source, pipe, queryOperator);
            }

            return source;
        }

        private bool TryParseQueryOperator([NotNullWhen(true)] out QueryOperatorNode? queryOperator)
        {
            if (TryParseKeyword("where", out var whereKeyword))
            {
                if (!TryParseExpression(out var condition))
                    condition = ExpressionNode.CreateMissing("Expression expected after 'where'");
                queryOperator = new WhereOperatorNode(whereKeyword, condition);
                return true;
            }

            if (TryParseKeyword("project", out var projectKeyword))
            {
                queryOperator = new ProjectOperatorNode(projectKeyword, ParseProjectionList());
                return true;
            }

            if (TryParseKeyword("extend", out var extendKeyword))
            {
                queryOperator = new ExtendOperatorNode(extendKeyword, ParseProjectionList());
                return true;
            }

            if (TryParseFunctionCall(out var call))
            {
                queryOperator = new FunctionCallOperatorNode(call);
                return true;
            }

            queryOperator = null;
            return false;
        }

        private ProjectionListNode ParseProjectionList()
        {
            var projections = new List<ProjectionNode>();
            var commas = new List<TokenNode>();

            if (!TryParseProjection(out var first))
                first = ProjectionNode.CreateMissing("Column expected");
            projections.Add(first);

            while (TryParseToken(",", out var comma))
            {
                commas.Add(comma);
                if (!TryParseProjection(out var projection))
                    projection = ProjectionNode.CreateMissing("Column expected");
                projections.Add(projection);
            }

            return new ProjectionListNode(projections, commas);
        }

        private bool TryParseProjection([NotNullWhen(true)] out ProjectionNode? projection)
        {
            var start = _reader.Position;
            if (TryParseIdentifier(out var name) && TryParseAssignToken(out var equals))
            {
                if (!TryParseExpression(out var value))
                    value = ExpressionNode.CreateMissing($"Expression expected after '{name.Text} ='");
                projection = new NamedProjectionNode(name, equals, value);
                return true;
            }

            _reader.Position = start;
            if (TryParseExpression(out var expression))
            {
                projection = new ExpressionProjectionNode(expression);
                return true;
            }

            projection = null;
            return false;
        }

        private bool TryParseAssignToken([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                if (_reader.Peek() != '=' || _reader.Peek(1) == '=' || _reader.Peek(1) == '~')
                    return false;
                _reader.Read();
                return true;
            }, out token);
        }
    }
}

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

            if (TryParseFunctionCall(out var call))
            {
                queryOperator = new FunctionCallOperatorNode(call);
                return true;
            }

            queryOperator = null;
            return false;
        }
    }
}

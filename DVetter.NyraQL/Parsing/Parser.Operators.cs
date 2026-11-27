using System.Diagnostics.CodeAnalysis;

namespace DVetter.NyraQL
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
            while (TryParseTokenSkipping("|", out var pipe, ")", ",", ";"))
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

            if (TryParseCompoundKeyword("project-away", out var awayKeyword))
            {
                var columns = new List<ExpressionNode> { ParseColumnReference() };
                var commas = new List<TokenNode>();
                while (TryParseToken(",", out var comma))
                {
                    commas.Add(comma);
                    columns.Add(ParseColumnReference());
                }
                queryOperator = new ProjectAwayOperatorNode(awayKeyword, new ExpressionListNode(columns, commas));
                return true;
            }

            if (TryParseCompoundKeyword("project-rename", out var renameKeyword))
            {
                queryOperator = new ProjectRenameOperatorNode(renameKeyword, ParseProjectionList());
                return true;
            }

            if (TryParseKeyword("union", out var unionKeyword))
            {
                if (!TryParsePrimaryExpression(out var right))
                    right = ExpressionNode.CreateMissing("Table expected after 'union'");
                queryOperator = new UnionOperatorNode(unionKeyword, right);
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

            if (TryParseKeyword("sort", out var sortKeyword))
            {
                if (!TryParseKeyword("by", out var byKeyword))
                    byKeyword = TokenNode.CreateMissing("'by' expected after 'sort'");
                queryOperator = new SortOperatorNode(sortKeyword, byKeyword, ParseSortKeys());
                return true;
            }

            if (TryParseKeyword("take", out var takeKeyword))
            {
                if (!TryParseExpression(out var count))
                    count = ExpressionNode.CreateMissing("Number expected after 'take'");
                queryOperator = new TakeOperatorNode(takeKeyword, count);
                return true;
            }

            if (TryParseKeyword("summarize", out var summarizeKeyword))
            {
                var start = _reader.Position;
                ProjectionListNode aggregations;
                if (TryParseKeyword("by", out _))
                {
                    _reader.Position = start;
                    aggregations = new ProjectionListNode([], []);
                }
                else
                {
                    aggregations = ParseProjectionList();
                }

                if (TryParseKeyword("by", out var summarizeBy))
                    queryOperator = new SummarizeOperatorNode(summarizeKeyword, aggregations, summarizeBy, ParseProjectionList());
                else
                    queryOperator = new SummarizeOperatorNode(summarizeKeyword, aggregations, null, null);
                return true;
            }

            if (TryParseKeyword("distinct", out var distinctKeyword))
            {
                queryOperator = new DistinctOperatorNode(distinctKeyword, ParseProjectionList());
                return true;
            }

            if (TryParseKeyword("top", out var topKeyword))
            {
                if (!TryParseExpression(out var topCount))
                    topCount = ExpressionNode.CreateMissing("Number expected after 'top'");
                if (!TryParseKeyword("by", out var topBy))
                    topBy = TokenNode.CreateMissing("'by' expected after the number");
                queryOperator = new TopOperatorNode(topKeyword, topCount, topBy, ParseSortKeys());
                return true;
            }

            var countStart = _reader.Position;
            if (TryParseKeyword("count", out var countKeyword))
            {
                if (!TryParseToken("(", out _))
                {
                    queryOperator = new CountOperatorNode(countKeyword);
                    return true;
                }
                _reader.Position = countStart;
            }

            if (TryParseKeyword("join", out var joinKeyword))
            {
                queryOperator = ParseJoin(joinKeyword);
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

        private ExpressionNode ParseColumnReference() =>
            TryParseIdentifier(out var column) ? new NameReferenceNode(column) : ExpressionNode.CreateMissing("Column expected");

        private bool TryParseCompoundKeyword(string keyword, [NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                for (var i = 0; i < keyword.Length; i++)
                {
                    if (_reader.Peek(i) != keyword[i])
                        return false;
                }
                if (IsIdentifierPart(_reader.Peek(keyword.Length)))
                    return false;
                _reader.Position += keyword.Length;
                return true;
            }, out token);
        }

        private JoinOperatorNode ParseJoin(TokenNode joinKeyword)
        {
            var kind = TryParseKeyword("inner", out var inner) ? inner : TryParseKeyword("left", out var left) ? left : null;
            if (!TryParsePrimaryExpression(out var right))
                right = ExpressionNode.CreateMissing("Table expected after 'join'");
            if (!TryParseKeyword("on", out var onKeyword))
                return new JoinOperatorNode(joinKeyword, kind, right, TokenNode.CreateMissing("'on' expected after the table"), new JoinConditionListNode([], []));

            var conditions = new List<JoinConditionNode> { ParseJoinCondition() };
            var commas = new List<TokenNode>();
            while (TryParseToken(",", out var comma))
            {
                commas.Add(comma);
                conditions.Add(ParseJoinCondition());
            }
            return new JoinOperatorNode(joinKeyword, kind, right, onKeyword, new JoinConditionListNode(conditions, commas));
        }

        private JoinConditionNode ParseJoinCondition()
        {
            if (!TryParseIdentifier(out var leftColumn))
                return new JoinConditionNode(TokenNode.CreateMissing("Column expected"), null, null);
            if (!TryParseToken("==", out var equalsToken))
                return new JoinConditionNode(leftColumn, null, null);
            if (!TryParseIdentifier(out var rightColumn))
                rightColumn = TokenNode.CreateMissing("Column expected after '=='");
            return new JoinConditionNode(leftColumn, equalsToken, rightColumn);
        }

        private SortKeyListNode ParseSortKeys()
        {
            var keys = new List<SortKeyNode> { ParseSortKey() };
            var commas = new List<TokenNode>();
            while (TryParseToken(",", out var comma))
            {
                commas.Add(comma);
                keys.Add(ParseSortKey());
            }
            return new SortKeyListNode(keys, commas);
        }

        private SortKeyNode ParseSortKey()
        {
            if (!TryParseExpression(out var expression))
                return new SortKeyNode(ExpressionNode.CreateMissing("Column expected"), null);
            var direction = TryParseKeyword("asc", out var asc) ? asc : TryParseKeyword("desc", out var desc) ? desc : null;
            return new SortKeyNode(expression, direction);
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

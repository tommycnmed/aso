using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AppCore.Application.Features.DataStudio.Expressions;

public sealed class ExpressionParser
{
    public const int MaxLength = 4000;
    private const int MaxDepth = 64;

    private readonly string _source;
    private readonly List<Token> _tokens;
    private int _index;
    private int _depth;

    private ExpressionParser(string source)
    {
        _source = source;
        _tokens = Tokenize(source);
    }

    public static ExprNode Parse(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ExpressionException("Biểu thức trống.", source ?? "", 0);
        if (source.Length > MaxLength)
            throw new ExpressionException($"Biểu thức dài quá {MaxLength} ký tự.", source, MaxLength);

        var parser = new ExpressionParser(source);
        var node = parser.ParseExpression(0);
        var next = parser.Peek();
        if (next.Kind != TokenKind.End)
            throw parser.Error($"Không mong đợi '{next.Text}'.", next.Position);
        return node;
    }

    private const int PrecOr = 1;
    private const int PrecAnd = 2;
    private const int PrecNot = 3;
    private const int PrecCompare = 4;
    private const int PrecAdd = 5;
    private const int PrecMul = 6;
    private const int PrecUnary = 7;

    private ExprNode ParseExpression(int minPrecedence)
    {
        if (++_depth > MaxDepth)
            throw Error("Biểu thức lồng quá sâu.", Peek().Position);

        var left = ParsePrefix();

        while (true)
        {
            var token = Peek();
            var (precedence, op) = InfixOf(token);
            if (precedence == 0 || precedence <= minPrecedence)
                break;

            Next();
            if (op == "NOT IN")
                Next();
            if (op == "IS")
            {
                var negated = MatchKeyword("NOT");
                ExpectKeyword("NULL");
                left = new IsNullNode(token.Position, left, negated);
                continue;
            }
            if (op == "IN" || op == "NOT IN")
            {
                left = new InNode(token.Position, left, ParseList(), op == "NOT IN");
                continue;
            }

            var right = ParseExpression(precedence);
            left = new BinaryNode(token.Position, op, left, right);
        }

        _depth--;
        return left;
    }

    private ExprNode ParsePrefix()
    {
        var token = Next();
        switch (token.Kind)
        {
            case TokenKind.Number:
                return new LiteralNode(token.Position, LiteralKind.Number,
                    decimal.Parse(token.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
            case TokenKind.String:
                return new LiteralNode(token.Position, LiteralKind.Text, token.Text);
            case TokenKind.Symbol when token.Text == "(":
            {
                var inner = ParseExpression(0);
                Expect(")");
                return inner;
            }
            case TokenKind.Symbol when token.Text == "-":
                return new UnaryNode(token.Position, "-", ParseExpression(PrecUnary));
            case TokenKind.Identifier:
                return ParseIdentifier(token);
            case TokenKind.End:
                throw Error("Biểu thức kết thúc đột ngột.", token.Position);
            default:
                throw Error($"Không mong đợi '{token.Text}'.", token.Position);
        }
    }

    private ExprNode ParseIdentifier(Token token)
    {
        var upper = token.Text.ToUpperInvariant();
        switch (upper)
        {
            case "TRUE":
                return new LiteralNode(token.Position, LiteralKind.Boolean, true);
            case "FALSE":
                return new LiteralNode(token.Position, LiteralKind.Boolean, false);
            case "NULL":
                return new LiteralNode(token.Position, LiteralKind.Null, null);
            case "NOT":
                return new UnaryNode(token.Position, "NOT", ParseExpression(PrecNot));
            case "CASE":
                return ParseCase(token);
            case "AND" or "OR" or "IS" or "IN" or "WHEN" or "THEN" or "ELSE" or "END":
                throw Error($"Không mong đợi từ khoá '{token.Text}'.", token.Position);
        }

        if (Peek().Kind == TokenKind.Symbol && Peek().Text == "(")
        {
            Next();
            var args = new List<ExprNode>();
            if (!(Peek().Kind == TokenKind.Symbol && Peek().Text == ")"))
            {
                do
                {
                    args.Add(ParseExpression(0));
                }
                while (MatchSymbol(","));
            }
            Expect(")");
            return new CallNode(token.Position, upper, args);
        }

        return new FieldNode(token.Position, token.Text);
    }

    private ExprNode ParseCase(Token caseToken)
    {
        var whens = new List<CaseWhen>();
        while (MatchKeyword("WHEN"))
        {
            var condition = ParseExpression(0);
            ExpectKeyword("THEN");
            whens.Add(new CaseWhen(condition, ParseExpression(0)));
        }
        if (whens.Count == 0)
            throw Error("CASE cần ít nhất một nhánh WHEN.", Peek().Position);

        ExprNode? elseNode = null;
        if (MatchKeyword("ELSE"))
            elseNode = ParseExpression(0);
        ExpectKeyword("END");
        return new CaseNode(caseToken.Position, whens, elseNode);
    }

    private List<ExprNode> ParseList()
    {
        Expect("(");
        var items = new List<ExprNode>();
        do
        {
            items.Add(ParseExpression(0));
        }
        while (MatchSymbol(","));
        Expect(")");
        return items;
    }

    private (int Precedence, string Op) InfixOf(Token token)
    {
        if (token.Kind == TokenKind.Symbol)
        {
            return token.Text switch
            {
                "+" or "-" => (PrecAdd, token.Text),
                "*" or "/" or "%" => (PrecMul, token.Text),
                "=" => (PrecCompare, "="),
                "!=" or "<>" => (PrecCompare, "!="),
                "<" or "<=" or ">" or ">=" => (PrecCompare, token.Text),
                _ => (0, ""),
            };
        }
        if (token.Kind == TokenKind.Identifier)
        {
            switch (token.Text.ToUpperInvariant())
            {
                case "AND": return (PrecAnd, "AND");
                case "OR": return (PrecOr, "OR");
                case "IS": return (PrecCompare, "IS");
                case "IN": return (PrecCompare, "IN");
                case "NOT":
                    var after = PeekAt(1);
                    if (after.Kind == TokenKind.Identifier && after.Text.Equals("IN", StringComparison.OrdinalIgnoreCase))
                        return (PrecCompare, "NOT IN");
                    break;
            }
        }
        return (0, "");
    }

    private Token Peek() => _tokens[_index];

    private Token PeekAt(int offset) => _tokens[Math.Min(_index + offset, _tokens.Count - 1)];

    private Token Next()
    {
        var token = _tokens[_index];
        if (_index < _tokens.Count - 1)
            _index++;
        return token;
    }

    private bool MatchSymbol(string symbol)
    {
        var token = Peek();
        if (token.Kind == TokenKind.Symbol && token.Text == symbol)
        {
            Next();
            return true;
        }
        return false;
    }

    private bool MatchKeyword(string keyword)
    {
        var token = Peek();
        if (token.Kind == TokenKind.Identifier && token.Text.Equals(keyword, StringComparison.OrdinalIgnoreCase))
        {
            Next();
            return true;
        }
        return false;
    }

    private void Expect(string symbol)
    {
        if (!MatchSymbol(symbol))
            throw Error($"Thiếu '{symbol}'.", Peek().Position);
    }

    private void ExpectKeyword(string keyword)
    {
        if (!MatchKeyword(keyword))
            throw Error($"Thiếu từ khoá {keyword}.", Peek().Position);
    }

    private ExpressionException Error(string message, int position) => new(message, _source, position);

    private enum TokenKind
    {
        Number,
        String,
        Identifier,
        Symbol,
        End,
    }

    private readonly record struct Token(TokenKind Kind, string Text, int Position);

    private static List<Token> Tokenize(string source)
    {
        var tokens = new List<Token>();
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            var start = i;
            if (char.IsDigit(c) || (c == '.' && i + 1 < source.Length && char.IsDigit(source[i + 1])))
            {
                while (i < source.Length && char.IsDigit(source[i]))
                    i++;
                if (i < source.Length && source[i] == '.')
                {
                    i++;
                    while (i < source.Length && char.IsDigit(source[i]))
                        i++;
                }
                if (i < source.Length && (char.IsLetter(source[i]) || source[i] == '_'))
                    throw new ExpressionException("Số không hợp lệ.", source, start);
                tokens.Add(new Token(TokenKind.Number, source[start..i], start));
                continue;
            }

            if (c == '\'')
            {
                var sb = new StringBuilder();
                i++;
                while (true)
                {
                    if (i >= source.Length)
                        throw new ExpressionException("Chuỗi chưa đóng dấu '.", source, start);
                    if (source[i] == '\'')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '\'')
                        {
                            sb.Append('\'');
                            i += 2;
                            continue;
                        }
                        i++;
                        break;
                    }
                    sb.Append(source[i]);
                    i++;
                }
                tokens.Add(new Token(TokenKind.String, sb.ToString(), start));
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_' || source[i] == '.'))
                    i++;
                var text = source[start..i];
                if (text.EndsWith('.') || text.Contains(".."))
                    throw new ExpressionException($"Tên trường '{text}' không hợp lệ.", source, start);
                tokens.Add(new Token(TokenKind.Identifier, text, start));
                continue;
            }

            var two = i + 1 < source.Length ? source.Substring(i, 2) : null;
            if (two is "!=" or "<>" or "<=" or ">=")
            {
                tokens.Add(new Token(TokenKind.Symbol, two, start));
                i += 2;
                continue;
            }
            if ("+-*/%()=<>,".Contains(c))
            {
                tokens.Add(new Token(TokenKind.Symbol, c.ToString(), start));
                i++;
                continue;
            }

            throw new ExpressionException($"Ký tự không hợp lệ '{c}'.", source, start);
        }

        tokens.Add(new Token(TokenKind.End, "", source.Length));
        return tokens;
    }
}

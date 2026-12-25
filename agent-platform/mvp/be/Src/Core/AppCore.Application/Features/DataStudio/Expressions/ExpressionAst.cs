using System.Collections.Generic;

namespace AppCore.Application.Features.DataStudio.Expressions;

public abstract record ExprNode(int Position);

public enum LiteralKind
{
    Number,
    Text,
    Boolean,
    Null,
}

public sealed record LiteralNode(int Position, LiteralKind Kind, object? Value) : ExprNode(Position);

public sealed record FieldNode(int Position, string Name) : ExprNode(Position);

public sealed record UnaryNode(int Position, string Op, ExprNode Operand) : ExprNode(Position);

public sealed record BinaryNode(int Position, string Op, ExprNode Left, ExprNode Right) : ExprNode(Position);

public sealed record CallNode(int Position, string Name, IReadOnlyList<ExprNode> Args) : ExprNode(Position);

public sealed record CaseWhen(ExprNode Condition, ExprNode Result);

public sealed record CaseNode(int Position, IReadOnlyList<CaseWhen> Whens, ExprNode? Else) : ExprNode(Position);

public sealed record IsNullNode(int Position, ExprNode Operand, bool Negated) : ExprNode(Position);

public sealed record InNode(int Position, ExprNode Operand, IReadOnlyList<ExprNode> Items, bool Negated) : ExprNode(Position);

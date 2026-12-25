using System;

namespace AppCore.Application.Features.DataStudio.Expressions;

public sealed class ExpressionException : Exception
{
    public int Position { get; }

    public int Line { get; }

    public int Column { get; }

    public ExpressionException(string message, string source, int position)
        : base(message)
    {
        Position = position;
        (Line, Column) = ToLineColumn(source, position);
    }

    private static (int Line, int Column) ToLineColumn(string source, int position)
    {
        var line = 1;
        var column = 1;
        for (var i = 0; i < position && i < source.Length; i++)
        {
            if (source[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }
        return (line, column);
    }

    public string DisplayMessage => $"Dòng {Line}, cột {Column}: {Message}";
}

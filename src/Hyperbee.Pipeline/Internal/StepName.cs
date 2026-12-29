namespace Hyperbee.Pipeline.Internal;

internal static class StepName
{
    private const int MaxLength = 60;

    // The name of a method, or the source text of a lambda. The compiler's own name for a lambda says nothing about it.
    public static string From( Delegate next, string expression )
    {
        if ( expression == null )
            return next.Target is IStepSource ? "Pipeline" : next.Method.Name;

        // skip reflection for lambdas, because pipelines are built often
        if ( expression.Contains( "=>" ) || next.Target is IStepSource )
            return Shorten( expression );

        var name = next.Method.Name;
        return name[0] == '<' ? Shorten( expression ) : name;
    }

    // The method that the middleware is in, when it is a lambda: <WithLogging>b__0_0 is WithLogging.
    public static string From( Delegate middleware )
    {
        var name = middleware.Method.Name;
        var start = name.LastIndexOf( '<' ) + 1;
        var end = start == 0 ? -1 : name.IndexOf( '>', start );

        return end > start ? name[start..end] : name;
    }

    // A command, without the arity of a generic type.
    public static string From( Type type )
    {
        var name = type.Name;
        var arity = name.IndexOf( '`' );

        return arity < 0 ? name : name[..arity];
    }

    // One line, of a length that fits in a log entry.
    private static string Shorten( string expression )
    {
        if ( expression.Length <= MaxLength && expression.AsSpan().IndexOfAny( '\r', '\n', '\t' ) < 0 )
            return expression;

        Span<char> text = stackalloc char[MaxLength];
        var length = 0;

        foreach ( var c in expression )
        {
            var isSpace = char.IsWhiteSpace( c );

            if ( isSpace && (length == 0 || text[length - 1] == ' ') )
                continue;

            if ( length == MaxLength )
            {
                "...".AsSpan().CopyTo( text[^3..] );
                break;
            }

            text[length++] = isSpace ? ' ' : c;
        }

        return text[..length].TrimEnd().ToString();
    }
}

using System.Diagnostics;

namespace Hyperbee.Pipeline;

/// <summary>
/// Describes one step of a built pipeline. See <see cref="PipelineDescriptionExtensions"/>.
/// </summary>
[DebuggerDisplay( "{ToString(),nq}" )]
public sealed class PipelineStep
{
    internal PipelineStep( string kind, string name, string location, IReadOnlyList<PipelineStep> steps )
    {
        Kind = kind;
        Name = name;
        Location = location;
        Steps = steps;
    }

    /// <summary>
    /// The builder method that added the step, such as <c>Pipe</c>, <c>Call</c>, or <c>Wrap</c>. A branch of <c>WaitAll</c> is a <c>Branch</c>.
    /// </summary>
    public string Kind { get; }

    /// <summary>
    /// The name of the step, or <c>null</c> for a block that has no name. A name that a configure action sets is not known until the step runs.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The file name and line where the step was added, such as <c>PlaceOrderCommand.cs:42</c>, or <c>null</c> if it is not known.
    /// </summary>
    public string Location { get; }

    /// <summary>
    /// The steps inside this one: those of a block, of a composed command or pipeline, or those that a wrap surrounds.
    /// </summary>
    public IReadOnlyList<PipelineStep> Steps { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        var text = Name == null ? Kind : $"{Kind} {Name}";
        return Location == null ? text : $"{text} ({Location})";
    }
}

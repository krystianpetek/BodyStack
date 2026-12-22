namespace BodyStack.Server.Domain.Exceptions;

/// <summary>A visitor tried to change something in the demo, which all visitors share.</summary>
public sealed class DemoReadOnlyException()
    : DomainException("demo_read_only", "This cannot be changed in the demo.");

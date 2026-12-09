namespace Domain;

public enum ErrorKind { Invalid, NotFound, Conflict, NotAllowed }

/// <summary>A broken business rule. The message is safe to show to the user.</summary>
public class RuleException(ErrorKind kind, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;
}
namespace Kese.Domain.Common;

/// <summary>
/// Thrown when a business rule is broken (for example an empty owner name).
/// The API turns it into a 400 response instead of a 500.
/// </summary>
public class DomainException(string message) : Exception(message);

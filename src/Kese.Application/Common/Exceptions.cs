namespace Kese.Application.Common;

// The API turns each of these into a specific HTTP status (see ApiExceptionHandler).

/// <summary>404: something the request points at does not exist.</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>
/// 409: another request changed the same data at the same time.
/// Nothing was saved, so the client can safely retry.
/// </summary>
public sealed class ConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>422: an Idempotency-Key that was already used is sent with a different request.</summary>
public sealed class IdempotencyKeyMismatchException(string message) : Exception(message);

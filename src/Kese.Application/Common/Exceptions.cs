namespace Kese.Application.Common;

// The API turns each of these into a specific HTTP status (see ApiExceptionHandler).

/// <summary>404: something the request points at does not exist.</summary>
public sealed class NotFoundException(string message) : Exception(message);

/// <summary>
/// 409: the request clashes with data that already exists (an email that is already
/// registered), or another request changed the same data at the same time.
/// Nothing was saved.
/// </summary>
public sealed class ConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);

/// <summary>422: an Idempotency-Key that was already used is sent with a different request.</summary>
public sealed class IdempotencyKeyMismatchException(string message) : Exception(message);

/// <summary>401: wrong email or password.</summary>
public sealed class AuthenticationFailedException(string message) : Exception(message);

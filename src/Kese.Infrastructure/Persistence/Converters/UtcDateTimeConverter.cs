using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Kese.Infrastructure.Persistence.Converters;

// SQLite has no date type and forgets that a value was UTC.
// This marks it as UTC again when reading, so the API returns "...Z".
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v,
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

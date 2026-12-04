using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Kese.Api.OpenApi;

// The document says "every operation needs a Bearer token". Register and login do not,
// so they get an empty requirement list, which in OpenAPI means "no token needed".
internal sealed class AllowAnonymousOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            operation.Security = [];

        return Task.CompletedTask;
    }
}

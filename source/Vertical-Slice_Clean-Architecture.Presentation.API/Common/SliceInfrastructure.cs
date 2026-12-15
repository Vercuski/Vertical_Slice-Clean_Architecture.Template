using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
#if (!SourceGenerators)
using Microsoft.Extensions.DependencyInjection.Extensions;
#endif
using Microsoft.Extensions.Options;
#if (SourceGenerators)
using Vercuski.BuildingBlocks.Generators;
#else
using System.Reflection;
#endif

namespace Vertical_Slice_Clean_Architecture.Presentation.API.Common;

/// <summary>
/// Implemented by a feature slice to register its own HTTP route(s).
/// </summary>
/// <remarks>
/// <see cref="SliceRegistration.AddSlices"/> discovers and registers implementations, and
/// <see cref="SliceRegistration.MapSlices"/> maps them, so a new slice needs no changes to <c>Program.cs</c>.
/// </remarks>
public interface IEndpoint
{
    /// <summary>
    /// Maps this slice's route(s) onto the application's routing table.
    /// </summary>
    /// <param name="app">The route builder to add the endpoint(s) to.</param>
    void MapEndpoint(IEndpointRouteBuilder app);
}

/// <summary>
/// Marker interface for a feature slice's request handler.
/// </summary>
/// <remarks>
/// <see cref="SliceRegistration.AddSlices"/> registers every concrete implementation as a scoped
/// service under its own concrete type, so endpoints can take the handler as a parameter.
/// </remarks>
public interface ISliceHandler;

#if (SourceGenerators)
/// <summary>
/// Extension methods that register and map vertical slices. The registrations are written at compile time by
/// the Vercuski.BuildingBlocks.Generators source generator, so nothing is scanned at startup.
/// </summary>
public static partial class SliceRegistration
#else
/// <summary>
/// Extension methods that discover, register and map vertical slices by assembly scanning.
/// </summary>
public static class SliceRegistration
#endif
{
#if (SourceGenerators)
    /// <summary>
    /// Registers every slice component in this assembly. The source generator writes the body at compile time,
    /// one registration per class, so a new slice is picked up as soon as it compiles.
    /// </summary>
    /// <param name="services">The service collection to add registrations to.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <remarks>
    /// Only concrete, non-generic classes are considered:
    /// <list type="bullet">
    ///   <item><description>Each <see cref="ISliceHandler"/> is registered as a scoped service under its concrete type.</description></item>
    ///   <item><description>Each <see cref="IEndpoint"/> is registered as a singleton <see cref="IEndpoint"/>, once each.</description></item>
    ///   <item><description>Each FluentValidation validator, including internal ones, is registered as a scoped <see cref="IValidator{T}"/>.</description></item>
    /// </list>
    /// Calling it more than once adds nothing twice.
    /// </remarks>
    [RegisterImplementations(typeof(ISliceHandler), AsSelf = true)]
    [RegisterImplementations(typeof(IEndpoint), Lifetime = RegistrationLifetime.Singleton)]
    [RegisterImplementations(typeof(IValidator<>))]
    public static partial IServiceCollection AddSlices(this IServiceCollection services);

#else
    /// <summary>
    /// Scans <paramref name="assembly"/> and registers every slice component it finds.
    /// </summary>
    /// <param name="services">The service collection to add registrations to.</param>
    /// <param name="assembly">The assembly to scan, usually the API assembly.</param>
    /// <returns>The same <paramref name="services"/> instance, for chaining.</returns>
    /// <remarks>
    /// Only concrete, non-generic classes are considered:
    /// <list type="bullet">
    ///   <item><description>Each <see cref="ISliceHandler"/> is registered as a scoped service under its concrete type.</description></item>
    ///   <item><description>Each <see cref="IEndpoint"/> is registered as a singleton <see cref="IEndpoint"/>. <c>TryAddEnumerable</c> prevents duplicates if this method is called more than once.</description></item>
    ///   <item><description>All FluentValidation validators, including internal ones, are registered.</description></item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddSlices(this IServiceCollection services, Assembly assembly)
    {
        var concreteTypes = assembly.DefinedTypes
            .Where(t => t is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

        foreach (var type in concreteTypes)
        {
            if (typeof(ISliceHandler).IsAssignableFrom(type))
            {
                services.AddScoped(type);
            }

            if (typeof(IEndpoint).IsAssignableFrom(type))
            {
                services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IEndpoint), type));
            }
        }

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        return services;
    }

#endif
    /// <summary>
    /// Resolves every registered <see cref="IEndpoint"/> and calls <see cref="IEndpoint.MapEndpoint"/> on it.
    /// </summary>
    /// <param name="app">The route builder (typically the <c>WebApplication</c>) to map routes onto.</param>
    /// <returns>The same <paramref name="app"/> instance, for chaining.</returns>
    /// <remarks>Call this after the application is built and after <see cref="AddSlices"/> has run.</remarks>
    public static IEndpointRouteBuilder MapSlices(this IEndpointRouteBuilder app)
    {
        // One route group with no prefix, so filters that apply to every slice are added once here.
        var slices = app.MapGroup(string.Empty)
            .AddEndpointFilter<ProblemDetailsFilter>();

        foreach (var endpoint in app.ServiceProvider.GetServices<IEndpoint>())
        {
            endpoint.MapEndpoint(slices);
        }

        return app;
    }

    /// <summary>
    /// Adds FluentValidation of the <typeparamref name="TRequest"/> argument to a route, and declares
    /// in OpenAPI that the route can return a validation problem response.
    /// </summary>
    /// <typeparam name="TRequest">The request type to validate. An <see cref="IValidator{T}"/> for it must be registered.</typeparam>
    /// <param name="builder">The route handler builder to add the filter to.</param>
    /// <returns>The same <paramref name="builder"/> instance, for chaining.</returns>
    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
    {
        return builder.AddEndpointFilter<ValidationFilter<TRequest>>().ProducesValidationProblem();
    }
}

/// <summary>
/// Endpoint filter that validates the <typeparamref name="TRequest"/> argument with FluentValidation
/// before the route handler runs.
/// </summary>
/// <typeparam name="TRequest">The request type to validate.</typeparam>
public sealed class ValidationFilter<TRequest> : IEndpointFilter
{
    /// <summary>
    /// Validates the request and either short-circuits with an error response or calls the next step in the pipeline.
    /// </summary>
    /// <param name="context">The filter context, which holds the handler arguments and the current <see cref="HttpContext"/>.</param>
    /// <param name="next">The next filter, or the route handler itself.</param>
    /// <returns>
    /// <list type="bullet">
    ///   <item><description>A <c>400 Bad Request</c> problem response if no <typeparamref name="TRequest"/> argument is present.</description></item>
    ///   <item><description>A <c>400</c> validation problem response listing the errors if validation fails.</description></item>
    ///   <item><description>Otherwise, the result of <paramref name="next"/>.</description></item>
    /// </list>
    /// </returns>
    /// <exception cref="InvalidOperationException">No <see cref="IValidator{T}"/> for <typeparamref name="TRequest"/> is registered.</exception>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.Arguments.OfType<TRequest>().FirstOrDefault();
        if (request is null)
        {
            return TypedResults.Problem(
                title: "Request body is required.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var validator = context.HttpContext.RequestServices.GetRequiredService<IValidator<TRequest>>();
        var result = await validator.ValidateAsync(request, context.HttpContext.RequestAborted);

        return result.IsValid
            ? await next(context)
            : TypedResults.ValidationProblem(result.ToDictionary());
    }
}

/// <summary>
/// Endpoint filter, applied to every slice by <see cref="SliceRegistration.MapSlices"/>, that runs the
/// application's <see cref="ProblemDetailsOptions.CustomizeProblemDetails"/> on problem bodies a slice
/// returns itself (for example <see cref="Problems.Conflict"/>).
/// </summary>
/// <remarks>
/// ASP.NET Core applies <see cref="ProblemDetailsOptions.CustomizeProblemDetails"/> only to bodies
/// written through <see cref="IProblemDetailsService"/> (unhandled exceptions, validation problems,
/// empty error status codes). A typed result such as <c>Conflict&lt;ProblemDetails&gt;</c> is serialized
/// directly, so without this filter it would miss members such as <c>correlationId</c>.
/// </remarks>
public sealed class ProblemDetailsFilter : IEndpointFilter
{
    /// <summary>
    /// Runs the slice, then customizes the <see cref="ProblemDetails"/> in its result, if any.
    /// </summary>
    /// <param name="context">The filter context, which holds the current <see cref="HttpContext"/>.</param>
    /// <param name="next">The next filter, or the route handler itself.</param>
    /// <returns>The slice's result, unchanged apart from its problem body.</returns>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var result = await next(context);

        // Slices return Results<...> unions; the problem body is on the result inside them.
        var inner = result is INestedHttpResult nested ? nested.Result : result;
        if (inner is IValueHttpResult { Value: ProblemDetails problemDetails })
        {
            var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value;
            options.CustomizeProblemDetails?.Invoke(new ProblemDetailsContext
            {
                HttpContext = context.HttpContext,
                ProblemDetails = problemDetails,
            });
        }

        return result;
    }
}

/// <summary>
/// Factory methods for typed RFC 9457 <see cref="ProblemDetails"/> error responses, so every slice reports errors in the same shape.
/// </summary>
public static class Problems
{
    /// <summary>
    /// Creates a <c>404 Not Found</c> response with a <see cref="ProblemDetails"/> body.
    /// </summary>
    /// <param name="title">A short, human-readable summary of the problem.</param>
    /// <param name="detail">An explanation specific to this occurrence of the problem.</param>
    /// <returns>A typed <c>404</c> result.</returns>
    public static NotFound<ProblemDetails> NotFound(string title, string detail)
    {
        return TypedResults.NotFound(new ProblemDetails
        {
            Title = title,
            Detail = detail,
            Status = StatusCodes.Status404NotFound,
        });
    }

    /// <summary>
    /// Creates a <c>409 Conflict</c> response with a <see cref="ProblemDetails"/> body.
    /// </summary>
    /// <param name="title">A short, human-readable summary of the problem.</param>
    /// <param name="detail">An explanation specific to this occurrence of the problem.</param>
    /// <returns>A typed <c>409</c> result.</returns>
    public static Conflict<ProblemDetails> Conflict(string title, string detail)
    {
        return TypedResults.Conflict(new ProblemDetails
        {
            Title = title,
            Detail = detail,
            Status = StatusCodes.Status409Conflict,
        });
    }
}

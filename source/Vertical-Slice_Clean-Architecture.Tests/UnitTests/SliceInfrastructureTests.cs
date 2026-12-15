using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Vertical_Slice_Clean_Architecture.Presentation.API.Common;
using Vertical_Slice_Clean_Architecture.Presentation.API.Features.Sample;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Tests the shared slice plumbing in <c>Common</c>: discovery and registration, the validation and
/// problem-details endpoint filters, and the <see cref="Problems"/> helpers.
/// </summary>
[TestFixture]
public class SliceInfrastructureTests
{
    /// <summary>
    /// <see cref="SliceRegistration.AddSlices"/> registers every handler (scoped), every endpoint
    /// (singleton, once each) and every validator in the assembly.
    /// </summary>
    [Test]
    public void AddSlices_Should_RegisterHandlersEndpointsAndValidators()
    {
        var services = new ServiceCollection();

#if (SourceGenerators)
        services.AddSlices();
#else
        services.AddSlices(typeof(Program).Assembly);
#endif

        var endpoints = services.Where(d => d.ServiceType == typeof(IEndpoint)).ToList();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(LifetimeOf(services, typeof(GetSample.Handler)), Is.EqualTo(ServiceLifetime.Scoped));
            Assert.That(LifetimeOf(services, typeof(PostSample.Handler)), Is.EqualTo(ServiceLifetime.Scoped));
            Assert.That(endpoints.Select(d => d.ImplementationType), Is.EquivalentTo([typeof(GetSample.Endpoint), typeof(PostSample.Endpoint)]));
            Assert.That(endpoints.Select(d => d.Lifetime), Is.All.EqualTo(ServiceLifetime.Singleton));
            Assert.That(services.Any(d => d.ServiceType == typeof(IValidator<PostSample.Command>)), Is.True);
        }
    }

    /// <summary>
    /// A request with no body never reaches the handler; the filter answers with a 400 problem.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValidationFilter_Should_Return400_WhenTheBodyIsMissing()
    {
        var (result, nextCalled) = await RunValidationFilterAsync(arguments: []);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(nextCalled, Is.False);
            Assert.That((result as ProblemHttpResult)?.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
            Assert.That((result as ProblemHttpResult)?.ProblemDetails.Title, Is.EqualTo("Request body is required."));
        }
    }

    /// <summary>
    /// An invalid request never reaches the handler; the filter answers with a validation problem
    /// listing every invalid field.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValidationFilter_Should_ReturnAValidationProblem_WhenTheRequestIsInvalid()
    {
        var (result, nextCalled) = await RunValidationFilterAsync(new PostSample.Command(string.Empty, "not-an-email"));

        var problem = result as ValidationProblem;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(nextCalled, Is.False);
            Assert.That(problem?.StatusCode, Is.EqualTo(StatusCodes.Status400BadRequest));
            Assert.That(problem?.ProblemDetails.Errors.Keys, Is.EquivalentTo(expected));
        }
    }

    /// <summary>
    /// A valid request is passed to the handler, and the handler's result is returned unchanged.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ValidationFilter_Should_CallTheHandler_WhenTheRequestIsValid()
    {
        var (result, nextCalled) = await RunValidationFilterAsync(new PostSample.Command("Valid", "valid@example.com"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(nextCalled, Is.True);
            Assert.That(result, Is.SameAs(HandlerResult));
        }
    }

    /// <summary>
    /// A problem returned inside a <c>Results&lt;...&gt;</c> union is customized the same way as the
    /// framework's own problems (so it gains, for example, the correlation ID).
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ProblemDetailsFilter_Should_CustomizeAProblemInsideAResultsUnion()
    {
        Results<Created<PostSample.Response>, Conflict<ProblemDetails>> union = Problems.Conflict("Conflict", "Detail");

        var (result, customized) = await RunProblemDetailsFilterAsync(union);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.SameAs(union));
            Assert.That(customized, Is.EqualTo(1));
            Assert.That(((Conflict<ProblemDetails>)union.Result).Value!.Extensions["customized"], Is.True);
        }
    }

    /// <summary>
    /// A problem returned directly (not in a union) is customized too.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task ProblemDetailsFilter_Should_CustomizeAProblemReturnedDirectly()
    {
        var notFound = Problems.NotFound("Missing", "Detail");

        var (_, customized) = await RunProblemDetailsFilterAsync(notFound);

        Assert.That(customized, Is.EqualTo(1));
    }

    /// <summary>
    /// Results that carry no problem are left alone.
    /// </summary>
    /// <param name="kind">Which non-problem result the handler returns.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [TestCase("ok")]
    [TestCase("okInUnion")]
    [TestCase("noValue")]
    [TestCase("null")]
    public async Task ProblemDetailsFilter_Should_LeaveOtherResultsAlone(string kind)
    {
        Results<Ok<GetSample.Response>, NotFound> okInUnion = TypedResults.Ok(new GetSample.Response(Guid.NewGuid(), "Name", "e@example.com", true));
        object? handlerResult = kind switch
        {
            "ok" => TypedResults.Ok("plain value"),
            "okInUnion" => okInUnion,
            "noValue" => TypedResults.NoContent(),
            _ => null,
        };

        var (result, customized) = await RunProblemDetailsFilterAsync(handlerResult);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.SameAs(handlerResult));
            Assert.That(customized, Is.Zero);
        }
    }

    /// <summary>
    /// <see cref="Problems.NotFound"/> builds a 404 problem with the given title and detail.
    /// </summary>
    [Test]
    public void Problems_NotFound_Should_BuildA404Problem()
    {
        var result = Problems.NotFound("Not here", "Nothing with that id.");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(result.Value!.Status, Is.EqualTo(StatusCodes.Status404NotFound));
            Assert.That(result.Value.Title, Is.EqualTo("Not here"));
            Assert.That(result.Value.Detail, Is.EqualTo("Nothing with that id."));
        }
    }

    /// <summary>
    /// <see cref="Problems.Conflict"/> builds a 409 problem with the given title and detail.
    /// </summary>
    [Test]
    public void Problems_Conflict_Should_BuildA409Problem()
    {
        var result = Problems.Conflict("Clash", "Already exists.");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(StatusCodes.Status409Conflict));
            Assert.That(result.Value!.Status, Is.EqualTo(StatusCodes.Status409Conflict));
            Assert.That(result.Value.Title, Is.EqualTo("Clash"));
            Assert.That(result.Value.Detail, Is.EqualTo("Already exists."));
        }
    }

    /// <summary>
    /// The value the stand-in handler returns from the validation filter tests.
    /// </summary>
    private static readonly object HandlerResult = new();
    private static readonly string[] expected = ["Name", "Email"];

    /// <summary>
    /// Runs <see cref="ValidationFilter{TRequest}"/> for <see cref="PostSample.Command"/> with the
    /// real validator and a stand-in handler.
    /// </summary>
    /// <param name="arguments">The endpoint's bound arguments.</param>
    /// <returns>The filter's result, and whether the handler was called.</returns>
    private static async Task<(object? Result, bool NextCalled)> RunValidationFilterAsync(params object?[] arguments)
    {
        await using var services = new ServiceCollection()
            .AddScoped<IValidator<PostSample.Command>, PostSample.Validator>()
            .BuildServiceProvider();
        var context = new DefaultEndpointFilterInvocationContext(
            new DefaultHttpContext { RequestServices = services },
            arguments);

        var nextCalled = false;
        var result = await new ValidationFilter<PostSample.Command>().InvokeAsync(context, _ =>
        {
            nextCalled = true;
            return ValueTask.FromResult<object?>(HandlerResult);
        });

        return (result, nextCalled);
    }

    /// <summary>
    /// Runs <see cref="ProblemDetailsFilter"/> around a stand-in handler returning <paramref name="handlerResult"/>,
    /// with a problem-details customization that marks what it touches.
    /// </summary>
    /// <param name="handlerResult">What the handler returns.</param>
    /// <returns>The filter's result, and how many times the customization ran.</returns>
    private static async Task<(object? Result, int Customized)> RunProblemDetailsFilterAsync(object? handlerResult)
    {
        var customized = 0;
        await using var services = new ServiceCollection()
            .AddProblemDetails(options => options.CustomizeProblemDetails = context =>
            {
                customized++;
                context.ProblemDetails.Extensions["customized"] = true;
            })
            .BuildServiceProvider();
        var context = new DefaultEndpointFilterInvocationContext(new DefaultHttpContext { RequestServices = services });

        var result = await new ProblemDetailsFilter().InvokeAsync(context, _ => ValueTask.FromResult(handlerResult));

        return (result, customized);
    }

    /// <summary>
    /// Gets the lifetime <paramref name="serviceType"/> is registered with.
    /// </summary>
    /// <param name="services">The registrations.</param>
    /// <param name="serviceType">The service.</param>
    /// <returns>The lifetime, or <see langword="null"/> if it is not registered.</returns>
    private static ServiceLifetime? LifetimeOf(IServiceCollection services, Type serviceType)
    {
        return services.SingleOrDefault(d => d.ServiceType == serviceType)?.Lifetime;
    }
}

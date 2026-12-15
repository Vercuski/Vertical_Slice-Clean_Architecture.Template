#if (!SharedPackages)
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using Vertical_Slice_Clean_Architecture.Infrastructure.Correlation;

namespace Vertical_Slice_Clean_Architecture.Tests.UnitTests;

/// <summary>
/// Unit tests for <see cref="CorrelationIdMiddleware"/> and <see cref="CorrelationIdAccessor"/>.
/// The response header itself is covered by the host tests, because it is written when the
/// response starts.
/// </summary>
[TestFixture]
public class CorrelationIdMiddlewareTests
{
    /// <summary>
    /// Short values made of ID characters are accepted.
    /// </summary>
    /// <param name="value">The incoming header value.</param>
    [TestCase("3fa85f64-5717-4562-b3fc-2c963f66afa6")]
    [TestCase("order-123:abc_DEF.7")]
    [TestCase("a")]
    public void IsValid_Should_AcceptPlainIds(string value)
    {
        Assert.That(CorrelationIdMiddleware.IsValid(value), Is.True);
    }

    /// <summary>
    /// Empty, oversized, multi-valued and markup-like values are rejected, because the value is
    /// echoed in a response header and written to logs.
    /// </summary>
    /// <param name="value">The incoming header value.</param>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("has space")]
    [TestCase("a,b")]
    [TestCase("<script>")]
    [TestCase("line\r\nbreak")]
    public void IsValid_Should_RejectUnsafeValues(string? value)
    {
        Assert.That(CorrelationIdMiddleware.IsValid(value), Is.False);
    }

    /// <summary>
    /// The length limit is inclusive.
    /// </summary>
    [Test]
    public void IsValid_Should_EnforceTheMaximumLength()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CorrelationIdMiddleware.IsValid(new string('a', CorrelationIdMiddleware.MaxLength)), Is.True);
            Assert.That(CorrelationIdMiddleware.IsValid(new string('a', CorrelationIdMiddleware.MaxLength + 1)), Is.False);
        }
    }

    /// <summary>
    /// A valid incoming ID is what the rest of the pipeline sees through the accessor.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task InvokeAsync_Should_ReuseAValidIncomingId()
    {
        var accessor = new CorrelationIdAccessor();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "order-123";
        string? seenDownstream = null;
        var middleware = new CorrelationIdMiddleware(_ =>
        {
            seenDownstream = accessor.CorrelationId;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context, accessor, NullLogger<CorrelationIdMiddleware>.Instance);

        Assert.That(seenDownstream, Is.EqualTo("order-123"));
    }

    /// <summary>
    /// Without a usable incoming ID, a new GUID is generated for the request.
    /// </summary>
    /// <param name="incoming">The incoming header value, or <see langword="null"/> for none.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [TestCase(null)]
    [TestCase("<script>")]
    public async Task InvokeAsync_Should_GenerateAnIdWhenNoneIsUsable(string? incoming)
    {
        var accessor = new CorrelationIdAccessor();
        var context = new DefaultHttpContext();
        if (incoming is not null)
        {
            context.Request.Headers[CorrelationIdMiddleware.HeaderName] = incoming;
        }

        string? seenDownstream = null;
        var middleware = new CorrelationIdMiddleware(_ =>
        {
            seenDownstream = accessor.CorrelationId;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context, accessor, NullLogger<CorrelationIdMiddleware>.Instance);

        Assert.That(Guid.TryParse(seenDownstream, out _), Is.True, $"'{seenDownstream}' is not a GUID.");
    }

    /// <summary>
    /// Concurrent flows keep their own IDs, so one request never sees another's.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Accessor_Should_IsolateConcurrentFlows()
    {
        var accessor = new CorrelationIdAccessor();

        var observed = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            accessor.Set($"flow-{i}");
            await Task.Delay(10);
            return accessor.CorrelationId == $"flow-{i}";
        })));

        Assert.That(observed, Is.All.True);
    }

    /// <summary>
    /// The correlation ID is written to the response header when the response starts.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task InvokeAsync_Should_WriteTheIdToTheResponseHeader()
    {
        var context = new DefaultHttpContext();
        var response = new StartableResponseFeature();
        context.Features.Set<IHttpResponseFeature>(response);
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "header-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context, new CorrelationIdAccessor(), NullLogger<CorrelationIdMiddleware>.Instance);
        await response.StartAsync();

        Assert.That(context.Response.Headers[CorrelationIdMiddleware.HeaderName].ToString(), Is.EqualTo("header-123"));
    }

    /// <summary>
    /// The correlation ID is tagged on the current trace activity, so traces and logs can be joined.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task InvokeAsync_Should_TagTheCurrentActivity()
    {
        using var activity = new Activity("request").Start();
        var context = new DefaultHttpContext();
        context.Request.Headers[CorrelationIdMiddleware.HeaderName] = "trace-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context, new CorrelationIdAccessor(), NullLogger<CorrelationIdMiddleware>.Instance);

        Assert.That(activity.GetTagItem("correlation.id"), Is.EqualTo("trace-123"));
    }

    /// <summary>
    /// Outside a request (no ID set in this flow) the accessor reports an empty ID, not null.
    /// </summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Accessor_Should_ReportEmpty_WhenNoIdIsSet()
    {
        var accessor = new CorrelationIdAccessor();

        Task<string> read;
        using (ExecutionContext.SuppressFlow())
        {
            read = Task.Run(() => accessor.CorrelationId);
        }

        Assert.That(await read, Is.Empty);
    }

    /// <summary>
    /// A blank ID is rejected.
    /// </summary>
    /// <param name="value">The value to set.</param>
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Accessor_Should_RejectBlankIds(string? value)
    {
        Assert.That(() => new CorrelationIdAccessor().Set(value!), Throws.InstanceOf<ArgumentException>());
    }

    /// <summary>
    /// A response feature whose <c>OnStarting</c> callbacks run when the test says the response starts.
    /// </summary>
    private sealed class StartableResponseFeature : HttpResponseFeature
    {
        /// <summary>
        /// The registered callbacks, in registration order.
        /// </summary>
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        /// <inheritdoc />
        public override void OnStarting(Func<object, Task> callback, object state)
        {
            _onStarting.Add((callback, state));
        }

        /// <summary>
        /// Runs the <c>OnStarting</c> callbacks, as the server does before sending headers.
        /// </summary>
        /// <returns>A task that completes when every callback has run.</returns>
        public async Task StartAsync()
        {
            foreach (var (callback, state) in _onStarting)
            {
                await callback(state);
            }
        }
    }
}
#endif

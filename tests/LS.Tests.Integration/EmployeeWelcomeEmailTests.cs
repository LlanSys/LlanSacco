using System.Linq.Expressions;
using LS.Application.Features.HR.Employees.IntegrationEvents;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.EmailTemplates.Entities;
using LS.Domain.Features.Shared.FailedMessages.Entities;
using LS.Infrastructure.Features.HR.Employees.Consumers;
using LS.Infrastructure.Features.HR.Employees.EmailComposers;
using LS.Infrastructure.Features.Shared.Notifications.Contracts.Implementations.Services;
using LS.Infrastructure.Messaging;
using LS.Infrastructure.Messaging.Consumers;
using MassTransit.Testing;
using Microsoft.Extensions.DependencyInjection;
using LS.SharedKernel.Dtos.Common;
using LS.SharedKernel.Features.Shared.EmailTemplates.Enums;
using LS.SharedKernel.Features.Shared.Notifications.Dtos;
using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LS.Tests.Integration;

/// <summary>
/// Covers the HR welcome email after its template lookup and dead-letter writes moved behind the Shared
/// contracts (IEmailTemplateProvider, IFailedMessageRecorder).
/// </summary>
public sealed class EmployeeWelcomeEmailTests
{
    private static readonly EmployeeCreatedIntegrationEvent Event =
        new(Guid.CreateVersion7(), "EMP-001", "Ada <Achieng>", "ada@example.test", "Employee");

    [Fact]
    public async Task Composer_renders_the_standard_welcome_template_with_the_employee_details()
    {
        var templates = Substitute.For<IEmailTemplateProvider>();
        templates.FindAsync(EmailTemplateType.StandardWelcome, Arg.Any<CancellationToken>())
            .Returns(EmailTemplate.Create("Standard Welcome", "Welcome {{Name}}", "Number {{EmployeeNumber}} for {{Email}}", "seed"));
        var composer = new EmployeeWelcomeEmailComposer(templates, NullLogger<EmployeeWelcomeEmailComposer>.Instance);

        var result = await composer.ComposeAsync(Event, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("ada@example.test", result.Data!.RecipientEmail);
        Assert.Equal("Ada <Achieng>", result.Data.RecipientName);
        Assert.Equal("Welcome Ada &lt;Achieng&gt;", result.Data.Subject);
        Assert.Equal("Number EMP-001 for ada@example.test", result.Data.Body);
    }

    [Fact]
    public async Task Composer_fails_without_a_template()
    {
        var composer = new EmployeeWelcomeEmailComposer(Substitute.For<IEmailTemplateProvider>(), NullLogger<EmployeeWelcomeEmailComposer>.Instance);

        var result = await composer.ComposeAsync(Event, CancellationToken.None);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Consumer_publishes_the_composed_email()
    {
        var composer = Composer(Task.FromResult(AppResponses.Success("ok",
            new ComposeEmailResponse("Standard Welcome", "Ada", "ada@example.test", "Hi", "Body"))));
        var recorder = Substitute.For<IFailedMessageRecorder>();
        var context = Context(retryAttempt: 0);

        await Consumer(composer, recorder).Consume(context);

        await context.Received(1).Publish(
            Arg.Is<SendEmailRequest>(x => x.To == "ada@example.test" && x.Subject == "Hi" && x.Body == "Body"),
            Arg.Any<CancellationToken>());
        await recorder.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task Consumer_rethrows_for_retry_before_the_last_attempt()
    {
        var recorder = Substitute.For<IFailedMessageRecorder>();
        var context = Context(retryAttempt: MessageRetryPolicy.RetryLimit - 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Consumer(FailingComposer(), recorder).Consume(context));

        await recorder.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task Consumer_dead_letters_the_event_after_the_last_retry()
    {
        var recorder = Substitute.For<IFailedMessageRecorder>();
        var context = Context(retryAttempt: MessageRetryPolicy.RetryLimit);

        await Consumer(FailingComposer(), recorder).Consume(context);

        await recorder.Received(1).RecordAsync(
            Arg.Is<FailedMessage>(x => x.MessageType == typeof(EmployeeCreatedIntegrationEvent).FullName && x.RetryCount == MessageRetryPolicy.RetryLimit),
            Arg.Any<CancellationToken>());
        await context.DidNotReceiveWithAnyArgs().Publish(default(SendEmailRequest)!, default);
    }

    [Fact]
    public async Task Bus_retries_every_attempt_then_dead_letters_once_on_the_final_one()
    {
        var calls = 0;
        var composer = Substitute.For<IEmailComposer<EmployeeCreatedIntegrationEvent>>();
        composer.ComposeAsync(Arg.Any<EmployeeCreatedIntegrationEvent>(), Arg.Any<CancellationToken>())
            .Returns<Task<AppResponse<ComposeEmailResponse>>>(_ =>
            {
                Interlocked.Increment(ref calls);
                throw new TimeoutException("mail store unavailable");
            });
        var recorder = Substitute.For<IFailedMessageRecorder>();
        var callsWhenRecorded = -1;
        recorder.RecordAsync(Arg.Any<FailedMessage>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                callsWhenRecorded = Volatile.Read(ref calls);
                return Task.CompletedTask;
            });

        await using var provider = new ServiceCollection()
            .AddSingleton(composer)
            .AddSingleton(recorder)
            .AddLogging()
            .AddMassTransitTestHarness(bus =>
            {
                bus.AddConsumer<EmployeeWelcomeConsumer>();
                bus.UsingInMemory((context, cfg) =>
                {
                    // The production policy's attempts and exception rules, without its back-off delays.
                    cfg.UseMessageRetry(retry =>
                    {
                        retry.Immediate(MessageRetryPolicy.RetryLimit);
                        MessageRetryPolicy.ConfigureExceptions(retry);
                    });
                    cfg.ConfigureEndpoints(context);
                });
            })
            .BuildServiceProvider(true);

        var harness = provider.GetRequiredService<ITestHarness>();
        await harness.Start();

        try
        {
            await harness.Bus.Publish(Event);

            Assert.True(await harness.GetConsumerHarness<EmployeeWelcomeConsumer>().Consumed.Any<EmployeeCreatedIntegrationEvent>());
            await harness.InactivityTask;

            // Every retry the policy allows is used, the dead letter is written on the last one,
            // and the message is then settled instead of faulting to the error queue.
            Assert.Equal(MessageRetryPolicy.RetryLimit + 1, calls);
            Assert.Equal(calls, callsWhenRecorded);
            await recorder.Received(1).RecordAsync(
                Arg.Is<FailedMessage>(x => x.RetryCount == MessageRetryPolicy.RetryLimit), Arg.Any<CancellationToken>());
            Assert.False(await harness.Published.Any<Fault<EmployeeCreatedIntegrationEvent>>());
        }
        finally
        {
            await harness.Stop();
        }
    }

    [Fact]
    public async Task Template_provider_looks_the_template_up_by_its_display_name()
    {
        var shared = Substitute.For<ISharedUnitOfWork>();
        var welcome = EmailTemplate.Create("Standard Welcome", "s", "b", "seed");
        shared.EmailTemplateRepository.FirstOrDefaultAsync(Arg.Any<Expression<Func<EmailTemplate, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Expression<Func<EmailTemplate, bool>>>().Compile()(welcome) ? welcome : null);

        Assert.Same(welcome, await new EmailTemplateProvider(shared).FindAsync(EmailTemplateType.StandardWelcome, CancellationToken.None));
    }

    [Fact]
    public async Task Failed_message_recorder_stores_and_commits_the_failure()
    {
        var shared = Substitute.For<ISharedUnitOfWork>();
        var failed = FailedMessage.RecordPermanentFailure("id", "type", "{}", "boom", 5, "consumer");

        await new FailedMessageRecorder(shared).RecordAsync(failed, CancellationToken.None);

        Received.InOrder(() =>
        {
            shared.FailedMessageRepository.CreateAsync(failed, Arg.Any<CancellationToken>());
            shared.CompleteAsync(Arg.Any<CancellationToken>());
        });
    }

    private static EmployeeWelcomeConsumer Consumer(IEmailComposer<EmployeeCreatedIntegrationEvent> composer, IFailedMessageRecorder recorder) =>
        new(composer, recorder, NullLogger<IntegrationEventEmailConsumer<EmployeeCreatedIntegrationEvent>>.Instance);

    private static IEmailComposer<EmployeeCreatedIntegrationEvent> Composer(Task<AppResponse<ComposeEmailResponse>> result)
    {
        var composer = Substitute.For<IEmailComposer<EmployeeCreatedIntegrationEvent>>();
        composer.ComposeAsync(Event, Arg.Any<CancellationToken>()).Returns(result);
        return composer;
    }

    private static IEmailComposer<EmployeeCreatedIntegrationEvent> FailingComposer()
    {
        var composer = Substitute.For<IEmailComposer<EmployeeCreatedIntegrationEvent>>();
        composer.ComposeAsync(Event, Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("template store down"));
        return composer;
    }

    private static ConsumeContext<EmployeeCreatedIntegrationEvent> Context(int retryAttempt)
    {
        var context = Substitute.For<ConsumeContext<EmployeeCreatedIntegrationEvent>>();
        context.Message.Returns(Event);
        context.MessageId.Returns(Guid.CreateVersion7());
        context.CancellationToken.Returns(CancellationToken.None);
        // MassTransit's GetRetryCount() reads the retry attempt from the ConsumeRetryContext payload.
        var retry = Substitute.For<ConsumeRetryContext>();
        retry.RetryAttempt.Returns(retryAttempt);
        retry.RetryCount.Returns(Math.Max(0, retryAttempt - 1));
        context.TryGetPayload(out Arg.Any<ConsumeRetryContext>()!)
            .Returns(call =>
            {
                call[0] = retry;
                return true;
            });
        Assert.Equal(retryAttempt, context.GetRetryAttempt());
        return context;
    }
}

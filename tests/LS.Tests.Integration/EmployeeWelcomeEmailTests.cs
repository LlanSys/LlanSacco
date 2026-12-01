using System.Linq.Expressions;
using LS.Application.Features.HR.Employees.IntegrationEvents;
using LS.Application.Features.Shared.Notifications.Contracts.Interfaces;
using LS.Domain.Features.Shared.Contracts;
using LS.Domain.Features.Shared.EmailTemplates.Entities;
using LS.Domain.Features.Shared.FailedMessages.Entities;
using LS.Infrastructure.Features.HR.Employees.Consumers;
using LS.Infrastructure.Features.HR.Employees.EmailComposers;
using LS.Infrastructure.Features.Shared.Notifications.Contracts.Implementations.Services;
using LS.Infrastructure.Messaging.Consumers;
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
        var context = Context(retryCount: 0);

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
        var context = Context(retryCount: 3);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Consumer(FailingComposer(), recorder).Consume(context));

        await recorder.DidNotReceiveWithAnyArgs().RecordAsync(default!, default);
    }

    [Fact]
    public async Task Consumer_dead_letters_the_event_after_the_last_retry()
    {
        var recorder = Substitute.For<IFailedMessageRecorder>();
        var context = Context(retryCount: 4);

        await Consumer(FailingComposer(), recorder).Consume(context);

        await recorder.Received(1).RecordAsync(
            Arg.Is<FailedMessage>(x => x.MessageType == typeof(EmployeeCreatedIntegrationEvent).FullName && x.RetryCount == 5),
            Arg.Any<CancellationToken>());
        await context.DidNotReceiveWithAnyArgs().Publish(default(SendEmailRequest)!, default);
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

    private static ConsumeContext<EmployeeCreatedIntegrationEvent> Context(int retryCount)
    {
        var context = Substitute.For<ConsumeContext<EmployeeCreatedIntegrationEvent>>();
        context.Message.Returns(Event);
        context.MessageId.Returns(Guid.CreateVersion7());
        context.CancellationToken.Returns(CancellationToken.None);
        // MassTransit's GetRetryCount() reads the retry count from the ConsumeRetryContext payload.
        var retry = Substitute.For<ConsumeRetryContext>();
        retry.RetryCount.Returns(retryCount);
        context.TryGetPayload(out Arg.Any<ConsumeRetryContext>()!)
            .Returns(call =>
            {
                call[0] = retry;
                return true;
            });
        Assert.Equal(retryCount, context.GetRetryCount());
        return context;
    }
}

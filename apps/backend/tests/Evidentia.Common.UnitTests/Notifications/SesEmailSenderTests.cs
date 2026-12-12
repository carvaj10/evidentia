using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Aws;
using Evidentia.Common.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.UnitTests.Notifications;

public sealed class SesEmailSenderTests
{
    private const string FromAddress = "no-reply@evidentia.test";

    private readonly IAmazonSimpleEmailServiceV2 _ses = Substitute.For<IAmazonSimpleEmailServiceV2>();

    [Fact]
    public async Task SendAsync_Should_SendUtf8HtmlAndTextFromTheConfiguredSender_WhenMessageIsValid()
    {
        // Arrange
        _ses.SendEmailAsync(Arg.Any<SendEmailRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SendEmailResponse { MessageId = "message-1" });
        SesEmailSender sender = CreateSender();
        var message = new EmailMessage(["ana@example.com", "luis@example.com"], "Caso compartido", "<p>Hola</p>", "Hola");

        // Act
        Result result = await sender.SendAsync(message);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        await _ses.Received(1).SendEmailAsync(
            Arg.Is<SendEmailRequest>(request =>
                request.FromEmailAddress == $"\"Evidentia\" <{FromAddress}>"
                && request.Destination.ToAddresses.SequenceEqual(new[] { "ana@example.com", "luis@example.com" })
                && request.Content.Simple.Subject.Data == "Caso compartido"
                && request.Content.Simple.Subject.Charset == "UTF-8"
                && request.Content.Simple.Body.Html.Data == "<p>Hola</p>"
                && request.Content.Simple.Body.Text.Data == "Hola"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_Should_OmitTheTextPart_WhenThereIsNoTextBody()
    {
        // Arrange
        _ses.SendEmailAsync(Arg.Any<SendEmailRequest>(), Arg.Any<CancellationToken>())
            .Returns(new SendEmailResponse { MessageId = "message-1" });
        SesEmailSender sender = CreateSender();

        // Act
        await sender.SendAsync(new EmailMessage(["ana@example.com"], "Subject", "<p>Body</p>"));

        // Assert
        await _ses.Received(1).SendEmailAsync(
            Arg.Is<SendEmailRequest>(request => request.Content.Simple.Body.Text == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_Should_ReturnNotConfigured_WhenFromAddressIsEmpty()
    {
        // Arrange
        SesEmailSender sender = CreateSender(fromAddress: string.Empty);

        // Act
        Result result = await sender.SendAsync(new EmailMessage(["ana@example.com"], "Subject", "<p>Body</p>"));

        // Assert
        result.Error.ShouldBe(EmailErrors.NotConfigured);
        await _ses.DidNotReceiveWithAnyArgs().SendEmailAsync(default!, default);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public async Task SendAsync_Should_ReturnInvalidRecipient_WhenAnAddressIsMalformed(string address)
    {
        // Arrange
        SesEmailSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new EmailMessage(["ana@example.com", address], "Subject", "<p>Body</p>"));

        // Assert
        result.Error.ShouldBe(EmailErrors.InvalidRecipient);
        await _ses.DidNotReceiveWithAnyArgs().SendEmailAsync(default!, default);
    }

    [Fact]
    public async Task SendAsync_Should_ReturnInvalidRecipient_WhenThereAreNoRecipients()
    {
        // Arrange
        SesEmailSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new EmailMessage([], "Subject", "<p>Body</p>"));

        // Assert
        result.Error.ShouldBe(EmailErrors.InvalidRecipient);
    }

    [Fact]
    public async Task SendAsync_Should_ReturnTooManyRecipients_WhenAboveTheSesLimit()
    {
        // Arrange
        SesEmailSender sender = CreateSender();
        string[] recipients = Enumerable.Range(0, SesEmailSender.MaxRecipients + 1)
            .Select(i => $"user{i}@example.com")
            .ToArray();

        // Act
        Result result = await sender.SendAsync(new EmailMessage(recipients, "Subject", "<p>Body</p>"));

        // Assert
        result.Error.ShouldBe(EmailErrors.TooManyRecipients(SesEmailSender.MaxRecipients));
        await _ses.DidNotReceiveWithAnyArgs().SendEmailAsync(default!, default);
    }

    [Fact]
    public async Task SendAsync_Should_ReturnRejected_WhenSesRejectsTheMessage()
    {
        // Arrange
        _ses.SendEmailAsync(Arg.Any<SendEmailRequest>(), Arg.Any<CancellationToken>())
            .Returns<SendEmailResponse>(_ => throw new MessageRejectedException("Email address is not verified."));
        SesEmailSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new EmailMessage(["ana@example.com"], "Subject", "<p>Body</p>"));

        // Assert
        result.Error.ShouldBe(EmailErrors.Rejected);
    }

    [Fact]
    public async Task SendAsync_Should_Throw_WhenTheFailureIsTransient()
    {
        // Arrange - throttling: Wolverine must see the exception to retry the message
        _ses.SendEmailAsync(Arg.Any<SendEmailRequest>(), Arg.Any<CancellationToken>())
            .Returns<SendEmailResponse>(_ => throw new TooManyRequestsException("Rate exceeded"));
        SesEmailSender sender = CreateSender();

        // Act & Assert
        await Should.ThrowAsync<TooManyRequestsException>(
            () => sender.SendAsync(new EmailMessage(["ana@example.com"], "Subject", "<p>Body</p>")));
    }

    [Theory]
    [InlineData("", "no-reply@evidentia.test")]
    [InlineData("Evidentia", "\"Evidentia\" <no-reply@evidentia.test>")]
    [InlineData("Equipo \"Evidentia\"", "\"Equipo \\\"Evidentia\\\"\" <no-reply@evidentia.test>")]
    [InlineData("Señal", "=?UTF-8?B?U2XDsWFs?= <no-reply@evidentia.test>")]
    public void FormatSender_Should_QuoteAsciiNamesAndEncodeTheRest(string name, string expected)
    {
        // Act
        string sender = SesEmailSender.FormatSender(name, "no-reply@evidentia.test");

        // Assert
        sender.ShouldBe(expected);
    }

    private SesEmailSender CreateSender(string fromAddress = FromAddress)
    {
        IOptionsMonitor<AwsOptions> options = Substitute.For<IOptionsMonitor<AwsOptions>>();
        options.CurrentValue.Returns(new AwsOptions { Ses = new AwsOptions.SesOptions { FromAddress = fromAddress } });

        return new SesEmailSender(_ses, options, NullLogger<SesEmailSender>.Instance);
    }
}

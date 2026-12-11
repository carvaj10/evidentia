using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Evidentia.Common.Application.Notifications;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Aws;
using Evidentia.Common.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Evidentia.Common.UnitTests.Notifications;

public sealed class SnsSmsSenderTests
{
    private readonly IAmazonSimpleNotificationService _sns = Substitute.For<IAmazonSimpleNotificationService>();

    public SnsSmsSenderTests()
    {
        _sns.PublishAsync(Arg.Any<PublishRequest>(), Arg.Any<CancellationToken>())
            .Returns(new PublishResponse { MessageId = "message-1" });
    }

    [Fact]
    public async Task SendAsync_Should_PublishToTheNormalizedNumberAsTransactional_WhenNumberIsValid()
    {
        // Arrange
        SnsSmsSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new SmsMessage("+57 (300) 123-4567", "Tu código es 123456"));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        await _sns.Received(1).PublishAsync(
            Arg.Is<PublishRequest>(request =>
                request.PhoneNumber == "+573001234567"
                && request.Message == "Tu código es 123456"
                && request.MessageAttributes["AWS.SNS.SMS.SMSType"].StringValue == "Transactional"
                && !request.MessageAttributes.ContainsKey("AWS.SNS.SMS.SenderID")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_Should_SendTheSenderId_WhenConfigured()
    {
        // Arrange
        SnsSmsSender sender = CreateSender(senderId: "Evidentia");

        // Act
        await sender.SendAsync(new SmsMessage("+573001234567", "Hola"));

        // Assert
        await _sns.Received(1).PublishAsync(
            Arg.Is<PublishRequest>(request => request.MessageAttributes["AWS.SNS.SMS.SenderID"].StringValue == "Evidentia"),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("3001234567")]
    [InlineData("+0573001234567")]
    [InlineData("+57 300")]
    [InlineData("+57300123456789012")]
    [InlineData("phone")]
    [InlineData("")]
    public async Task SendAsync_Should_ReturnInvalidPhoneNumber_WhenNumberIsNotE164(string phoneNumber)
    {
        // Arrange
        SnsSmsSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new SmsMessage(phoneNumber, "Hola"));

        // Assert
        result.Error.ShouldBe(SmsErrors.InvalidPhoneNumber);
        await _sns.DidNotReceiveWithAnyArgs().PublishAsync(default(PublishRequest)!, default);
    }

    [Fact]
    public async Task SendAsync_Should_ReturnRejected_WhenSnsRejectsTheParameters()
    {
        // Arrange
        _sns.PublishAsync(Arg.Any<PublishRequest>(), Arg.Any<CancellationToken>())
            .Returns<PublishResponse>(_ => throw new InvalidParameterException("Invalid parameter: PhoneNumber"));
        SnsSmsSender sender = CreateSender();

        // Act
        Result result = await sender.SendAsync(new SmsMessage("+573001234567", "Hola"));

        // Assert
        result.Error.ShouldBe(SmsErrors.Rejected);
    }

    [Fact]
    public async Task SendAsync_Should_Throw_WhenTheFailureIsTransient()
    {
        // Arrange
        _sns.PublishAsync(Arg.Any<PublishRequest>(), Arg.Any<CancellationToken>())
            .Returns<PublishResponse>(_ => throw new ThrottledException("Rate exceeded"));
        SnsSmsSender sender = CreateSender();

        // Act & Assert
        await Should.ThrowAsync<ThrottledException>(() => sender.SendAsync(new SmsMessage("+573001234567", "Hola")));
    }

    private SnsSmsSender CreateSender(string senderId = "")
    {
        IOptionsMonitor<AwsOptions> options = Substitute.For<IOptionsMonitor<AwsOptions>>();
        options.CurrentValue.Returns(new AwsOptions { Sns = new AwsOptions.SnsOptions { SenderId = senderId } });

        return new SnsSmsSender(_sns, options, NullLogger<SnsSmsSender>.Instance);
    }
}

using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Messaging;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Wolverine;

namespace Evidentia.Common.UnitTests.Messaging;

public sealed class SenderTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();

    [Fact]
    public async Task Send_Should_ReturnValidationErrorWithoutInvokingHandler_WhenValidatorFails()
    {
        // Arrange
        Sender sender = CreateSender(withValidator: true);
        var command = new CreateThingCommand(string.Empty);

        // Act
        Result<Guid> result = await sender.Send(command);

        // Assert
        result.IsFailure.ShouldBeTrue();
        ValidationError validationError = result.Error.ShouldBeOfType<ValidationError>();
        validationError.Errors.ShouldHaveSingleItem().Code.ShouldBe(ValidationCodes.Required);
        validationError.Errors[0].Parameters["field"].ShouldBe("name");
        await _bus.DidNotReceive().InvokeAsync<Result<Guid>>(Arg.Any<object>(), Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>());
    }

    [Fact]
    public async Task Send_Should_InvokeHandlerThroughBus_WhenRequestIsValid()
    {
        // Arrange
        var id = Guid.NewGuid();
        var command = new CreateThingCommand("evidence");
        _bus.InvokeAsync<Result<Guid>>(command, Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>())
            .Returns(Result.Success(id));
        Sender sender = CreateSender(withValidator: true);

        // Act
        Result<Guid> result = await sender.Send(command);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(id);
    }

    private Sender CreateSender(bool withValidator)
    {
        var services = new ServiceCollection();

        if (withValidator)
        {
            services.AddSingleton<IValidator<CreateThingCommand>, CreateThingCommandValidator>();
        }

        return new Sender(
            _bus,
            services.BuildServiceProvider(),
            new HttpContextAccessor(),
            NullLogger<Sender>.Instance);
    }

    public sealed record CreateThingCommand(string Name) : ICommand<Guid>;

    private sealed class CreateThingCommandValidator : AbstractValidator<CreateThingCommand>
    {
        public CreateThingCommandValidator()
        {
            RuleFor(c => c.Name)
                .NotEmpty()
                .WithErrorCode(ValidationCodes.Required)
                .WithState(_ => new { field = "name" });
        }
    }
}

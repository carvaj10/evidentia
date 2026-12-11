using Evidentia.Common.Domain;

namespace Evidentia.Common.Application.Exceptions;

public sealed class EvidentiaException : Exception
{
    public EvidentiaException(string requestName, Error? error = default, Exception? innerException = default)
        : base("Application exception", innerException)
    {
        RequestName = requestName;
        Error = error;
    }

    public string RequestName { get; }

    public Error? Error { get; }
}

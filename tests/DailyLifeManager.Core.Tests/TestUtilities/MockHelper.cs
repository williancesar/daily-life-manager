using Microsoft.Extensions.Logging;
using Moq;

namespace DailyLifeManager.Core.Tests.TestUtilities;

/// <summary>
/// Helper class for creating common mocks used across test suites.
/// Provides standardized mock setups and verifications.
/// </summary>
public static class MockHelper
{
    /// <summary>
    /// Creates a mock logger that doesn't require any specific setup.
    /// </summary>
    public static Mock<ILogger<T>> CreateLogger<T>()
    {
        return new Mock<ILogger<T>>();
    }

    /// <summary>
    /// Creates a strict mock logger that will throw on unexpected calls.
    /// </summary>
    public static Mock<ILogger<T>> CreateStrictLogger<T>()
    {
        return new Mock<ILogger<T>>(MockBehavior.Strict);
    }

    /// <summary>
    /// Verifies that a logger was called with a specific log level.
    /// </summary>
    public static void VerifyLog<T>(
        Mock<ILogger<T>> loggerMock,
        LogLevel logLevel,
        Times times)
    {
        loggerMock.Verify(
            x => x.Log(
                logLevel,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            times);
    }

    /// <summary>
    /// Verifies that a logger logged an error.
    /// </summary>
    public static void VerifyErrorLogged<T>(
        Mock<ILogger<T>> loggerMock,
        Times? times = null)
    {
        VerifyLog(loggerMock, LogLevel.Error, times ?? Times.AtLeastOnce());
    }

    /// <summary>
    /// Verifies that a logger logged a warning.
    /// </summary>
    public static void VerifyWarningLogged<T>(
        Mock<ILogger<T>> loggerMock,
        Times? times = null)
    {
        VerifyLog(loggerMock, LogLevel.Warning, times ?? Times.AtLeastOnce());
    }

    /// <summary>
    /// Verifies that a logger logged information.
    /// </summary>
    public static void VerifyInformationLogged<T>(
        Mock<ILogger<T>> loggerMock,
        Times? times = null)
    {
        VerifyLog(loggerMock, LogLevel.Information, times ?? Times.AtLeastOnce());
    }

    /// <summary>
    /// Sets up a mock to throw an exception when a specific method is called.
    /// </summary>
    public static void SetupToThrow<TMock, TException>(
        Mock<TMock> mock,
        System.Linq.Expressions.Expression<Action<TMock>> expression,
        TException exception)
        where TMock : class
        where TException : Exception
    {
        mock.Setup(expression).Throws(exception);
    }

    /// <summary>
    /// Sets up an async mock to throw an exception.
    /// </summary>
    public static void SetupAsyncToThrow<TMock, TException>(
        Mock<TMock> mock,
        System.Linq.Expressions.Expression<Func<TMock, Task>> expression,
        TException exception)
        where TMock : class
        where TException : Exception
    {
        mock.Setup(expression).ThrowsAsync(exception);
    }
}

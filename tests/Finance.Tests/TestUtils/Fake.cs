using Moq;

namespace Finance.Tests.TestUtils;

internal sealed class Fake<T>() : Mock<T>(MockBehavior.Strict)
    where T : class;
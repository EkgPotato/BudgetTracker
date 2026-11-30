namespace Finance.Api.Services;

public sealed class TransactionVersionConflictException(Exception? innerException = null)
    : Exception("The transaction version has changed.", innerException);
